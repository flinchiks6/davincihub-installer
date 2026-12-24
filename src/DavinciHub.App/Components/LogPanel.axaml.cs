using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Threading;
using DavinciHub.App.ViewModels;

namespace DavinciHub.App.Components;

public sealed partial class LogPanel : UserControl
{
    private LogViewModel? _model;
    private bool _scrollQueued;
    private bool _scrolling;

    public LogPanel()
    {
        InitializeComponent();
        // The list follows new lines on its own; the page around it has to stay where the user left it.
        AddHandler(RequestBringIntoViewEvent, (_, e) => e.Handled |= _scrolling);
    }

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
            if (_model is { AutoScroll: true, Lines.Count: > 0 } model) ShowLine(model.Lines.Count - 1);
        }, DispatcherPriority.Background);
    }

    private void ShowLine(int index)
    {
        _scrolling = true;
        // The first pass places the new line by an estimated height; after a real layout its position is exact.
        Lines.ScrollIntoView(index);
        Lines.ItemsPanelRoot?.InvalidateMeasure();
        Lines.UpdateLayout();
        Lines.ScrollIntoView(index);
        _scrolling = false;
    }
}
