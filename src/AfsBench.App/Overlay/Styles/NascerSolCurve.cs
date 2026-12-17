using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay.Styles;

/// <summary>
/// Curva suave dos últimos quadros: cada tempo de quadro (ms) vira FPS (1000 / ms), a série é encolhida para poucos
/// pontos, suavizada e desenhada com uma linha branca e uma área que some para baixo. Sem dados, mostra uma linha reta.
/// </summary>
public sealed class NascerSolCurve : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty =
        AvaloniaProperty.Register<NascerSolCurve, IReadOnlyList<double>?>(nameof(Values));

    private const int MaxPoints = 30;
    private const double Pad = 10;

    static NascerSolCurve() => AffectsRender<NascerSolCurve>(ValuesProperty);

    /// <summary>Tempos de quadro em ms.</summary>
    public IReadOnlyList<double>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 0 : available.Width, double.IsNaN(Height) ? 60 : Height);

    /// <summary>FPS de cada tempo de quadro válido, em até <see cref="MaxPoints"/> pontos (média de cada trecho).</summary>
    internal static IReadOnlyList<double> Series(IReadOnlyList<double>? frameTimes)
    {
        if (frameTimes is null)
            return [];
        var fps = new List<double>(frameTimes.Count);
        foreach (var ms in frameTimes)
            if (double.IsFinite(ms) && ms > 0.05)
                fps.Add(1000 / ms);
        if (fps.Count <= MaxPoints)
            return Smooth(fps);
        var res = new double[MaxPoints];
        for (int i = 0; i < MaxPoints; i++)
        {
            int a = i * fps.Count / MaxPoints, b = Math.Max(a + 1, (i + 1) * fps.Count / MaxPoints);
            double sum = 0;
            for (int j = a; j < b; j++)
                sum += fps[j];
            res[i] = sum / (b - a);
        }
        return Smooth(res);
    }

    // Média móvel de 5 pontos: tira o serrilhado e deixa a curva suave como no desenho.
    private static double[] Smooth(IReadOnlyList<double> v)
    {
        var r = new double[v.Count];
        for (int i = 0; i < v.Count; i++)
        {
            int a = Math.Max(0, i - 2), b = Math.Min(v.Count - 1, i + 2);
            double sum = 0;
            for (int j = a; j <= b; j++)
                sum += v[j];
            r[i] = sum / (b - a + 1);
        }
        return r;
    }

    internal static IReadOnlyList<Point> Points(IReadOnlyList<double> s, Size size)
    {
        var pts = new List<Point>();
        double w = size.Width, h = size.Height;
        if (s.Count == 0)
        {
            pts.Add(new Point(0, h * 0.5));
            pts.Add(new Point(w, h * 0.5));
            return pts;
        }
        if (s.Count == 1)
            return [new Point(0, h * 0.5), new Point(w, h * 0.5)];
        double min = s.Min(), max = s.Max();
        // Faixa mínima: uma série quase reta não é esticada até o topo.
        double span = Math.Max(max - min, Math.Max(1, (max + min) / 2 * 0.15));
        double mid = (max + min) / 2;
        double lo = mid - span / 2;
        double usable = Math.Max(0, h - 2 * Pad);
        for (int i = 0; i < s.Count; i++)
            pts.Add(new Point(i * w / (s.Count - 1), Pad + (1 - (s[i] - lo) / span) * usable));
        return pts;
    }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 1 || h <= 1)
            return;
        var pts = Points(Series(Values), Bounds.Size);

        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(pts[0], false);
            Curve(g, pts);
            g.EndFigure(false);
        }
        var area = new StreamGeometry();
        using (var g = area.Open())
        {
            g.BeginFigure(new Point(pts[0].X, h), true);
            g.LineTo(pts[0]);
            Curve(g, pts);
            g.LineTo(new Point(pts[^1].X, h));
            g.EndFigure(true);
        }
        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = [new GradientStop(Color.FromArgb(140, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)],
        };
        ctx.DrawGeometry(fill, null, area);
        ctx.DrawGeometry(null, new Pen(Brushes.White, 3.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), line);
        ctx.DrawEllipse(Brushes.White, null, pts[^1], 5.5, 5.5);
    }

    // Catmull-Rom convertida em curvas de Bézier: passa por todos os pontos, sem cantos.
    private static void Curve(StreamGeometryContext g, IReadOnlyList<Point> p)
    {
        for (int i = 0; i < p.Count - 1; i++)
        {
            var p0 = p[Math.Max(i - 1, 0)];
            var p1 = p[i];
            var p2 = p[i + 1];
            var p3 = p[Math.Min(i + 2, p.Count - 1)];
            var c1 = new Point(p1.X + (p2.X - p0.X) / 6, p1.Y + (p2.Y - p0.Y) / 6);
            var c2 = new Point(p2.X - (p3.X - p1.X) / 6, p2.Y - (p3.Y - p1.Y) / 6);
            g.CubicBezierTo(c1, c2, p2);
        }
    }
}
