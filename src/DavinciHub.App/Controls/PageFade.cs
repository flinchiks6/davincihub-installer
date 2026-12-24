using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Styling;

namespace DavinciHub.App.Controls;

/// <summary>The old page fades out quickly, the new one appears while moving up a little.</summary>
public sealed class PageFade : IPageTransition
{
    private static readonly Animation Out = Create(TimeSpan.FromMilliseconds(90), new LinearEasing(), 1, 0, 0, 0);
    private static readonly Animation In = Create(TimeSpan.FromMilliseconds(240), new CubicEaseOut(), 0, 1, 10, 0);

    public async Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;
        var running = new List<Task>();
        if (from is not null) running.Add(Out.RunAsync(from, cancellationToken));
        if (to is not null)
        {
            to.IsVisible = true;
            running.Add(In.RunAsync(to, cancellationToken));
        }
        await Task.WhenAll(running);
        if (from is not null && !cancellationToken.IsCancellationRequested) from.IsVisible = false;
    }

    private static Animation Create(TimeSpan duration, Easing easing, double opacityFrom, double opacityTo, double offsetFrom, double offsetTo) => new()
    {
        Duration = duration,
        Easing = easing,
        FillMode = FillMode.Forward,
        Children = { Frame(0, opacityFrom, offsetFrom), Frame(1, opacityTo, offsetTo) }
    };

    private static KeyFrame Frame(double cue, double opacity, double offset) => new()
    {
        Cue = new Cue(cue),
        Setters = { new Setter(Visual.OpacityProperty, opacity), new Setter(TranslateTransform.YProperty, offset) }
    };
}
