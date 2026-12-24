using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using DavinciHub.App.Services;
using DavinciHub.App.ViewModels;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.App.Views;

public sealed partial class MainWindow : Window
{
    private readonly AppServices? _services;

    // Required by the XAML loader.
    public MainWindow() => InitializeComponent();

    public MainWindow(AppServices services, IDialogService? dialogs = null) : this()
    {
        _services = services;
        ThemeService.Apply(ThemeService.Parse(services.Settings.Theme));
        var model = new MainViewModel(services, dialogs ?? new WindowDialogService(() => this));
        // Translated texts are read when a view is created, so a language change creates the views again.
        model.LanguageChanged += () => Content = new MainView();
        DataContext = model;
        Content = new MainView();

        AddHandler(DragDrop.DragEnterEvent, OnDragOver);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => SetDropTarget(false));
        AddHandler(DragDrop.DropEvent, OnDrop);
        Opened += async (_, _) =>
        {
            FitToScreen();
            await model.StartAsync();
        };
        Closing += OnClosing;
        Closed += (_, _) => model.Dispose();
    }

    public MainViewModel? ViewModel => DataContext as MainViewModel;

    /// <summary>The default window is taller than a small laptop screen, which would hide the buttons at the bottom.</summary>
    private void FitToScreen()
    {
        if (Screens.ScreenFromWindow(this) is not { } screen) return;
        var area = screen.WorkingArea;
        var borderWidth = Math.Max(0, (FrameSize?.Width ?? ClientSize.Width) - ClientSize.Width);
        var borderHeight = Math.Max(0, (FrameSize?.Height ?? ClientSize.Height) - ClientSize.Height);
        var width = Math.Min(ClientSize.Width, area.Width / screen.Scaling - borderWidth);
        var height = Math.Min(ClientSize.Height, area.Height / screen.Scaling - borderHeight);
        if (width >= ClientSize.Width && height >= ClientSize.Height) return;

        MinWidth = Math.Min(MinWidth, width);
        MinHeight = Math.Min(MinHeight, height);
        Width = width;
        Height = height;
        Position = new PixelPoint(
            area.X + (int)((area.Width - (width + borderWidth) * screen.Scaling) / 2),
            area.Y + (int)((area.Height - (height + borderHeight) * screen.Scaling) / 2));
    }

    private void SetDropTarget(bool value)
    {
        if (ViewModel is { } model) model.IsDropTarget = value && !model.IsInstalling;
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var accepted = ViewModel is { IsInstalling: false } && FindZip(e) is not null;
        e.DragEffects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
        SetDropTarget(accepted);
        e.Handled = true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        SetDropTarget(false);
        if (FindZip(e) is { } path) ViewModel?.UseZip(path);
        e.Handled = true;
    }

    private static string? FindZip(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath())
            .FirstOrDefault(p => p is not null && p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && File.Exists(p));

    /// <summary>Closing the application would interrupt fastboot, so it is refused while a partition is being written.</summary>
    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (ViewModel is not { IsInstalling: true } model) return;
        e.Cancel = true;
        _services!.Log.Warning(Loc.T("Окно нельзя закрыть, пока идёт установка.", "The window cannot be closed while the installation is running."));
        if (model.CancelInstallCommand.CanExecute(null))
            _services.Log.Info(Loc.T("Сначала нажмите «Отменить».", "Press Cancel first."));
    }
}
