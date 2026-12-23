using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using DavinciHub.App.Services;
using DavinciHub.App.Views;

namespace DavinciHub.App;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = AppServices.CreateDefault();
            Dispatcher.UIThread.UnhandledException += (_, e) => services.Log.Error(e.Exception.ToString());
            desktop.MainWindow = new MainWindow(services);
            desktop.Exit += (_, _) => services.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
