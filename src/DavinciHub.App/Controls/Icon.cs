using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace DavinciHub.App.Controls;

/// <summary>Draws an outline icon from <see cref="IconData"/>, or a filled one from <see cref="Data"/>, on a 24x24 grid.</summary>
public sealed class Icon : Control
{
    private const double Grid = 24;

    public static readonly StyledProperty<string?> KindProperty = AvaloniaProperty.Register<Icon, string?>(nameof(Kind));
    public static readonly StyledProperty<string?> DataProperty = AvaloniaProperty.Register<Icon, string?>(nameof(Data));
    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<Icon, double>(nameof(Size), 18);
    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<Icon>();

    private Geometry? _geometry;

    static Icon()
    {
        AffectsRender<Icon>(KindProperty, DataProperty, SizeProperty, ForegroundProperty);
        AffectsMeasure<Icon>(SizeProperty);
    }

    public string? Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public string? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public double Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KindProperty || change.Property == DataProperty) _geometry = null;
    }

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    public override void Render(DrawingContext context)
    {
        var path = Data ?? (Kind is { } kind && IconData.Paths.TryGetValue(kind, out var known) ? known : null);
        if (path is null || Foreground is not { } brush) return;
        _geometry ??= StreamGeometry.Parse(path);

        var scale = Size / Grid;
        var offset = Matrix.CreateTranslation((Bounds.Width - Size) / 2, (Bounds.Height - Size) / 2);
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * offset))
        {
            if (Data is not null) context.DrawGeometry(brush, null, _geometry);
            else context.DrawGeometry(null, new Pen(brush, 1.75, null, PenLineCap.Round, PenLineJoin.Round), _geometry);
        }
    }
}
