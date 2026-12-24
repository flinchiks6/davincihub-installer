using System.Text.Json;

namespace DavinciHub.Core.Infrastructure;

public sealed class AppSettings
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string? Language { get; set; }
    public string? PlatformToolsDirectory { get; set; }

    /// <summary>"dark", "light" or "system"; anything else means dark.</summary>
    public string? Theme { get; set; }

    /// <summary>See <see cref="AppPaths.WorkingDirectory"/>.</summary>
    public string? WorkingDirectory { get; set; }
    public bool SaveLogs { get; set; } = true;
    public bool DetailedLog { get; set; }
    public bool CheckForUpdates { get; set; } = true;

    public static AppSettings Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Options));
    }
}
