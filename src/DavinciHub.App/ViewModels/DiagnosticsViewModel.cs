using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DavinciHub.App.Services;
using DavinciHub.Core.Archives;
using DavinciHub.Core.Diagnostics;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;

namespace DavinciHub.App.ViewModels;

public sealed partial class DiagnosticItemViewModel(DiagnosticTest test, Func<DiagnosticItemViewModel, Task> run) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail), nameof(StatusText), nameof(IsWaiting), nameof(IsRunning), nameof(IsPassed), nameof(IsWarning), nameof(IsFailed), nameof(IsSkipped), nameof(HasProgress))]
    private DiagnosticResult? _result;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProgress))]
    private double _progress;

    public DiagnosticTest Test => test;
    public string Title => test.Title;

    /// <summary>The purpose of the test until there is a result.</summary>
    public string Detail => Result is { Detail.Length: > 0 } result ? result.Detail : test.Description;
    public bool IsWaiting => Result is null;
    public bool IsRunning => Result?.Status == CheckStatus.Running;
    public bool HasProgress => IsRunning && Progress > 0;
    public bool IsPassed => Result?.Status == CheckStatus.Passed;
    public bool IsWarning => Result?.Status == CheckStatus.Warning;
    public bool IsFailed => Result?.Status == CheckStatus.Failed;
    public bool IsSkipped => Result?.Status == CheckStatus.Skipped;

    public string Icon => test.Id switch
    {
        "adb" => "terminal",
        "fastboot" => "zap",
        "space" => "hard-drive",
        "connection" => "usb",
        "files" => "file-archive",
        "image" => "shield-check",
        "report" => "clipboard-check",
        _ => "stethoscope"
    };

    public string StatusText => Result?.Status switch
    {
        CheckStatus.Running => Loc.T("Выполняется", "Running"),
        CheckStatus.Passed => Loc.T("Успешно", "Passed"),
        CheckStatus.Warning => Loc.T("Внимание", "Attention"),
        CheckStatus.Failed => Loc.T("Ошибка", "Failed"),
        CheckStatus.Skipped => Loc.T("Пропущено", "Skipped"),
        _ => Loc.T("Ожидание", "Waiting")
    };

    [RelayCommand]
    private Task RunAsync() => run(this);
}

public sealed record DiagnosticGroupViewModel(string Title, IReadOnlyList<DiagnosticItemViewModel> Items);

/// <summary>Runs the tests that apply to the selected system, one after another.</summary>
public sealed partial class DiagnosticsViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly IDialogService _dialogs;
    private readonly MainViewModel _main;
    private CancellationTokenSource? _run;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    [NotifyCanExecuteChangedFor(nameof(RunAllCommand), nameof(StopCommand))]
    private bool _isRunning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReport))]
    [NotifyCanExecuteChangedFor(nameof(OpenReportCommand), nameof(CopyReportCommand), nameof(SaveReportCommand))]
    private string? _reportPath;

    [ObservableProperty] private string _notice = "";

    public DiagnosticsViewModel(AppServices services, IDialogService dialogs, MainViewModel main)
    {
        _services = services;
        _dialogs = dialogs;
        _main = main;
    }

    /// <summary>The system the tests are for. It is the same choice as on the other pages.</summary>
    public SystemViewModel? System
    {
        get => _main.SelectedSystem;
        set
        {
            if (value is not null) _main.SelectCommand.Execute(value);
        }
    }

    public ObservableCollection<DiagnosticGroupViewModel> Groups { get; } = [];
    private IEnumerable<DiagnosticItemViewModel> Items => Groups.SelectMany(g => g.Items);
    public bool HasReport => ReportPath is not null;

    public string Summary
    {
        get
        {
            var finished = Items.Count(i => !i.IsWaiting && !i.IsRunning);
            var problems = Items.Count(i => i.IsFailed);
            return IsRunning ? Loc.T($"Выполнено {finished} из {Items.Count()}", $"{finished} of {Items.Count()} done")
                : finished == 0 ? Loc.T("Проверки только читают данные и ничего не меняют на телефоне", "The tests only read data and change nothing on the phone")
                : problems == 0 ? Loc.T("Ошибок не найдено", "No errors found")
                : Loc.T($"Ошибок: {problems}", $"Errors: {problems}");
        }
    }

    /// <summary>Shows the tests of a system. Earlier results described another system, so they are dropped.</summary>
    public void Show(SystemViewModel? system)
    {
        _run?.Cancel();
        OnPropertyChanged(nameof(System));
        Groups.Clear();
        ReportPath = null;
        if (system is null) return;
        foreach (var group in _services.Diagnostics.Where(t => t.AppliesTo(system.Profile)).GroupBy(t => t.Group))
            Groups.Add(new DiagnosticGroupViewModel(TitleOf(group.Key), group.Select(t => new DiagnosticItemViewModel(t, RunOneAsync)).ToArray()));
        OnPropertyChanged(nameof(Summary));
    }

    /// <summary>Another archive was selected, so the results for the previous one no longer apply.</summary>
    public void ForgetArchive()
    {
        foreach (var item in Items.Where(i => !i.IsRunning && i.Test.Group == DiagnosticGroup.Image)) item.Result = null;
        OnPropertyChanged(nameof(Summary));
    }

    private static string TitleOf(DiagnosticGroup group) => group switch
    {
        DiagnosticGroup.Tools => Loc.T("Компьютер", "Computer"),
        DiagnosticGroup.Device => Loc.T("Телефон", "Phone"),
        DiagnosticGroup.Image => Loc.T("Образ системы", "System image"),
        _ => Loc.T("Отчёт", "Report")
    };

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task RunAllAsync()
    {
        foreach (var item in Items) item.Result = null;
        return RunAsync(Items.ToArray());
    }

    private bool CanRun => !IsRunning && !_main.IsInstalling;

    private Task RunOneAsync(DiagnosticItemViewModel item) => CanRun ? RunAsync([item]) : Task.CompletedTask;

    private async Task RunAsync(IReadOnlyList<DiagnosticItemViewModel> items)
    {
        if (_main.SelectedSystem is not { } system) return;
        using var cancellation = _run = new CancellationTokenSource();
        IsRunning = true;
        _services.Log.Info(Loc.T($"Диагностика для {system.Name}…", $"Diagnostics for {system.Name}…"));
        try
        {
            foreach (var item in items)
            {
                item.Progress = 0;
                item.Result = new DiagnosticResult(CheckStatus.Running, "");
                OnPropertyChanged(nameof(Summary));
                item.Result = await RunTestAsync(item, system, cancellation.Token);
                Log(item);
            }
            if (items.Count > 1) _main.Activity.Add(Items.Any(i => i.IsFailed) ? LogLevel.Warning : LogLevel.Success, () => Loc.T("Диагностика завершена", "Diagnostics finished"), () => Summary);
        }
        catch (OperationCanceledException)
        {
            foreach (var item in items.Where(i => i.IsRunning)) item.Result = null;
            _services.Log.Info(Loc.T("Диагностика остановлена", "Diagnostics stopped"));
        }
        finally
        {
            if (_run == cancellation) _run = null;
            IsRunning = false;
        }
    }

    private async Task<DiagnosticResult> RunTestAsync(DiagnosticItemViewModel item, SystemViewModel system, CancellationToken ct)
    {
        var context = new DiagnosticContext
        {
            System = system.Profile,
            ArchivePath = _main.ZipPath,
            ArchiveReport = _main.ArchiveReport,
            KnownReleases = system.Lookup?.Known ?? [],
            Completed = Items.Where(i => i != item && i.Result is not null).Select(i => (i.Test, i.Result!)).ToArray()
        };
        try
        {
            Task<DiagnosticResult> Run() => item.Test.RunAsync(context, new Progress<double>(f => item.Progress = f), ct);
            var result = item.Test.UsesDevice ? await _main.WithDeviceAsync(Run, ct) : await Run();
            if (item.Test == _services.Report) ReportPath = _services.Report.FilePath;
            return result;
        }
        catch (Exception e) when (e is InstallerException or IOException or UnauthorizedAccessException)
        {
            return DiagnosticResult.Failed(e.Message);
        }
    }

    private void Log(DiagnosticItemViewModel item)
    {
        if (item.Result is not { } result) return;
        var text = $"{item.Title}: {result.Detail}";
        if (result.Status == CheckStatus.Passed) _services.Log.Success(text);
        else if (result.Status is CheckStatus.Failed or CheckStatus.Warning) _services.Log.Warning(text);
        else _services.Log.Info(text);
    }

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Stop() => _run?.Cancel();

    [RelayCommand(CanExecute = nameof(HasReport))]
    private Task OpenReportAsync() => _dialogs.OpenFileAsync(ReportPath!);

    [RelayCommand(CanExecute = nameof(HasReport))]
    private async Task CopyReportAsync()
    {
        try
        {
            await _dialogs.CopyAsync(await File.ReadAllTextAsync(ReportPath!));
            await ShowNoticeAsync(Loc.T("Скопировано", "Copied"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _services.Log.Error(e.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(HasReport))]
    private async Task SaveReportAsync()
    {
        try
        {
            if (await _dialogs.SaveTextAsync(Path.GetFileName(ReportPath!), await File.ReadAllTextAsync(ReportPath!)) is not null)
                await ShowNoticeAsync(Loc.T("Сохранено", "Saved"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _services.Log.Error(e.Message);
        }
    }

    private async Task ShowNoticeAsync(string text)
    {
        Notice = text;
        await Task.Delay(TimeSpan.FromSeconds(2));
        if (Notice == text) Notice = "";
    }

    public void NotifyInstallationChanged() => RunAllCommand.NotifyCanExecuteChanged();
}
