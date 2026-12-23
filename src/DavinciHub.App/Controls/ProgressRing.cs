using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace DavinciHub.App.Controls;

/// <summary>A thin circular progress indicator. <see cref="Value"/> is a fraction from 0 to 1.</summary>
public sealed class ProgressRing : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<ProgressRing, double>(nameof(Value));
    public static readonly StyledProperty<double> ThicknessProperty = AvaloniaProperty.Register<ProgressRing, double>(nameof(Thickness), 6);
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<ProgressRing, IBrush?>(nameof(Track));
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<ProgressRing, IBrush?>(nameof(Stroke));

    static ProgressRing() => AffectsRender<ProgressRing>(ValueProperty, ThicknessProperty, TrackProperty, StrokeProperty);

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Thickness { get => GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    public override void Render(DrawingContext context)
    {
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = (Math.Min(Bounds.Width, Bounds.Height) - Thickness) / 2;
        if (radius <= 0) return;
        context.DrawEllipse(null, new Pen(Track, Thickness), center, radius, radius);

        var value = Math.Clamp(Value, 0, 1);
        if (value <= 0.0005) return;
        var pen = new Pen(Stroke, Thickness, null, PenLineCap.Round);
        if (value >= 0.9995)
        {
            context.DrawEllipse(null, pen, center, radius, radius);
            return;
        }

        var angle = value * 2 * Math.PI;
        var arc = new StreamGeometry();
        using (var draw = arc.Open())
        {
            draw.BeginFigure(new Point(center.X, center.Y - radius), false);
            draw.ArcTo(new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle)),
                new Size(radius, radius), 0, value > 0.5, SweepDirection.Clockwise);
            draw.EndFigure(false);
        }
        context.DrawGeometry(null, pen, arc);
    }
}
