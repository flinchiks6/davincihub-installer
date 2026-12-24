using Avalonia;
using Avalonia.Styling;

namespace DavinciHub.App.Services;

public enum AppTheme { Dark, Light, System }

public static class ThemeService
{
    public static AppTheme Parse(string? value) => value switch { "light" => AppTheme.Light, "system" => AppTheme.System, _ => AppTheme.Dark };

    public static string ToSetting(AppTheme theme) => theme switch { AppTheme.Light => "light", AppTheme.System => "system", _ => "dark" };

    public static void Apply(AppTheme theme)
    {
        if (Application.Current is { } app)
            app.RequestedThemeVariant = theme switch { AppTheme.Light => ThemeVariant.Light, AppTheme.System => ThemeVariant.Default, _ => ThemeVariant.Dark };
    }
}
