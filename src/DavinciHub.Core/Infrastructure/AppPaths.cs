namespace DavinciHub.Core.Infrastructure;

/// <summary>Locations the application writes to. Nothing outside these directories is ever modified.</summary>
public sealed class AppPaths
{
    private readonly string _downloads;

    public AppPaths(string dataDirectory, string downloadDirectory)
    {
        Data = dataDirectory;
        _downloads = downloadDirectory;
    }

    public string Data { get; }

    /// <summary>A folder chosen by the user for archives and temporary images, which take gigabytes. Null means the default locations.</summary>
    public string? WorkingDirectory { get; set; }

    public string Downloads => WorkingDirectory ?? _downloads;
    public string Logs => Path.Combine(Data, "logs");
    public string Cache => Path.Combine(Data, "cache");
    public string Work => WorkingDirectory is null ? Path.Combine(Data, "work") : Path.Combine(WorkingDirectory, "davincihub-work");
    public string SettingsFile => Path.Combine(Data, "settings.json");
    public string InstallLock => Path.Combine(Data, "install.lock");

    public static AppPaths CreateDefault()
    {
        var overridden = Environment.GetEnvironmentVariable("DAVINCIHUB_DATA_DIR");
        var data = !string.IsNullOrWhiteSpace(overridden)
            ? Path.GetFullPath(overridden)
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
                OperatingSystem.IsWindows() ? "DavinciHUB Installer" : "davincihub-installer");
        return new AppPaths(data, Path.Combine(FindUserDownloads() ?? data, "DavinciHUB"));
    }

    private static string? FindUserDownloads()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(home)) return null;

        if (OperatingSystem.IsLinux())
        {
            // XDG user directories are localised ("Загрузки"), so the path must be read, not guessed.
            var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } dir ? dir : Path.Combine(home, ".config");
            try
            {
                foreach (var line in File.ReadLines(Path.Combine(config, "user-dirs.dirs")))
                {
                    if (!line.StartsWith("XDG_DOWNLOAD_DIR=", StringComparison.Ordinal)) continue;
                    var path = line["XDG_DOWNLOAD_DIR=".Length..].Trim().Trim('"').Replace("$HOME", home);
                    if (Directory.Exists(path)) return path;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // No xdg-user-dirs on this system: use the conventional directory below.
            }
        }

        var downloads = Path.Combine(home, "Downloads");
        return Directory.Exists(downloads) ? downloads : null;
    }
}
