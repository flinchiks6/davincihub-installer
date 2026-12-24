using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Diagnostics;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Install;
using DavinciHub.Core.Logging;
using DavinciHub.Core.Processes;
using DavinciHub.Core.Profiles;
using DavinciHub.Core.Releases;

namespace DavinciHub.App.Services;

/// <summary>Composition root. Tests replace the process runner, the HTTP client and the directories.</summary>
public sealed class AppServices : IDisposable
{
    private readonly HttpClient _http;

    public AppServices(AppPaths paths, string systemsDirectory, HttpClient http, IProcessRunner runner, PlatformAdapter adapter,
        string? bundledTools = null, string? gitHubToken = null)
    {
        _http = http;
        Paths = paths;
        Settings = AppSettings.Load(paths.SettingsFile);
        Loc.Language = Settings.Language switch
        {
            "ru" => AppLanguage.Russian,
            "en" => AppLanguage.English,
            _ => Loc.DetectSystemLanguage()
        };
        Log = new SessionLog(Settings.SaveLogs ? paths.Logs : null);
        if (Settings.WorkingDirectory is { Length: > 0 } work)
        {
            // An external drive may be missing today; the setting is kept for the next start.
            if (Directory.Exists(work)) paths.WorkingDirectory = work;
            else Log.Warning(Loc.T($"Рабочая папка недоступна: {work}. Используется стандартная.", $"The working directory is not available: {work}. Using the default one."));
        }

        Catalog = OsCatalog.Load(systemsDirectory);
        Releases = new GitHubReleaseService(http, paths.Cache, gitHubToken);
        Downloads = new DownloadService(http, gitHubToken);
        Updates = new UpdateService(http, gitHubToken);
        Tools = new PlatformTools(adapter, () => Settings.PlatformToolsDirectory, bundledTools);
        Fastboot = new FastbootClient(runner, Tools);
        Adb = new AdbClient(runner, Tools);
        Monitor = new DeviceMonitor(Fastboot, Adb);
        Inspector = new DeviceInspector(Fastboot);
        Installers = [new InstallEngine(Fastboot, Inspector, paths)];
        Report = new ReportTest(paths, Log, Tools);
        Diagnostics =
        [
            new AdbTest(Adb, Tools),
            new FastbootTest(Fastboot),
            new DiskSpaceTest(paths),
            new ConnectionTest(Fastboot, Adb),
            new RequiredFilesTest(),
            new ImageCompatibilityTest(() => Verifier, Log),
            Report
        ];
    }

    public AppPaths Paths { get; }
    public AppSettings Settings { get; }
    public SessionLog Log { get; }
    public OsCatalog Catalog { get; }
    public GitHubReleaseService Releases { get; }
    public DownloadService Downloads { get; }
    public UpdateService Updates { get; }

    /// <summary>Created on demand because the working directory can be changed in the settings.</summary>
    public ArchiveVerifier Verifier => new(Paths.Work);
    public PlatformTools Tools { get; }
    public FastbootClient Fastboot { get; }
    public AdbClient Adb { get; }
    public DeviceMonitor Monitor { get; }
    public DeviceInspector Inspector { get; }

    /// <summary>One entry for every <see cref="InstallMethod"/> this version supports.</summary>
    public IReadOnlyList<IInstaller> Installers { get; }

    /// <summary>In the order they run. The report comes last because it contains the results of the others.</summary>
    public IReadOnlyList<DiagnosticTest> Diagnostics { get; }
    public ReportTest Report { get; }

    public IInstaller InstallerFor(OsProfile profile) => Installers.Single(i => i.Method == profile.Scenario.Method);

    public static AppServices CreateDefault() => new(AppPaths.CreateDefault(), OsCatalog.DefaultDirectory, GitHubReleaseService.CreateHttpClient(),
        new ProcessRunner(), PlatformAdapter.Current, gitHubToken: Environment.GetEnvironmentVariable("DAVINCIHUB_GITHUB_TOKEN"));

    public void SaveSettings()
    {
        try
        {
            Settings.Save(Paths.SettingsFile);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warning(Loc.T($"Настройки не сохранены: {e.Message}", $"Settings were not saved: {e.Message}"));
        }
    }

    public void Dispose()
    {
        Adb.Dispose();
        Log.Dispose();
        _http.Dispose();
    }
}
