using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using DavinciHub.App.ViewModels;

namespace DavinciHub.App.Components;

/// <summary>The overall progress, the current stage and the list of all stages.</summary>
public sealed partial class InstallationProgress : UserControl
{
    private MainViewModel? _model;

    public InstallationProgress() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Follow(DataContext as MainViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Follow(null);
    }

    private void Follow(MainViewModel? model)
    {
        if (_model is not null) _model.PropertyChanged -= OnModelChanged;
        _model = model;
        if (_model is not null) _model.PropertyChanged += OnModelChanged;
    }

    /// <summary>In a small window the list is longer than its place, so it follows the running stage.</summary>
    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.InstallStage)) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (_model?.Stages.FirstOrDefault(s => s.IsRunning) is { } stage) List.Show(stage);
        }, DispatcherPriority.Background);
    }
}
