using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Controls;

/// <summary>
/// Linha fina e suave do último minuto, sem área pintada. A escala é fixa (Min e Max), então uma linha reta
/// não é esticada até o topo. Valores nulos (sem leitura) cortam a linha e nunca viram 0.
/// </summary>
public class SparkLine : Control
{
    private const double Margem = 6;
    private const int Janela = 4;

    public static readonly StyledProperty<IReadOnlyList<double?>?> ValuesProperty =
        AvaloniaProperty.Register<SparkLine, IReadOnlyList<double?>?>(nameof(Values));
    public static readonly StyledProperty<double> MinProperty =
        AvaloniaProperty.Register<SparkLine, double>(nameof(Min), 0);
    public static readonly StyledProperty<double> MaxProperty =
        AvaloniaProperty.Register<SparkLine, double>(nameof(Max), 100);
    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<SparkLine, IBrush?>(nameof(Stroke));

    static SparkLine()
    {
        AffectsRender<SparkLine>(ValuesProperty, MinProperty, MaxProperty, StrokeProperty);
    }

    public IReadOnlyList<double?>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public double Min { get => GetValue(MinProperty); set => SetValue(MinProperty, value); }
    public double Max { get => GetValue(MaxProperty); set => SetValue(MaxProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    /// <summary>Pontos da linha (só dos valores com leitura), com média móvel de 4 pontos.</summary>
    public static IReadOnlyList<Point> Points(IReadOnlyList<double?> values, double min, double max, Size size)
    {
        return Segments(values, min, max, size).SelectMany(s => s).ToList();
    }

    /// <summary>Os mesmos pontos, separados em trechos: cada valor nulo corta a linha.</summary>
    public static IReadOnlyList<IReadOnlyList<Point>> Segments(
        IReadOnlyList<double?> values, double min, double max, Size size)
    {
        var trechos = new List<IReadOnlyList<Point>>();
        if (values.Count == 0) return trechos;

        double faixa = max - min;
        if (faixa <= 0) faixa = 1;
        double alturaUtil = Math.Max(0, size.Height - 2 * Margem);
        double passo = values.Count > 1 ? size.Width / (values.Count - 1) : 0;

        var atual = new List<Point>();
        for (int i = 0; i < values.Count; i++)
        {
            if (values[i] is null)
            {
                if (atual.Count > 0) { trechos.Add(atual); atual = new List<Point>(); }
                continue;
            }
            // Média dos últimos 4 pontos com leitura, sem atravessar um buraco.
            double soma = 0; int n = 0;
            for (int j = i; j >= 0 && n < Janela && values[j] is not null; j--) { soma += values[j]!.Value; n++; }
            double v = Math.Clamp(soma / n, min, max);
            double y = Margem + (1 - (v - min) / faixa) * alturaUtil;
            atual.Add(new Point(i * passo, y));
        }
        if (atual.Count > 0) trechos.Add(atual);
        return trechos;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Values is not { Count: > 0 } valores || Stroke is null) return;

        var pen = new Pen(Stroke, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        foreach (var trecho in Segments(valores, Min, Max, Bounds.Size))
        {
            if (trecho.Count == 1)
            {
                // Um ponto isolado vira uma bolinha, para não sumir.
                context.DrawEllipse(Stroke, null, trecho[0], 1.5, 1.5);
                continue;
            }
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(trecho[0], false);
                for (int i = 1; i < trecho.Count; i++) ctx.LineTo(trecho[i]);
                ctx.EndFigure(false);
            }
            context.DrawGeometry(null, pen, geo);
        }
    }
}
