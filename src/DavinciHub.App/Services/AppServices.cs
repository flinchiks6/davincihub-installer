using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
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

    public AppServices(AppPaths paths, string distroDirectory, HttpClient http, IProcessRunner runner, PlatformAdapter adapter,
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
        Log = new SessionLog(paths.Logs);
        Catalog = DistroCatalog.Load(distroDirectory);
        Releases = new GitHubReleaseService(http, paths.Cache, gitHubToken);
        Downloads = new DownloadService(http, gitHubToken);
        Verifier = new ArchiveVerifier(paths.Work);
        Tools = new PlatformTools(adapter, () => Settings.PlatformToolsDirectory, bundledTools);
        Fastboot = new FastbootClient(runner, Tools);
        Adb = new AdbClient(runner, Tools);
        Monitor = new DeviceMonitor(Fastboot, Adb);
        Inspector = new DeviceInspector(Fastboot);
        Engine = new InstallEngine(Fastboot, Inspector, paths);
    }

    public AppPaths Paths { get; }
    public AppSettings Settings { get; }
    public SessionLog Log { get; }
    public DistroCatalog Catalog { get; }
    public GitHubReleaseService Releases { get; }
    public DownloadService Downloads { get; }
    public ArchiveVerifier Verifier { get; }
    public PlatformTools Tools { get; }
    public FastbootClient Fastboot { get; }
    public AdbClient Adb { get; }
    public DeviceMonitor Monitor { get; }
    public DeviceInspector Inspector { get; }
    public InstallEngine Engine { get; }

    public static AppServices CreateDefault() => new(AppPaths.CreateDefault(), DistroCatalog.DefaultDirectory, GitHubReleaseService.CreateHttpClient(),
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
