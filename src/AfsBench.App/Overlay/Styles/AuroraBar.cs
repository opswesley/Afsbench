using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay.Styles;

/// <summary>Barrinha arredondada de vidro: trilho apagado e o trecho preenchido até <see cref="Fraction"/> (0 a 1). Usada por Aurora e Fumaça.</summary>
public sealed class AuroraBar : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<AuroraBar, double>(nameof(Fraction));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<AuroraBar, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<AuroraBar, IBrush?>(nameof(Track));

    static AuroraBar() => AffectsRender<AuroraBar>(FractionProperty, FillProperty, TrackProperty);

    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 0 : available.Width, double.IsNaN(Height) ? 6 : Height);

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 0 || h <= 0)
            return;
        var r = h / 2;
        if (Track is { } track)
            ctx.DrawRectangle(track, null, new Rect(0, 0, w, h), r, r);
        var f = double.IsFinite(Fraction) ? Math.Clamp(Fraction, 0, 1) : 0;
        if (f > 0 && Fill is { } fill)
            ctx.DrawRectangle(fill, null, new Rect(0, 0, Math.Max(h, w * f), h), r, r);
    }
}
