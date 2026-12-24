using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using DavinciHub.App.ViewModels;

namespace DavinciHub.App.Components;

/// <summary>The live log of the session.</summary>
public sealed partial class LogPanel : UserControl
{
    private LogViewModel? _model;
    private bool _scrollQueued;

    public LogPanel()
    {
        InitializeComponent();
        Lines.AddHandler(ScrollViewer.ScrollChangedEvent, OnScrollChanged);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_model is not null) _model.Lines.CollectionChanged -= OnLinesChanged;
        _model = DataContext as LogViewModel;
        if (_model is not null) _model.Lines.CollectionChanged += OnLinesChanged;
        QueueScroll();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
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
            if (_model is { AutoScroll: true }) ScrollToEnd();
        }, DispatcherPriority.Background);
    }

    /// <summary>The height of lines that were never shown is an estimate, so the end moves while it is being approached.</summary>
    /// <remarks>ListBox.ScrollIntoView is not used: it also scrolls the page around the log and can leave a stray copy of the line behind.</remarks>
    private void ScrollToEnd()
    {
        if (Lines.Scroll is not ScrollViewer scroll) return;
        for (var i = 0; i < 4; i++)
        {
            Lines.UpdateLayout();
            if (IsAtEnd(scroll.Offset.Y, scroll.Extent.Height, scroll.Viewport.Height)) return;
            scroll.ScrollToEnd();
        }
    }

    private static bool IsAtEnd(double offset, double extent, double viewport) => offset >= extent - viewport - 1;

    /// <summary>Stays at the end when lines wrap differently or the window changes its size.</summary>
    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (e.OffsetDelta.Y != 0 || (e.ExtentDelta.Y == 0 && e.ViewportDelta.Y == 0) || Lines.Scroll is not ScrollViewer scroll) return;
        if (IsAtEnd(scroll.Offset.Y, scroll.Extent.Height - e.ExtentDelta.Y, scroll.Viewport.Height - e.ViewportDelta.Y)) QueueScroll();
    }
}
