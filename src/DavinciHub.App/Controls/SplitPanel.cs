using Avalonia;
using Avalonia.Controls;

namespace DavinciHub.App.Controls;

/// <summary>A main and a side column; below <see cref="Breakpoint"/> the side column moves under the main one.</summary>
public sealed class SplitPanel : Panel
{
    public static readonly StyledProperty<double> BreakpointProperty = AvaloniaProperty.Register<SplitPanel, double>(nameof(Breakpoint), 780);
    public static readonly StyledProperty<double> SideWidthProperty = AvaloniaProperty.Register<SplitPanel, double>(nameof(SideWidth), 304);
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<SplitPanel, double>(nameof(Spacing), 16);

    static SplitPanel() => AffectsMeasure<SplitPanel>(BreakpointProperty, SideWidthProperty, SpacingProperty);

    public double Breakpoint { get => GetValue(BreakpointProperty); set => SetValue(BreakpointProperty, value); }
    public double SideWidth { get => GetValue(SideWidthProperty); set => SetValue(SideWidthProperty, value); }
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = 0;
        foreach (var (child, column) in Place(availableSize.Width))
        {
            child.Measure(new Size(column.Width, double.PositiveInfinity));
            height = IsWide(availableSize.Width) ? Math.Max(height, child.DesiredSize.Height) : height + child.DesiredSize.Height + (height > 0 ? Spacing : 0);
        }
        return new Size(double.IsInfinity(availableSize.Width) ? Breakpoint : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double y = 0;
        foreach (var (child, column) in Place(finalSize.Width))
        {
            child.Arrange(new Rect(column.X, y, column.Width, IsWide(finalSize.Width) ? finalSize.Height : child.DesiredSize.Height));
            if (!IsWide(finalSize.Width)) y += child.DesiredSize.Height + Spacing;
        }
        return finalSize;
    }

    private bool IsWide(double width) => width >= Breakpoint;

    private IEnumerable<(Control Child, (double X, double Width) Column)> Place(double available)
    {
        var width = double.IsInfinity(available) ? Breakpoint : available;
        var main = IsWide(width) ? width - SideWidth - Spacing : width;
        for (var i = 0; i < Children.Count; i++)
            yield return (Children[i], i == 0 || !IsWide(width) ? (0, main) : (main + Spacing, SideWidth));
    }
}
