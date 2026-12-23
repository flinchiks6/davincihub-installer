using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DavinciHub.App.Services;
using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Install;

namespace DavinciHub.App.ViewModels;

/// <summary>Coordinates the whole path from choosing a distribution to the finished installation.</summary>
public sealed partial class MainViewModel : ObservableObject, IInstallObserver, IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2.5);

    private readonly AppServices _services;
    private readonly IDialogService _dialogs;
    private readonly PageViewModel[] _pages;
    private readonly CancellationTokenSource _closing = new();

    // Only one fastboot process may talk to the phone at a time.
    private readonly SemaphoreSlim _deviceGate = new(1, 1);
    private CancellationTokenSource? _verification;
    private CancellationTokenSource? _installation;

    [ObservableProperty] private PageViewModel _currentPage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LockReason), nameof(IsLocked))]
    private DistroViewModel? _selectedDistro;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasZip), nameof(ZipName), nameof(ZipDirectory), nameof(ContinueText))]
    private string? _zipPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsArchiveValid), nameof(IsArchiveInvalid), nameof(ArchiveSummary))]
    private VerificationReport? _archiveReport;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDeviceReady), nameof(DeviceSummary))]
    private DeviceReport? _deviceReport;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchiveSummary))]
    [NotifyCanExecuteChangedFor(nameof(VerifyArchiveCommand), nameof(PickZipCommand))]
    private bool _isVerifying;

    [ObservableProperty] private double _verifyFraction;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeviceSummary))]
    [NotifyCanExecuteChangedFor(nameof(CheckDeviceCommand))]
    private bool _isCheckingDevice;

    [ObservableProperty] private InstallPlan? _plan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy), nameof(CanStart))]
    [NotifyCanExecuteChangedFor(nameof(CancelInstallCommand), nameof(PickZipCommand), nameof(ToggleLanguageCommand), nameof(RequestInstallCommand))]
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
    [ObservableProperty] private bool _isConfirming;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmInstallCommand))]
    private bool _isRiskAccepted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(IsSuccess), nameof(IsFailure), nameof(IsCancelled), nameof(ResultTitle), nameof(ResultText), nameof(ResultIcon), nameof(NextSteps))]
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
        Log = new LogViewModel(services.Log, dialogs);
        Connection = new ConnectionViewModel(services.Tools.Adapter);
        Distros = services.Catalog.Profiles.Select(p => new DistroViewModel(p, services, dialogs, OnDownloadedAsync)).ToArray();
        foreach (var error in services.Catalog.Errors)
            services.Log.Error(Loc.T($"Профиль дистрибутива пропущен: {error.Directory}: {error.Message}", $"Distribution profile skipped: {error.Directory}: {error.Message}"));

        _pages = [new HomePageViewModel(this), new DistroPageViewModel(this), new VerifyPageViewModel(this), new InstallPageViewModel(this), new CompletePageViewModel(this)];
        Navigation =
        [
            new NavItemViewModel(_pages[0], () => Loc.T("Главная", "Home"), "house"),
            new NavItemViewModel(_pages[1], () => Loc.T("Дистрибутив", "Distribution"), "layers"),
            new NavItemViewModel(_pages[2], () => Loc.T("Проверка", "Verification"), "shield-check"),
            new NavItemViewModel(_pages[3], () => Loc.T("Установка", "Installation"), "download"),
            new NavItemViewModel(_pages[4], () => Loc.T("Завершение", "Completion"), "circle-check")
        ];
        CurrentPage = _pages[0];
        if (Distros.Count > 0) Select(Distros[0]);
        UpdateNavigation();
    }

    /// <summary>Raised after the language changes; the window rebuilds its content.</summary>
    public event Action? LanguageChanged;

    public LogViewModel Log { get; }
    public ConnectionViewModel Connection { get; }
    public IReadOnlyList<DistroViewModel> Distros { get; }
    public IReadOnlyList<NavItemViewModel> Navigation { get; }
    public ObservableCollection<CheckItemViewModel> ArchiveChecks { get; } = [];
    public ObservableCollection<CheckItemViewModel> DeviceChecks { get; } = [];
    public ObservableCollection<StageViewModel> Stages { get; } = [];
    public ObservableCollection<StageViewModel> CompletedStages { get; } = [];

    public string VersionText => "v" + AppInfo.Version;
    public string OtherLanguage => Loc.Language == AppLanguage.Russian ? "English" : "Русский";
    public bool IsBusy => IsInstalling;

    public bool HasZip => ZipPath is not null;
    public string ZipName => ZipPath is null ? "" : Path.GetFileName(ZipPath);
    public string ZipDirectory => ZipPath is null ? "" : Path.GetDirectoryName(ZipPath) ?? "";
    public string ContinueText => HasZip ? Loc.T("Перейти к проверке", "Go to verification") : Loc.T("Перейти к установке", "Go to installation");

    public bool IsLocked => SelectedDistro?.IsLocked == true;
    public string LockReason => SelectedDistro?.LockReason ?? "";
    public bool IsArchiveValid => ArchiveReport?.IsValid == true;
    public bool IsArchiveInvalid => ArchiveReport is { IsValid: false };
    public bool IsDeviceReady => DeviceReport?.IsReady == true;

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

    public string ResultText => Result is not { } r ? "" : r.Message;

    public IReadOnlyList<string> NextSteps => Result switch
    {
        { Outcome: InstallOutcome.Succeeded } =>
        [
            Loc.T("Перезагрузите телефон кнопкой ниже или удерживайте «Питание» около 10 секунд.", "Reboot the phone with the button below or hold Power for about 10 seconds."),
            .. SelectedDistro?.Profile.AfterInstall.Select(t => t.ToString()) ?? []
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
        await Task.WhenAll(Distros.Select(d => d.RefreshCommand.ExecuteAsync(null)));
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
        }

        // A report describes one connection; after a reconnect everything has to be checked again.
        if (DeviceReport is not null && DeviceReport.Serial != state.Serial) ClearDeviceReport();
        if (state.Kind == ConnectionKind.Fastboot && CurrentPage.Page is Page.Verify or Page.Install && DeviceReport is null && IsArchiveValid)
            _ = CheckDeviceAsync();
    }

    // ---- Navigation -------------------------------------------------------------------------------------------------

    [RelayCommand]
    private void Navigate(NavItemViewModel item)
    {
        if (item.IsEnabled) Open(item.Target.Page);
    }

    private void Open(Page page)
    {
        CurrentPage = _pages[(int)page];
        UpdateNavigation();
        if (page == Page.Verify && ArchiveReport is null && !IsVerifying && HasZip) _ = VerifyArchiveAsync();
        else if (page == Page.Verify && IsArchiveValid && DeviceReport is null) _ = CheckDeviceAsync();
    }

    private void UpdateNavigation()
    {
        foreach (var item in Navigation)
        {
            item.IsActive = item.Target == CurrentPage;
            item.IsEnabled = !IsInstalling && item.Target.Page switch
            {
                Page.Home or Page.Distro => true,
                Page.Verify => HasZip,
                Page.Install => Plan is not null,
                _ => HasResult
            };
        }
        OnPropertyChanged(nameof(CanStart));
        OpenInstallCommand.NotifyCanExecuteChanged();
        RequestInstallCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void Continue() => Open(HasZip ? Page.Verify : Page.Distro);

    [RelayCommand]
    private void GoHome() => Open(Page.Home);

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void OpenInstall() => Open(Page.Install);

    // ---- Distribution and archive -----------------------------------------------------------------------------------

    [RelayCommand]
    private void Select(DistroViewModel distro)
    {
        if (IsInstalling || distro == SelectedDistro) return;
        foreach (var other in Distros) other.IsSelected = other == distro;
        SelectedDistro = distro;
        // The archive has to be verified against the rules of the new distribution.
        ClearArchiveReport();
        UpdateNavigation();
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

        // The official file name tells which distribution this is; otherwise the current choice stays.
        var matching = Distros.Where(d => d.Profile.Release.MatchesAsset(name)).ToArray();
        if (matching.Length == 1) Select(matching[0]);

        _services.Log.Info(Loc.T($"Выбран архив {path}", $"Selected archive {path}"));
        ClearArchiveReport();
        ZipPath = path;
        Open(Page.Verify);
    }

    private Task OnDownloadedAsync(DistroViewModel distro, string path)
    {
        if (IsInstalling) return Task.CompletedTask;
        Select(distro);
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
        IsConfirming = false;
        if (!IsInstalling && CurrentPage.Page == Page.Install) Open(Page.Verify);
        else UpdateNavigation();
    }

    [RelayCommand(CanExecute = nameof(CanVerifyArchive))]
    private async Task VerifyArchiveAsync()
    {
        if (ZipPath is not { } path || SelectedDistro is not { } distro) return;
        ClearArchiveReport();
        var cancellation = _verification = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        IsVerifying = true;
        VerifyFraction = 0;
        try
        {
            var report = await _services.Verifier.VerifyAsync(path, distro.Profile, distro.Lookup?.Known ?? [], _services.Log,
                result => Dispatcher.UIThread.Post(() =>
                {
                    // An update that arrives after the report is outdated and must not replace the final state.
                    if (_verification == cancellation) CheckItemViewModel.Apply(ArchiveChecks, result);
                }),
                new ThrottledProgress(f => VerifyFraction = f), cancellation.Token);
            // Another archive or distribution may have been chosen in the meantime.
            if (_verification != cancellation || cancellation.IsCancellationRequested) return;
            CheckItemViewModel.Show(ArchiveChecks, report.Checks);
            ArchiveReport = report;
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
        if (IsArchiveValid) await CheckDeviceAsync();
    }

    private bool CanVerifyArchive => !IsVerifying && !IsInstalling;

    // ---- Device -----------------------------------------------------------------------------------------------------

    [RelayCommand(CanExecute = nameof(CanCheckDevice))]
    private async Task CheckDeviceAsync()
    {
        if (IsCheckingDevice || IsInstalling || SelectedDistro is not { } distro || ArchiveReport is not { IsValid: true } archive) return;
        var outdated = false;
        IsCheckingDevice = true;
        try
        {
            await _deviceGate.WaitAsync(_closing.Token);
            try
            {
                DeviceChecks.Clear();
                var finished = false;
                var report = await _services.Inspector.InspectAsync(distro.Profile, archive.Images, _services.Log,
                    result => Dispatcher.UIThread.Post(() =>
                    {
                        if (!finished) CheckItemViewModel.Apply(DeviceChecks, result);
                    }), _closing.Token);
                finished = true;
                outdated = ArchiveReport != archive;
                if (outdated) return;
                CheckItemViewModel.Show(DeviceChecks, report.Checks);
                DeviceReport = report;
                PreparePlan(distro, archive);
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

    private void PreparePlan(DistroViewModel distro, VerificationReport archive)
    {
        Plan = null;
        Stages.Clear();
        if (distro.IsLocked || !IsDeviceReady) return;
        Plan = InstallPlan.Create(distro.Profile, archive);
        ShowStages(Plan);
    }

    private void ShowStages(InstallPlan plan)
    {
        Stages.Clear();
        var descriptions = plan.Steps.ToDictionary(InstallEngine.StepStageId, s => s.Description);
        foreach (var stage in InstallEngine.DescribeStages(plan))
            Stages.Add(new StageViewModel(stage, descriptions.GetValueOrDefault(stage.Id)));
        InstallFraction = 0;
        InstallStage = Loc.T("Готово к запуску", "Ready to start");
        InstallActivity = "";
    }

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

    [RelayCommand]
    private async Task PickToolsAsync()
    {
        if (await _dialogs.PickDirectoryAsync(Loc.T("Папка Android Platform Tools", "Android Platform Tools directory")) is not { } directory) return;
        _services.Settings.PlatformToolsDirectory = directory;
        _services.SaveSettings();
        if (_services.Fastboot.ExecutablePath is null)
            _services.Log.Error(Loc.T($"В папке {directory} нет fastboot", $"There is no fastboot in {directory}"));
    }

    // ---- Installation -----------------------------------------------------------------------------------------------

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void RequestInstall()
    {
        IsRiskAccepted = false;
        IsConfirming = true;
    }

    [RelayCommand]
    private void DismissConfirmation() => IsConfirming = false;

    [RelayCommand(CanExecute = nameof(IsRiskAccepted))]
    private async Task ConfirmInstallAsync()
    {
        if (!IsConfirming || !IsRiskAccepted || !CanStart || Plan is not { } plan || DeviceReport?.Serial is not { } serial) return;
        IsConfirming = false;
        var confirmation = new InstallConfirmation(serial, plan.Fingerprint);
        _services.Log.Info(Loc.T("Пользователь подтвердил установку и удаление данных", "The user confirmed the installation and the data loss"));

        using var cancellation = _installation = new CancellationTokenSource();
        Result = null;
        IsRebooted = false;
        IsPastPointOfNoReturn = false;
        IsCancelling = false;
        ShowStages(plan);
        IsInstalling = true;
        UpdateNavigation();
        await _deviceGate.WaitAsync();
        try
        {
            Result = await _services.Engine.RunAsync(plan, confirmation, _services.Log, this, cancellation.Token);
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
        }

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

    [RelayCommand(CanExecute = nameof(CanToggleLanguage))]
    private void ToggleLanguage()
    {
        Loc.Language = Loc.Language == AppLanguage.Russian ? AppLanguage.English : AppLanguage.Russian;
        _services.Settings.Language = Loc.Language == AppLanguage.Russian ? "ru" : "en";
        _services.SaveSettings();
        // Most texts are computed on access; the reports and the plan are produced again here.
        foreach (var item in Distros) item.RefreshCommand.Execute(null);
        if (ArchiveReport is not null || IsVerifying) _ = VerifyArchiveAsync();
        LanguageChanged?.Invoke();
    }

    private bool CanToggleLanguage => !IsInstalling;

    public void Dispose()
    {
        _closing.Cancel();
        foreach (var distro in Distros) distro.CancelDownloadCommand.Execute(null);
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
