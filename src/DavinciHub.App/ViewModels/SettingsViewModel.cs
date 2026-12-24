using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DavinciHub.App.Services;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;
using DavinciHub.Core.Releases;

namespace DavinciHub.App.ViewModels;

/// <summary>Every change takes effect at once and is saved at once.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly IDialogService _dialogs;
    private readonly MainViewModel _main;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UpdateText), nameof(IsUpdateAvailable), nameof(IsUpToDate), nameof(HasUpdateProblem))]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand))]
    private bool _isCheckingForUpdates;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UpdateText), nameof(IsUpdateAvailable), nameof(IsUpToDate), nameof(HasUpdateProblem))]
    private UpdateInfo? _update;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFolderError))]
    private string _folderError = "";

    public SettingsViewModel(AppServices services, IDialogService dialogs, MainViewModel main)
    {
        _services = services;
        _dialogs = dialogs;
        _main = main;
    }

    // ---- Appearance -------------------------------------------------------------------------------------------------

    /// <summary>Order of the segments: dark, light, system.</summary>
    public int ThemeIndex
    {
        get => (int)ThemeService.Parse(_services.Settings.Theme);
        set
        {
            // A list without a selection reports -1 while its view is being replaced.
            if (value < 0 || value == ThemeIndex) return;
            _services.Settings.Theme = ThemeService.ToSetting((AppTheme)value);
            _services.SaveSettings();
            ThemeService.Apply((AppTheme)value);
            OnPropertyChanged();
        }
    }

    /// <summary>Order of the segments: Russian, English.</summary>
    public int LanguageIndex
    {
        get => (int)Loc.Language;
        set
        {
            if (value < 0 || value == LanguageIndex) return;
            _main.ChangeLanguage((AppLanguage)value);
            OnPropertyChanged();
        }
    }

    public bool CanChangeLanguage => !_main.IsInstalling;

    // ---- Folders ----------------------------------------------------------------------------------------------------

    public string DownloadsPath => _services.Paths.Downloads;
    public string WorkPath => _services.Paths.Work;
    public bool HasCustomFolder => _services.Paths.WorkingDirectory is not null;
    public bool HasFolderError => FolderError.Length > 0;

    public string FreeSpace
    {
        get
        {
            try
            {
                return Loc.T($"Свободно {Format.Bytes(DiskSpace.GetFree(DownloadsPath))}", $"{Format.Bytes(DiskSpace.GetFree(DownloadsPath))} free");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return "";
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanChangeFolder))]
    private async Task PickFolderAsync()
    {
        if (await _dialogs.PickDirectoryAsync(Loc.T("Рабочая папка", "Working directory")) is not { } directory || _main.IsInstalling) return;
        try
        {
            // A folder without write access has to be refused now, not in the middle of an installation.
            var probe = Path.Combine(directory, ".davincihub-" + Guid.NewGuid().ToString("N"));
            await File.WriteAllTextAsync(probe, "");
            File.Delete(probe);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            FolderError = Loc.T($"В эту папку нельзя записывать: {e.Message}", $"This folder is not writable: {e.Message}");
            return;
        }
        SetFolder(directory);
    }

    [RelayCommand(CanExecute = nameof(CanResetFolder))]
    private void ResetFolder() => SetFolder(null);

    private bool CanChangeFolder => !_main.IsInstalling;
    private bool CanResetFolder => HasCustomFolder && !_main.IsInstalling;

    private void SetFolder(string? directory)
    {
        _services.Paths.WorkingDirectory = _services.Settings.WorkingDirectory = directory;
        _services.SaveSettings();
        _services.Log.Info(Loc.T($"Рабочая папка: {DownloadsPath}", $"Working directory: {DownloadsPath}"));
        FolderError = "";
        Refresh();
    }

    [RelayCommand]
    private Task OpenFolderAsync()
    {
        Directory.CreateDirectory(DownloadsPath);
        return _dialogs.OpenDirectoryAsync(DownloadsPath);
    }

    public bool HasCustomTools => _services.Settings.PlatformToolsDirectory is { Length: > 0 };
    public bool HasTools => _services.Fastboot.ExecutablePath is not null;
    public string ToolsPath => Path.GetDirectoryName(_services.Fastboot.ExecutablePath) ?? Loc.T("fastboot не найден", "fastboot was not found");

    [RelayCommand(CanExecute = nameof(CanChangeFolder))]
    private async Task PickToolsAsync()
    {
        if (await _dialogs.PickDirectoryAsync(Loc.T("Папка Android Platform Tools", "Android Platform Tools directory")) is not { } directory || _main.IsInstalling) return;
        _services.Settings.PlatformToolsDirectory = directory;
        _services.SaveSettings();
        if (!File.Exists(Path.Combine(directory, _services.Tools.Adapter.ExecutableName("fastboot"))))
            _services.Log.Error(Loc.T($"В папке {directory} нет fastboot", $"There is no fastboot in {directory}"));
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(CanResetTools))]
    private void ResetTools()
    {
        _services.Settings.PlatformToolsDirectory = null;
        _services.SaveSettings();
        Refresh();
    }

    private bool CanResetTools => HasCustomTools && !_main.IsInstalling;

    // ---- Log --------------------------------------------------------------------------------------------------------

    public bool SaveLogs
    {
        get => _services.Settings.SaveLogs;
        set
        {
            if (value == SaveLogs) return;
            _services.Settings.SaveLogs = value;
            _services.SaveSettings();
            if (value) _services.Log.StartFile(_services.Paths.Logs);
            else _services.Log.StopFile();
            Refresh();
        }
    }

    public bool DetailedLog
    {
        get => _services.Settings.DetailedLog;
        set
        {
            if (value == DetailedLog) return;
            _services.Settings.DetailedLog = value;
            _services.SaveSettings();
            _main.Log.ShowDetails = value;
            OnPropertyChanged();
        }
    }

    public string LogsPath => _services.Paths.Logs;

    public string LogsSummary
    {
        get
        {
            var files = LogFiles();
            return Loc.T($"Файлов: {files.Count}, {Format.Bytes(files.Sum(f => f.Length))}", $"Files: {files.Count}, {Format.Bytes(files.Sum(f => f.Length))}");
        }
    }

    [RelayCommand]
    private Task OpenLogsAsync()
    {
        Directory.CreateDirectory(LogsPath);
        return _dialogs.OpenDirectoryAsync(LogsPath);
    }

    /// <summary>Deletes the files of earlier sessions. The file of this session stays.</summary>
    [RelayCommand(CanExecute = nameof(CanClearLogs))]
    private void ClearLogs()
    {
        foreach (var file in LogFiles().Where(IsOld))
        {
            try
            {
                file.Delete();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Another window of the application may still be writing to its log.
            }
        }
        Refresh();
    }

    private bool CanClearLogs => LogFiles().Any(IsOld);
    private bool IsOld(FileInfo file) => file.FullName != _services.Log.FilePath && file.FullName != _services.Report.FilePath;

    private IReadOnlyList<FileInfo> LogFiles()
    {
        try
        {
            var directory = new DirectoryInfo(LogsPath);
            return directory.Exists ? [.. directory.GetFiles("davincihub-*.txt"), .. directory.GetFiles("diagnostics-*.txt")] : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    // ---- Updates ----------------------------------------------------------------------------------------------------

    public string Version => AppInfo.Version;

    public bool AutoCheckForUpdates
    {
        get => _services.Settings.CheckForUpdates;
        set
        {
            if (value == AutoCheckForUpdates) return;
            _services.Settings.CheckForUpdates = value;
            _services.SaveSettings();
            OnPropertyChanged();
        }
    }

    public bool IsUpdateAvailable => !IsCheckingForUpdates && Update?.Status == UpdateStatus.Available;
    public bool IsUpToDate => !IsCheckingForUpdates && Update?.Status == UpdateStatus.UpToDate;
    public bool HasUpdateProblem => !IsCheckingForUpdates && Update?.Status == UpdateStatus.Unavailable;

    public string UpdateText => IsCheckingForUpdates ? Loc.T("Проверяем GitHub…", "Asking GitHub…")
        : Update switch
        {
            null => Loc.T("Проверка ещё не выполнялась", "Not checked yet"),
            { Status: UpdateStatus.Available } u => Loc.T($"Доступна версия {u.Version}", $"Version {u.Version} is available"),
            { Status: UpdateStatus.UpToDate } => Loc.T("Установлена последняя версия", "You have the latest version"),
            var u => u.Message
        };

    [RelayCommand(CanExecute = nameof(CanCheckForUpdates))]
    private async Task CheckForUpdatesAsync()
    {
        IsCheckingForUpdates = true;
        try
        {
            Update = await _services.Updates.CheckAsync(_main.Closing);
            _services.Log.Info(Loc.T($"Проверка обновлений: {UpdateLogText(Update)}", $"Update check: {UpdateLogText(Update)}"));
            if (Update is { Status: UpdateStatus.Available } update)
                _main.Activity.Add(LogLevel.Info, () => Loc.T("Доступна новая версия программы", "A new version of the application is available"), () => update.Version);
        }
        catch (OperationCanceledException)
        {
            // The window is closing.
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    private static string UpdateLogText(UpdateInfo update) => update.Status == UpdateStatus.Unavailable ? update.Message : update.Version;

    private bool CanCheckForUpdates => !IsCheckingForUpdates;

    [RelayCommand]
    private Task OpenUpdateAsync() => _dialogs.OpenUrlAsync(Update?.PageUrl ?? new Uri(AppInfo.RepositoryUrl + "/releases"));

    /// <summary>Files, folders and the state of the installation change outside this page, so it is read again when opened.</summary>
    public void Refresh()
    {
        OnPropertyChanged(string.Empty);
        PickFolderCommand.NotifyCanExecuteChanged();
        ResetFolderCommand.NotifyCanExecuteChanged();
        PickToolsCommand.NotifyCanExecuteChanged();
        ResetToolsCommand.NotifyCanExecuteChanged();
        ClearLogsCommand.NotifyCanExecuteChanged();
    }
}
