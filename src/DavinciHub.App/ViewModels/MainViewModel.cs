using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DavinciHub.App.Services;
using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Install;
using DavinciHub.Core.Logging;
using DavinciHub.Core.Profiles;

namespace DavinciHub.App.ViewModels;

/// <summary>Coordinates the whole path from choosing a system to the finished installation.</summary>
public sealed partial class MainViewModel : ObservableObject, IInstallObserver, IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2.5);

    private readonly AppServices _services;
    private readonly IDialogService _dialogs;
    private readonly IReadOnlyDictionary<Page, PageViewModel> _pages;
    private readonly CancellationTokenSource _closing = new();

    // Only one fastboot process may talk to the phone at a time.
    private readonly SemaphoreSlim _deviceGate = new(1, 1);
    private CancellationTokenSource? _verification;
    private CancellationTokenSource? _installation;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTime _startedAt;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSetup), nameof(IsSessionElsewhere))]
    private PageViewModel _currentPage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LockReason), nameof(IsLocked))]
    private SystemViewModel? _selectedSystem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasZip), nameof(ZipName), nameof(ZipDirectory), nameof(ZipSize), nameof(HasSession), nameof(IsSessionElsewhere), nameof(SessionText))]
    private string? _zipPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsArchiveValid), nameof(IsArchiveInvalid), nameof(ArchiveSummary), nameof(SessionText))]
    private VerificationReport? _archiveReport;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDeviceReady), nameof(IsDeviceRejected), nameof(DeviceSummary), nameof(SessionText))]
    private DeviceReport? _deviceReport;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchiveSummary), nameof(SessionText))]
    [NotifyCanExecuteChangedFor(nameof(VerifyArchiveCommand), nameof(PickZipCommand))]
    private bool _isVerifying;

    [ObservableProperty] private double _verifyFraction;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeviceSummary))]
    [NotifyCanExecuteChangedFor(nameof(CheckDeviceCommand))]
    private bool _isCheckingDevice;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecheckCommand))]
    private bool _isRechecking;

    [ObservableProperty] private InstallPlan? _plan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanStart), nameof(SessionText))]
    [NotifyCanExecuteChangedFor(nameof(CancelInstallCommand), nameof(PickZipCommand), nameof(ConfirmInstallCommand))]
    private bool _isInstalling;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelInstallCommand))]
    private bool _isPastPointOfNoReturn;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelInstallCommand))]
    private bool _isCancelling;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PercentText))]
    private double _installFraction;

    [ObservableProperty] private string _installStage = "";
    [ObservableProperty] private string _installActivity = "";
    [ObservableProperty] private string _elapsed = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmInstallCommand))]
    private bool _isRiskAccepted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(IsSuccess), nameof(IsFailure), nameof(IsCancelled), nameof(ResultTitle), nameof(ResultText), nameof(ResultIcon), nameof(ResultDuration), nameof(CanRetry), nameof(NextSteps), nameof(HasSession), nameof(IsSessionElsewhere), nameof(SessionText))]
    [NotifyCanExecuteChangedFor(nameof(RebootPhoneCommand))]
    private InstallResult? _result;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RebootPhoneCommand))]
    private bool _isRebooted;

    [ObservableProperty] private bool _isDropTarget;

    public MainViewModel(AppServices services, IDialogService dialogs)
    {
        _services = services;
        _dialogs = dialogs;
        Log = new LogViewModel(services.Log, dialogs) { ShowDetails = services.Settings.DetailedLog };
        Connection = new ConnectionViewModel(services.Tools.Adapter);
        Activity = new ActivityViewModel();
        Diagnostics = new DiagnosticsViewModel(services, dialogs, this);
        Settings = new SettingsViewModel(services, dialogs, this);
        var actions = new SystemActions(Select, StartSetup, OnDownloadedAsync);
        Systems = services.Catalog.Profiles.Select(p => new SystemViewModel(p, services, dialogs, actions)).ToArray();

        services.Log.Info(Loc.T($"DavinciHUB Installer {AppInfo.Version} запущен", $"DavinciHUB Installer {AppInfo.Version} started"));
        Activity.Add(LogLevel.Info, () => Loc.T("Программа запущена", "Application started"), () => Loc.T($"Версия {AppInfo.Version}", $"Version {AppInfo.Version}"));
        foreach (var error in services.Catalog.Errors)
        {
            services.Log.Error(Loc.T($"Профиль системы пропущен: {error.Directory}: {error.Message}", $"System profile skipped: {error.Directory}: {error.Message}"));
            Activity.Add(LogLevel.Error, () => Loc.T("Профиль системы пропущен", "System profile skipped"), () => $"{Path.GetFileName(error.Directory)}: {error.Message}");
        }

        PageViewModel[] pages =
        [
            new HomePageViewModel(this), new SystemsPageViewModel(this), new DiagnosticsPageViewModel(this), new SettingsPageViewModel(this), new AboutPageViewModel(this),
            new VersionPageViewModel(this), new DevicePageViewModel(this), new CheckPageViewModel(this), new ConfirmPageViewModel(this), new InstallPageViewModel(this), new CompletePageViewModel(this)
        ];
        _pages = pages.ToDictionary(p => p.Page);
        Navigation =
        [
            new NavItemViewModel(_pages[Page.Home], () => Loc.T("Главная", "Home"), "house"),
            new NavItemViewModel(_pages[Page.Systems], () => Loc.T("Операционные системы", "Operating systems"), "layers"),
            new NavItemViewModel(_pages[Page.Diagnostics], () => Loc.T("Диагностика", "Diagnostics"), "stethoscope"),
            new NavItemViewModel(_pages[Page.Settings], () => Loc.T("Настройки", "Settings"), "settings"),
            new NavItemViewModel(_pages[Page.About], () => Loc.T("О программе", "About"), "info")
        ];
        Steps =
        [
            new StepViewModel(1, Page.Systems, () => Loc.T("Система", "System")),
            new StepViewModel(2, Page.Version, () => Loc.T("Версия", "Version")),
            new StepViewModel(3, Page.Device, () => Loc.T("Телефон", "Phone")),
            new StepViewModel(4, Page.Check, () => Loc.T("Проверка", "Check")),
            new StepViewModel(5, Page.Confirm, () => Loc.T("Согласие", "Consent")),
            new StepViewModel(6, Page.Install, () => Loc.T("Установка", "Install")),
            new StepViewModel(7, Page.Complete, () => Loc.T("Итог", "Result"))
        ];
        _clock.Tick += (_, _) => Elapsed = Format.Clock(DateTime.UtcNow - _startedAt);
        _currentPage = _pages[Page.Home];
        if (Systems.Count > 0) Select(Systems[0]);
        UpdateNavigation();
    }

    /// <summary>Raised after the language changes; the window rebuilds its content.</summary>
    public event Action? LanguageChanged;

    public LogViewModel Log { get; }
    public ConnectionViewModel Connection { get; }
    public ActivityViewModel Activity { get; }
    public DiagnosticsViewModel Diagnostics { get; }
    public SettingsViewModel Settings { get; }
    public IReadOnlyList<SystemViewModel> Systems { get; }
    public IReadOnlyList<SystemFamilyViewModel> Families =>
        Systems.GroupBy(s => s.Profile.Family).OrderBy(g => g.Key).Select(g => new SystemFamilyViewModel(SystemViewModel.FamilyTitle(g.Key), g.ToArray())).ToArray();

    /// <summary>Families without a single profile. They are shown as planned, never as available.</summary>
    public IReadOnlyList<string> PlannedFamilies => Enum.GetValues<OsFamily>().Except(Systems.Select(s => s.Profile.Family)).Select(SystemViewModel.FamilyTitle).ToArray();
    public bool HasPlannedFamilies => PlannedFamilies.Count > 0;
    public IReadOnlyList<NavItemViewModel> Navigation { get; }
    public IReadOnlyList<StepViewModel> Steps { get; }
    internal CancellationToken Closing => _closing.Token;
    public ObservableCollection<CheckItemViewModel> ArchiveChecks { get; } = [];
    public ObservableCollection<CheckItemViewModel> DeviceChecks { get; } = [];
    public ObservableCollection<StageViewModel> Stages { get; } = [];
    public ObservableCollection<StageViewModel> CompletedStages { get; } = [];

    public string VersionText => "v" + AppInfo.Version;
    public bool IsSetup => CurrentPage.IsSetup;

    public bool HasZip => ZipPath is not null;
    public string ZipName => ZipPath is null ? "" : Path.GetFileName(ZipPath);
    public string ZipDirectory => ZipPath is null ? "" : Path.GetDirectoryName(ZipPath) ?? "";
    public string ZipSize => ZipPath is not null && new FileInfo(ZipPath) is { Exists: true } file ? Format.Bytes(file.Length) : "";

    /// <summary>An installation has been started and can be continued from any page.</summary>
    public bool HasSession => HasZip || HasResult;
    public bool IsSessionElsewhere => HasSession && !IsSetup;

    public string SessionText => IsInstalling ? Loc.T("Идёт установка", "Installing")
        : HasResult ? ResultTitle
        : IsVerifying ? Loc.T("Архив проверяется", "Verifying the archive")
        : IsArchiveInvalid ? Loc.T("Ошибка в архиве", "The archive has errors")
        : IsDeviceReady ? Loc.T("Готово к установке", "Ready to install")
        : IsArchiveValid ? Loc.T("Архив проверен", "Archive verified")
        : Loc.T("Архив выбран", "Archive selected");

    public bool IsLocked => SelectedSystem?.IsLocked == true;
    public string LockReason => SelectedSystem?.LockReason ?? "";
    public bool IsArchiveValid => ArchiveReport?.IsValid == true;
    public bool IsArchiveInvalid => ArchiveReport is { IsValid: false };
    public bool IsDeviceReady => DeviceReport?.IsReady == true;
    public bool IsDeviceRejected => DeviceReport is { IsReady: false };

    public string ArchiveSummary => IsVerifying ? Loc.T("Проверяется…", "Verifying…")
        : ArchiveReport is null ? Loc.T("Не проверен", "Not verified")
        : IsArchiveValid ? Loc.T("Проверка пройдена", "Verified")
        : Loc.T("Найдены ошибки", "Errors found");

    public string DeviceSummary => IsCheckingDevice ? Loc.T("Проверяется…", "Checking…")
        : DeviceReport is null ? Loc.T("Не проверено", "Not checked")
        : IsDeviceReady ? Loc.T("Готово к установке", "Ready")
        : Loc.T("Не готово", "Not ready");

    /// <summary>Every condition must hold; the engine checks them again.</summary>
    public bool CanStart => !IsInstalling && Plan is not null && IsArchiveValid && IsDeviceReady && !IsLocked;

    public string PercentText => $"{(int)Math.Floor(InstallFraction * 100)}%";

    public bool HasResult => Result is not null;
    public bool IsSuccess => Result?.Outcome == InstallOutcome.Succeeded;
    public bool IsFailure => Result?.Outcome == InstallOutcome.Failed;
    public bool IsCancelled => Result?.Outcome == InstallOutcome.Cancelled;
    public string ResultIcon => IsSuccess ? "circle-check" : IsCancelled ? "ban" : "circle-x";

    public string ResultTitle => Result?.Outcome switch
    {
        InstallOutcome.Succeeded => Loc.T("Установка завершена", "Installation complete"),
        InstallOutcome.Cancelled => Loc.T("Установка отменена", "Installation cancelled"),
        InstallOutcome.Failed => Loc.T("Установка не завершена", "Installation did not finish"),
        _ => ""
    };

    /// <summary>The archive is still there, so a failed or cancelled installation can be repeated.</summary>
    public bool CanRetry => HasResult && !IsSuccess && HasZip;
    public string ResultText => Result is not { } r ? "" : r.Message;
    public string ResultDuration => Result is not { } r ? "" : Format.Duration(r.Duration);

    public IReadOnlyList<string> NextSteps => Result switch
    {
        { Outcome: InstallOutcome.Succeeded } =>
        [
            Loc.T("Перезагрузите телефон кнопкой ниже или удерживайте «Питание» около 10 секунд.", "Reboot the phone with the button below or hold Power for about 10 seconds."),
            .. SelectedSystem?.Profile.AfterInstall.Select(t => t.ToString()) ?? []
        ],
        { Outcome: InstallOutcome.Failed, DeviceModified: true } =>
        [
            Loc.T("Не перезагружайте телефон: часть разделов уже записана, и система может не загрузиться.", "Do not reboot the phone: some partitions are already written and the system may not boot."),
            Loc.T("Телефон остаётся в Fastboot, загрузчик не изменялся. Устраните причину ошибки и запустите установку заново.", "The phone stays in Fastboot and its bootloader was not modified. Fix the cause and start the installation again."),
            Loc.T("Если ошибка повторяется, сохраните журнал и приложите его к обращению.", "If the error persists, save the log and attach it to your report.")
        ],
        { DeviceModified: false } =>
        [
            Loc.T("На телефон ничего не записано. Данные не тронуты.", "Nothing was written to the phone. Its data is untouched.")
        ],
        _ => []
    };

    /// <summary>Loads release information and starts watching for the phone.</summary>
    public async Task StartAsync()
    {
        _ = MonitorAsync();
        if (_services.Settings.CheckForUpdates) _ = Settings.CheckForUpdatesCommand.ExecuteAsync(null);
        await Task.WhenAll(Systems.Select(d => d.RefreshCommand.ExecuteAsync(null)));
    }

    private async Task MonitorAsync()
    {
        while (!_closing.IsCancellationRequested)
        {
            try
            {
                if (await _deviceGate.WaitAsync(0, _closing.Token))
                {
                    try
                    {
                        ApplyConnection(await _services.Monitor.PollAsync(_closing.Token));
                    }
                    finally
                    {
                        _deviceGate.Release();
                    }
                }
                await Task.Delay(PollInterval, _closing.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void ApplyConnection(ConnectionState state)
    {
        if (state == Connection.State) return;
        var previous = Connection.State;
        Connection.State = state;
        if (previous.Kind != state.Kind || previous.Serial != state.Serial)
        {
            if (Connection.IsGood) _services.Log.Success($"{Connection.Title}: {Connection.Detail}");
            else if (Connection.IsAttention) _services.Log.Warning($"{Connection.Title}. {Connection.Detail}");
            else if (previous.Kind != ConnectionKind.Searching || state.Kind != ConnectionKind.NotConnected) _services.Log.Info(Connection.Title);

            // The events keep their own copy, because the connection goes on changing.
            var snapshot = new ConnectionViewModel(_services.Tools.Adapter) { State = state };
            if (state.Kind != ConnectionKind.NotConnected) Activity.Add(snapshot.IsGood ? LogLevel.Success : LogLevel.Warning, () => snapshot.Title, () => snapshot.Detail);
            else if (previous.Kind != ConnectionKind.Searching) Activity.Add(LogLevel.Info, () => Loc.T("Телефон отключён", "Phone disconnected"));
        }

        // A report describes one connection; after a reconnect everything has to be checked again.
        if (DeviceReport is not null && DeviceReport.Serial != state.Serial) ClearDeviceReport();
        if (state.Kind == ConnectionKind.Fastboot && CurrentPage.Page is Page.Device or Page.Check && DeviceReport is null && IsArchiveValid)
            _ = CheckDeviceAsync();
    }

    // ---- Navigation -------------------------------------------------------------------------------------------------

    [RelayCommand]
    private void Navigate(NavItemViewModel item)
    {
        if (item.IsEnabled) Open(item.Target.Page);
    }

    /// <summary>Changes the page and starts whatever the page needs, unless it has been done already.</summary>
    private void Open(Page page)
    {
        // Consent belongs to one visit of the page and is never carried over.
        IsRiskAccepted = false;
        if (page == Page.Settings) Settings.Refresh();
        CurrentPage = _pages[page];
        UpdateNavigation();
        if (page is not (Page.Device or Page.Check)) return;
        if (ArchiveReport is null && !IsVerifying && HasZip) _ = VerifyArchiveAsync();
        else if (IsArchiveValid && DeviceReport is null && (page == Page.Check || Connection.State.Kind == ConnectionKind.Fastboot)) _ = CheckDeviceAsync();
    }

    private void UpdateNavigation()
    {
        foreach (var item in Navigation)
        {
            item.IsActive = item.Target == CurrentPage || (IsSetup && item.Target.Page == Page.Systems);
            item.IsEnabled = !IsInstalling;
        }

        var current = Steps.TakeWhile(s => s.Page != CurrentPage.Page).Count();
        for (var i = 0; i < Steps.Count; i++)
        {
            var step = Steps[i];
            step.IsCurrent = i == current;
            step.IsDone = i < current && !(step.Page == Page.Install && !IsSuccess) || step.Page == Page.Complete && CurrentPage.Page == Page.Complete && IsSuccess;
            step.IsFailed = step.Page == Page.Install && CurrentPage.Page == Page.Complete && !IsSuccess;
            step.IsReachable = i != current && CanOpen(step.Page);
        }
        OnPropertyChanged(nameof(CanStart));
        OpenConfirmCommand.NotifyCanExecuteChanged();
        ConfirmInstallCommand.NotifyCanExecuteChanged();
        ContinueSessionCommand.NotifyCanExecuteChanged();
        Diagnostics.NotifyInstallationChanged();
    }

    private bool CanOpen(Page page) => !IsInstalling && page switch
    {
        Page.Version => SelectedSystem is not null,
        Page.Device or Page.Check => HasZip,
        Page.Confirm => CanStart,
        Page.Install => false,
        Page.Complete => HasResult,
        _ => true
    };

    [RelayCommand]
    private void OpenStep(StepViewModel step)
    {
        if (CanOpen(step.Page)) Open(step.Page);
    }

    [RelayCommand]
    private void OpenPage(Page page)
    {
        if (CanOpen(page)) Open(page);
    }

    /// <summary>The previous step of the installation; before the first one there is the list of systems.</summary>
    [RelayCommand]
    private void Back()
    {
        if (!IsInstalling && IsSetup) Open(CurrentPage.Page == Page.Version ? Page.Systems : CurrentPage.Page - 1);
    }

    /// <summary>Returns to the step the installation has reached.</summary>
    [RelayCommand(CanExecute = nameof(HasSession))]
    private void ContinueSession() => Open(IsInstalling ? Page.Install : HasResult ? Page.Complete : Page.Check);

    [RelayCommand]
    private void GoHome() => Open(Page.Home);

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void OpenConfirm() => Open(Page.Confirm);

    // ---- System and archive -----------------------------------------------------------------------------------------

    [RelayCommand]
    private void Select(SystemViewModel system)
    {
        if (IsInstalling || system == SelectedSystem) return;
        foreach (var other in Systems) other.IsSelected = other == system;
        SelectedSystem = system;
        // An official archive of another system would only fail; any other file has to be verified against the new rules.
        if (HasZip && !system.Profile.Release.MatchesAsset(ZipName) && Systems.Any(s => s.Profile.Release.MatchesAsset(ZipName))) ZipPath = null;
        Result = null;
        ClearArchiveReport();
        Diagnostics.Show(system);
        UpdateNavigation();
    }

    /// <summary>Opens the installation of a system at the choice of the version.</summary>
    private void StartSetup(SystemViewModel system)
    {
        if (IsInstalling) return;
        Select(system);
        Open(Page.Version);
    }

    [RelayCommand]
    private void InstallSelected()
    {
        if (SelectedSystem is { } system) StartSetup(system);
    }

    [RelayCommand(CanExecute = nameof(CanPickZip))]
    private async Task PickZipAsync()
    {
        if (await _dialogs.PickZipAsync() is { } path) UseZip(path);
    }

    private bool CanPickZip => !IsInstalling;

    /// <summary>Accepts a file from the picker or from drag and drop and opens the verification page.</summary>
    public void UseZip(string path)
    {
        if (IsInstalling) return;
        var name = Path.GetFileName(path);
        if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            _services.Log.Error(Loc.T($"Нужен ZIP-архив, а не «{name}»", $"A ZIP archive is needed, not \"{name}\""));
            return;
        }

        // The official file name tells which system this is; otherwise the current choice stays.
        var matching = Systems.Where(d => d.Profile.Release.MatchesAsset(name)).ToArray();
        if (matching.Length == 1) Select(matching[0]);

        _services.Log.Info(Loc.T($"Выбран архив {path}", $"Selected archive {path}"));
        Activity.Add(LogLevel.Info, () => Loc.T("Выбран архив", "Archive selected"), () => name);
        Result = null;
        ClearArchiveReport();
        ZipPath = path;
        Diagnostics.ForgetArchive();
        // The archive is verified in the background while the phone is being connected.
        Open(Connection.IsGood ? Page.Check : Page.Device);
    }

    private Task OnDownloadedAsync(SystemViewModel system, string path)
    {
        if (IsInstalling) return Task.CompletedTask;
        Select(system);
        UseZip(path);
        return Task.CompletedTask;
    }

    private void ClearArchiveReport()
    {
        // The interrupted verification no longer owns the state, so a new one can start at once.
        _verification?.Cancel();
        _verification = null;
        IsVerifying = false;
        ArchiveReport = null;
        ArchiveChecks.Clear();
        ClearDeviceReport();
    }

    private void ClearDeviceReport()
    {
        DeviceReport = null;
        DeviceChecks.Clear();
        Plan = null;
        if (!IsInstalling && CurrentPage.Page == Page.Confirm) Open(Page.Check);
        else UpdateNavigation();
    }

    [RelayCommand(CanExecute = nameof(CanVerifyArchive))]
    private async Task VerifyArchiveAsync()
    {
        if (ZipPath is not { } path || SelectedSystem is not { } system) return;
        ClearArchiveReport();
        var cancellation = _verification = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        IsVerifying = true;
        VerifyFraction = 0;
        try
        {
            var report = await _services.Verifier.VerifyAsync(path, system.Profile, system.Lookup?.Known ?? [], _services.Log,
                result => Dispatcher.UIThread.Post(() =>
                {
                    // An update that arrives after the report is outdated and must not replace the final state.
                    if (_verification == cancellation) CheckItemViewModel.Apply(ArchiveChecks, result);
                }),
                new ThrottledProgress(f => VerifyFraction = f), cancellation.Token);
            // Another archive or system may have been chosen in the meantime.
            if (_verification != cancellation || cancellation.IsCancellationRequested) return;
            CheckItemViewModel.Show(ArchiveChecks, report.Checks);
            ArchiveReport = report;
            var failure = report.Checks.FirstOrDefault(c => c.Status == CheckStatus.Failed);
            if (report.IsValid) Activity.Add(LogLevel.Success, () => Loc.T("Архив проверен", "Archive verified"), () => Path.GetFileName(path));
            else Activity.Add(LogLevel.Error, () => Loc.T("Архив не прошёл проверку", "The archive failed verification"), () => failure is null ? "" : $"{failure.Title}: {failure.Detail}");
        }
        catch (OperationCanceledException)
        {
            _services.Log.Info(Loc.T("Проверка архива прервана", "Archive verification interrupted"));
            return;
        }
        finally
        {
            if (_verification == cancellation)
            {
                _verification = null;
                IsVerifying = false;
            }
            cancellation.Dispose();
        }

        UpdateNavigation();
        // Without a phone the check could only fail; it starts by itself as soon as one is connected.
        if (IsArchiveValid && (CurrentPage.Page == Page.Check || Connection.State.Kind == ConnectionKind.Fastboot)) await CheckDeviceAsync();
    }

    private bool CanVerifyArchive => !IsVerifying && !IsInstalling;

    // ---- Device -----------------------------------------------------------------------------------------------------

    [RelayCommand(CanExecute = nameof(CanCheckDevice))]
    private async Task CheckDeviceAsync()
    {
        if (IsCheckingDevice || IsInstalling || SelectedSystem is not { } system || ArchiveReport is not { IsValid: true } archive) return;
        var outdated = false;
        IsCheckingDevice = true;
        try
        {
            await _deviceGate.WaitAsync(_closing.Token);
            try
            {
                DeviceChecks.Clear();
                var finished = false;
                var report = await _services.Inspector.InspectAsync(system.Profile, archive.Images, _services.Log,
                    result => Dispatcher.UIThread.Post(() =>
                    {
                        if (!finished) CheckItemViewModel.Apply(DeviceChecks, result);
                    }), _closing.Token);
                finished = true;
                outdated = ArchiveReport != archive;
                if (outdated) return;
                CheckItemViewModel.Show(DeviceChecks, report.Checks);
                DeviceReport = report;
                PreparePlan(system, archive);
                var failure = report.Checks.FirstOrDefault(c => c.Status == CheckStatus.Failed);
                if (report.IsReady) Activity.Add(LogLevel.Success, () => Loc.T("Телефон совместим и готов", "The phone is compatible and ready"), () => $"{report.Product}, {report.Serial}");
                else Activity.Add(LogLevel.Warning, () => Loc.T("Телефон не готов к установке", "The phone is not ready"), () => failure is null ? "" : $"{failure.Title}: {failure.Detail}");
            }
            finally
            {
                _deviceGate.Release();
            }
        }
        catch (OperationCanceledException)
        {
            // The window is closing.
        }
        finally
        {
            IsCheckingDevice = false;
            UpdateNavigation();
            // The archive changed during the check, so its images have to be compared with the phone again.
            if (outdated) _ = CheckDeviceAsync();
        }
    }

    private bool CanCheckDevice => !IsCheckingDevice;

    private void PreparePlan(SystemViewModel system, VerificationReport archive)
    {
        Plan = null;
        Stages.Clear();
        if (system.IsLocked || !IsDeviceReady) return;
        Plan = _services.InstallerFor(system.Profile).CreatePlan(system.Profile, archive);
        ShowStages(Plan);
    }

    private void ShowStages(InstallPlan plan)
    {
        Stages.Clear();
        var descriptions = plan.Steps.ToDictionary(InstallEngine.StepStageId, s => s.Description);
        foreach (var stage in _services.InstallerFor(plan.Profile).DescribeStages(plan))
            Stages.Add(new StageViewModel(stage, descriptions.GetValueOrDefault(stage.Id)));
        InstallFraction = 0;
        InstallStage = Loc.T("Готово к запуску", "Ready to start");
        InstallActivity = "";
        Elapsed = Format.Clock(TimeSpan.Zero);
    }

    /// <summary>Runs an adb or fastboot command while nothing else talks to the phone.</summary>
    internal async Task<T> WithDeviceAsync<T>(Func<Task<T>> action, CancellationToken ct)
    {
        await _deviceGate.WaitAsync(ct);
        try
        {
            return await action();
        }
        finally
        {
            _deviceGate.Release();
        }
    }

    [RelayCommand(CanExecute = nameof(CanRecheck))]
    private async Task RecheckAsync()
    {
        IsRechecking = true;
        try
        {
            ApplyConnection(await WithDeviceAsync(() =>
            {
                _services.Monitor.Forget();
                return _services.Monitor.PollAsync(_closing.Token);
            }, _closing.Token));
        }
        catch (OperationCanceledException)
        {
            // The window is closing.
        }
        finally
        {
            IsRechecking = false;
        }
    }

    private bool CanRecheck => !IsRechecking && !IsInstalling;

    [RelayCommand]
    private async Task RebootToFastbootAsync()
    {
        if (Connection.State is not { Kind: ConnectionKind.Android, Serial: { } serial }) return;
        try
        {
            _services.Log.Info($"$ adb -s {serial} reboot bootloader");
            await _services.Adb.RebootToBootloaderAsync(serial, _closing.Token);
        }
        catch (InstallerException e)
        {
            _services.Log.Error(e.Message);
        }
    }

    // ---- Installation -----------------------------------------------------------------------------------------------

    /// <summary>The only way to start writing: the page with the plan is open, the box is checked and every check has passed.</summary>
    private bool CanConfirm => IsRiskAccepted && CanStart && CurrentPage.Page == Page.Confirm;

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private async Task ConfirmInstallAsync()
    {
        if (!CanConfirm || Plan is not { } plan || DeviceReport?.Serial is not { } serial) return;
        var confirmation = new InstallConfirmation(serial, plan.Fingerprint);
        _services.Log.Info(Loc.T("Пользователь подтвердил установку и удаление данных", "The user confirmed the installation and the data loss"));

        using var cancellation = _installation = new CancellationTokenSource();
        Result = null;
        IsRebooted = false;
        IsPastPointOfNoReturn = false;
        IsCancelling = false;
        ShowStages(plan);
        IsInstalling = true;
        Open(Page.Install);
        Activity.Add(LogLevel.Info, () => Loc.T($"Установка {plan.Profile.Name} начата", $"Installation of {plan.Profile.Name} started"), () => serial);
        _startedAt = DateTime.UtcNow;
        _clock.Start();
        await _deviceGate.WaitAsync();
        try
        {
            Result = await _services.InstallerFor(plan.Profile).RunAsync(plan, confirmation, _services.Log, this, cancellation.Token);
        }
        catch (Exception e)
        {
            // An unexpected exception must end as a visible failure, never as a silent success.
            _services.Log.Error(e.ToString());
            Result = new InstallResult(InstallOutcome.Failed, IsPastPointOfNoReturn, e.Message, Stages.Select(s => s.Update).ToArray(), TimeSpan.Zero);
        }
        finally
        {
            _deviceGate.Release();
            _installation = null;
            IsInstalling = false;
            _clock.Stop();
        }

        var result = Result;
        Activity.Add(result.Outcome switch { InstallOutcome.Succeeded => LogLevel.Success, InstallOutcome.Cancelled => LogLevel.Warning, _ => LogLevel.Error },
            () => result.Outcome switch
            {
                InstallOutcome.Succeeded => Loc.T($"{plan.Profile.Name} установлена", $"{plan.Profile.Name} is installed"),
                InstallOutcome.Cancelled => Loc.T("Установка отменена", "Installation cancelled"),
                _ => Loc.T("Установка не завершена", "Installation did not finish")
            }, () => result.Message);
        CompletedStages.Clear();
        foreach (var stage in Result.Stages) CompletedStages.Add(new StageViewModel(stage, null));
        Open(Page.Complete);
        // A new installation needs a new device check and a new confirmation.
        ClearDeviceReport();
    }

    [RelayCommand(CanExecute = nameof(CanCancelInstall))]
    private void CancelInstall()
    {
        IsCancelling = true;
        _installation?.Cancel();
    }

    private bool CanCancelInstall => IsInstalling && !IsPastPointOfNoReturn && !IsCancelling;

    void IInstallObserver.OnStage(StageUpdate update) => Dispatcher.UIThread.Post(() =>
    {
        var stage = Stages.FirstOrDefault(s => s.Update.Id == update.Id);
        if (stage is not null) stage.Update = update;
        if (update.Status != StageStatus.Running) return;
        InstallStage = update.Title;
        InstallActivity = stage?.Description ?? "";
    });

    void IInstallObserver.OnProgress(double fraction, string? activity) => Dispatcher.UIThread.Post(() =>
    {
        InstallFraction = Math.Max(InstallFraction, fraction);
        if (activity is not null) InstallActivity = CollapseSpaces(activity);
    });

    void IInstallObserver.OnPointOfNoReturn() => Dispatcher.UIThread.Post(() => IsPastPointOfNoReturn = true);

    private static string CollapseSpaces(string text) => string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    [RelayCommand(CanExecute = nameof(CanRebootPhone))]
    private async Task RebootPhoneAsync()
    {
        if (Connection.State is not { Kind: ConnectionKind.Fastboot, Serial: { } serial })
        {
            _services.Log.Warning(Loc.T("Телефон не в Fastboot. Перезагрузите его кнопкой питания.", "The phone is not in Fastboot. Reboot it with the power button."));
            return;
        }
        await _deviceGate.WaitAsync();
        try
        {
            _services.Log.Info($"$ fastboot -s {serial} reboot");
            var result = await _services.Fastboot.RebootAsync(serial, _services.Log.Info);
            if (result.Succeeded)
            {
                IsRebooted = true;
                _services.Log.Success(Loc.T("Телефон перезагружается", "The phone is rebooting"));
            }
            else _services.Log.Error(result.Error);
        }
        catch (InstallerException e)
        {
            _services.Log.Error(e.Message);
        }
        finally
        {
            _deviceGate.Release();
        }
    }

    private bool CanRebootPhone => IsSuccess && !IsRebooted;

    [RelayCommand]
    private async Task OpenLogFileAsync()
    {
        if (_services.Log.FilePath is { } path) await _dialogs.OpenFileAsync(path);
        else await Log.SaveCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private Task OpenRepositoryAsync() => _dialogs.OpenUrlAsync(AppInfo.RepositoryUrl);

    [RelayCommand]
    private Task OpenIssuesAsync() => _dialogs.OpenUrlAsync(new Uri(AppInfo.RepositoryUrl + "/issues"));

    [RelayCommand]
    private Task OpenLicencesAsync() => _dialogs.OpenUrlAsync(new Uri(AppInfo.RepositoryUrl + "/blob/main/THIRD-PARTY.md"));

    public void ChangeLanguage(AppLanguage language)
    {
        if (IsInstalling || language == Loc.Language) return;
        Loc.Language = language;
        _services.Settings.Language = language == AppLanguage.Russian ? "ru" : "en";
        _services.SaveSettings();
        // Most texts are computed on access; the reports and the plan are produced again here.
        foreach (var item in Systems) item.RefreshCommand.Execute(null);
        if (ArchiveReport is not null || IsVerifying) _ = VerifyArchiveAsync();
        Diagnostics.Show(SelectedSystem);
        // The view that asked for the change is replaced, so it has to finish its own work first.
        Dispatcher.UIThread.Post(() => LanguageChanged?.Invoke());
    }

    public void Dispose()
    {
        _closing.Cancel();
        _clock.Stop();
        foreach (var system in Systems) system.CancelDownloadCommand.Execute(null);
        Log.Dispose();
    }

    /// <summary>Drops updates that are too small to see, so that hashing gigabytes does not flood the UI thread.</summary>
    private sealed class ThrottledProgress(Action<double> report) : IProgress<double>
    {
        private double _last = -1;

        public void Report(double value)
        {
            if (value - _last < 0.005 && value < 1) return;
            _last = value;
            Dispatcher.UIThread.Post(() => report(value));
        }
    }
}
