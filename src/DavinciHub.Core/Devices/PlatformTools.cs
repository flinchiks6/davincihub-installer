using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Devices;

/// <summary>Finds adb and fastboot: the user's directory first, then the bundled copy, the Android SDK and PATH.</summary>
public sealed class PlatformTools(PlatformAdapter adapter, Func<string?>? customDirectory = null, string? bundledDirectory = null)
{
    private readonly string _bundled = bundledDirectory ?? Path.Combine(AppContext.BaseDirectory, "platform-tools");

    public PlatformAdapter Adapter => adapter;

    public string? Find(string tool)
    {
        var name = adapter.ExecutableName(tool);
        foreach (var directory in Directories())
        {
            try
            {
                var path = Path.Combine(directory, name);
                if (!File.Exists(path)) continue;
                adapter.Prepare(path);
                return Path.GetFullPath(path);
            }
            catch (ArgumentException)
            {
                // PATH may contain entries that are not valid paths.
            }
        }
        return null;
    }

    public string Require(string tool) => Find(tool) ?? throw new InstallerException(Loc.T(
        $"{tool} не найден. Укажите папку Android Platform Tools.", $"{tool} was not found. Select the Android Platform Tools directory."));

    private IEnumerable<string> Directories()
    {
        if (customDirectory?.Invoke() is { Length: > 0 } custom) yield return custom;
        yield return _bundled;
        foreach (var variable in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
            if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } sdk) yield return Path.Combine(sdk, "platform-tools");
        foreach (var directory in adapter.SdkDirectories()) yield return directory;
        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            yield return directory.Trim('"');
    }
}
