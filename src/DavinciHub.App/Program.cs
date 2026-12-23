using Avalonia;

namespace DavinciHub.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (CommandLine.TryRun(args, out var exitCode)) return exitCode;
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
