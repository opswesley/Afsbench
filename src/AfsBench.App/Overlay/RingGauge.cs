using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay;

/// <summary>Anel pequeno (estilo vidro): trilho apagado e o arco preenchido até <see cref="Fraction"/> (0 a 1).</summary>
public sealed class RingGauge : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<RingGauge, double>(nameof(Fraction));
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<RingGauge, IBrush?>(nameof(Stroke));

    private static readonly IPen Track = new Pen(new SolidColorBrush(Colors.White, .15), 5);

    static RingGauge() => AffectsRender<RingGauge>(FractionProperty, StrokeProperty);

    public double Fraction
    {
        get => GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public override void Render(DrawingContext ctx)
    {
        var r = Math.Min(Bounds.Width, Bounds.Height) / 2 - 3;
        var c = new Point(Bounds.Width / 2, Bounds.Height / 2);
        ctx.DrawEllipse(null, Track, c, r, r);
        var f = Math.Clamp(Fraction, 0, 0.999);
        if (f <= 0)
            return;
        var start = new Point(c.X, c.Y - r);
        var angle = f * 2 * Math.PI;
        var end = new Point(c.X + r * Math.Sin(angle), c.Y - r * Math.Cos(angle));
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(start, false);
            g.ArcTo(end, new Size(r, r), 0, f > 0.5, SweepDirection.Clockwise);
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(Stroke ?? Brushes.White, 5, lineCap: PenLineCap.Round), geo);
    }
}
