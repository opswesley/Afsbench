using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Overlay.Styles;

/// <summary>
/// Mini gráfico das Linhas com tendência: só a linha dos últimos 30 s, sem área pintada. A escala se ajusta aos
/// valores, mas nunca fica mais estreita que MinSpan (uma linha quase reta não vira montanha). Sem leitura, só um traço apagado.
/// </summary>
public sealed class TendenciasLinha : Control
{
    private const double Margem = 4;

    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty = AvaloniaProperty.Register<TendenciasLinha, IReadOnlyList<double>?>(nameof(Values));
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<TendenciasLinha, IBrush?>(nameof(Stroke));
    public static readonly StyledProperty<double> MinSpanProperty = AvaloniaProperty.Register<TendenciasLinha, double>(nameof(MinSpan), 10);

    private static readonly IPen Apagado = new ImmutablePen(new ImmutableSolidColorBrush(Colors.White, 0.14), 2);

    static TendenciasLinha() => AffectsRender<TendenciasLinha>(ValuesProperty, StrokeProperty, MinSpanProperty);

    public IReadOnlyList<double>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public double MinSpan { get => GetValue(MinSpanProperty); set => SetValue(MinSpanProperty, value); }

    /// <summary>Pontos da linha no tamanho dado, do mais antigo (esquerda) ao mais novo (direita). Valores fora do normal são ignorados.</summary>
    public static IReadOnlyList<Point> Pontos(IReadOnlyList<double>? valores, double minSpan, Size size)
    {
        var v = valores?.Where(double.IsFinite).ToList() ?? [];
        if (v.Count == 0) return [];
        double lo = v.Min(), hi = v.Max();
        double span = Math.Max(hi - lo, Math.Max(minSpan, 1e-6));
        double centro = (lo + hi) / 2;
        lo = centro - span / 2;
        double util = Math.Max(0, size.Height - 2 * Margem);
        double passo = v.Count > 1 ? size.Width / (v.Count - 1) : 0;
        var pontos = new List<Point>(v.Count);
        for (int i = 0; i < v.Count; i++)
            pontos.Add(new Point(v.Count > 1 ? i * passo : size.Width, Margem + (1 - (v[i] - lo) / span) * util));
        return pontos;
    }

    public override void Render(DrawingContext context)
    {
        var pontos = Pontos(Values, MinSpan, Bounds.Size);
        if (pontos.Count == 0)
        {
            context.DrawLine(Apagado, new Point(0, Bounds.Height / 2), new Point(Bounds.Width, Bounds.Height / 2));
            return;
        }
        if (Stroke is null) return;
        if (pontos.Count == 1)
        {
            context.DrawEllipse(Stroke, null, pontos[0], 2.5, 2.5);
            return;
        }
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(pontos[0], false);
            for (int i = 1; i < pontos.Count; i++) ctx.LineTo(pontos[i]);
            ctx.EndFigure(false);
        }
        context.DrawGeometry(null, new Pen(Stroke, 3, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), geo);
    }
}
