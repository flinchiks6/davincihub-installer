using System.Runtime.InteropServices;
using System.Text.Json.Serialization;

namespace DavinciHub.Core.Infrastructure;

public enum AppLanguage { Russian, English }

/// <summary>Keeps both translations next to the code that uses them.</summary>
public static class Loc
{
    public static AppLanguage Language { get; set; } = AppLanguage.Russian;

    public static string T(string ru, string en) => Language == AppLanguage.Russian ? ru : en;

    public static AppLanguage DetectSystemLanguage()
    {
        if (OperatingSystem.IsWindows())
            return (GetUserDefaultUILanguage() & 0x3FF) == 0x19 ? AppLanguage.Russian : AppLanguage.English;

        foreach (var name in new[] { "LC_ALL", "LC_MESSAGES", "LANG" })
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrEmpty(value))
                return value.StartsWith("ru", StringComparison.OrdinalIgnoreCase) ? AppLanguage.Russian : AppLanguage.English;
        }
        return AppLanguage.English;
    }

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();
}

public sealed record LocalizedText
{
    [JsonRequired] public string Ru { get; init; } = "";
    [JsonRequired] public string En { get; init; } = "";

    public override string ToString() => Loc.T(Ru, En);
}
