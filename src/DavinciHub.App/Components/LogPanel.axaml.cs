using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Threading;
using DavinciHub.App.ViewModels;

namespace DavinciHub.App.Components;

public sealed partial class LogPanel : UserControl
{
    private LogViewModel? _model;
    private bool _scrollQueued;

    public LogPanel() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_model is not null) _model.Lines.CollectionChanged -= OnLinesChanged;
        _model = DataContext as LogViewModel;
        if (_model is not null) _model.Lines.CollectionChanged += OnLinesChanged;
        QueueScroll();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_model is not null) _model.Lines.CollectionChanged -= OnLinesChanged;
        _model = null;
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e) => QueueScroll();

    private void QueueScroll()
    {
        if (_scrollQueued || _model is not { AutoScroll: true }) return;
        _scrollQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _scrollQueued = false;
            if (_model is { AutoScroll: true, Lines.Count: > 0 } model) Lines.ScrollIntoView(model.Lines.Count - 1);
        }, DispatcherPriority.Background);
    }
}
