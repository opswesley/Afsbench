using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay;

/// <summary>
/// Anel ou arco: trilho apagado e o trecho preenchido até <see cref="Fraction"/> (0 a 1). Ângulos em graus,
/// no sentido horário a partir do topo (padrão: anel completo; velocímetro: início -135, abertura 270).
/// </summary>
public sealed class RingGauge : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<RingGauge, double>(nameof(Fraction));
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<RingGauge, IBrush?>(nameof(Stroke));
    public static readonly StyledProperty<double> ThicknessProperty = AvaloniaProperty.Register<RingGauge, double>(nameof(Thickness), 5);
    public static readonly StyledProperty<double> StartAngleProperty = AvaloniaProperty.Register<RingGauge, double>(nameof(StartAngle));
    public static readonly StyledProperty<double> SweepAngleProperty = AvaloniaProperty.Register<RingGauge, double>(nameof(SweepAngle), 360);
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<RingGauge, IBrush?>(nameof(Track));

    private static readonly IBrush DefaultTrack = new SolidColorBrush(Colors.White, .15);

    static RingGauge() => AffectsRender<RingGauge>(FractionProperty, StrokeProperty, ThicknessProperty, StartAngleProperty, SweepAngleProperty, TrackProperty);

    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public double Thickness { get => GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public double StartAngle { get => GetValue(StartAngleProperty); set => SetValue(StartAngleProperty, value); }
    public double SweepAngle { get => GetValue(SweepAngleProperty); set => SetValue(SweepAngleProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    public override void Render(DrawingContext ctx)
    {
        var r = Math.Min(Bounds.Width, Bounds.Height) / 2 - Thickness / 2 - 1;
        if (r <= 0)
            return;
        var c = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var trackPen = new Pen(Track ?? DefaultTrack, Thickness, lineCap: PenLineCap.Round);
        if (SweepAngle >= 360)
            ctx.DrawEllipse(null, trackPen, c, r, r);
        else
            ctx.DrawGeometry(null, trackPen, Arc(c, r, StartAngle, SweepAngle));
        var sweep = Math.Clamp(Fraction, 0, 1) * Math.Min(SweepAngle, 359.9);
        if (sweep > 0.5)
            ctx.DrawGeometry(null, new Pen(Stroke ?? Brushes.White, Thickness, lineCap: PenLineCap.Round), Arc(c, r, StartAngle, sweep));
    }

    private static StreamGeometry Arc(Point c, double r, double startDeg, double sweepDeg)
    {
        static Point At(Point c, double r, double deg) => new(c.X + r * Math.Sin(deg * Math.PI / 180), c.Y - r * Math.Cos(deg * Math.PI / 180));
        var geo = new StreamGeometry();
        using var g = geo.Open();
        g.BeginFigure(At(c, r, startDeg), false);
        g.ArcTo(At(c, r, startDeg + sweepDeg), new Size(r, r), 0, sweepDeg > 180, SweepDirection.Clockwise);
        g.EndFigure(false);
        return geo;
    }
}
