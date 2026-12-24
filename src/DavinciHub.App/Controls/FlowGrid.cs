using Avalonia;
using Avalonia.Controls;

namespace DavinciHub.App.Controls;

/// <summary>Columns of equal width whose number follows the available space. Cards in one row have the same height.</summary>
public sealed class FlowGrid : Panel
{
    public static readonly StyledProperty<double> MinColumnWidthProperty = AvaloniaProperty.Register<FlowGrid, double>(nameof(MinColumnWidth), 320);
    public static readonly StyledProperty<int> MaxColumnsProperty = AvaloniaProperty.Register<FlowGrid, int>(nameof(MaxColumns), 2);
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<FlowGrid, double>(nameof(Spacing), 16);

    static FlowGrid() => AffectsMeasure<FlowGrid>(MinColumnWidthProperty, MaxColumnsProperty, SpacingProperty);

    public double MinColumnWidth { get => GetValue(MinColumnWidthProperty); set => SetValue(MinColumnWidthProperty, value); }
    public int MaxColumns { get => GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (columns, width) = Columns(availableSize.Width);
        double height = 0;
        foreach (var row in Visible().Chunk(columns))
        {
            foreach (var child in row) child.Measure(new Size(width, double.PositiveInfinity));
            height += row.Max(c => c.DesiredSize.Height) + (height > 0 ? Spacing : 0);
        }
        return new Size(columns * width + (columns - 1) * Spacing, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (columns, width) = Columns(finalSize.Width);
        double y = 0;
        foreach (var row in Visible().Chunk(columns))
        {
            var height = row.Max(c => c.DesiredSize.Height);
            for (var i = 0; i < row.Length; i++) row[i].Arrange(new Rect(i * (width + Spacing), y, width, height));
            y += height + Spacing;
        }
        return finalSize;
    }

    private IEnumerable<Control> Visible() => Children.Where(c => c.IsVisible);

    private (int Columns, double Width) Columns(double available)
    {
        if (double.IsInfinity(available)) return (MaxColumns, MinColumnWidth);
        var columns = Math.Clamp((int)((available + Spacing) / (MinColumnWidth + Spacing)), 1, MaxColumns);
        return (columns, Math.Max(0, (available - (columns - 1) * Spacing) / columns));
    }
}
