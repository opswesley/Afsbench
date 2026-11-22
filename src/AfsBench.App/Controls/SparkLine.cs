using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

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
        ValuesProperty.Changed.AddClassHandler<SparkLine>((s, e) => s.TrocarLista(e.OldValue as IReadOnlyList<double?>, e.NewValue as IReadOnlyList<double?>));
    }

    private IReadOnlyList<double?>? _assinada;

    // Só escuta a lista enquanto o controle está na tela, para uma lista de longa vida não prender controles soltos.
    private void TrocarLista(IReadOnlyList<double?>? antiga, IReadOnlyList<double?>? nova)
    {
        if (!this.IsAttachedToVisualTree()) return;
        Desassinar();
        Assinar(nova);
    }

    private void Assinar(IReadOnlyList<double?>? lista)
    {
        if (lista is INotifyCollectionChanged n)
        {
            n.CollectionChanged += AoMudarLista;
            _assinada = lista;
        }
    }

    private void Desassinar()
    {
        if (_assinada is INotifyCollectionChanged n) n.CollectionChanged -= AoMudarLista;
        _assinada = null;
    }

    /// <summary>Quantas listas este controle está escutando agora (0 ou 1). Existe para os testes.</summary>
    internal int AssinaturasAtivas => _assinada is null ? 0 : 1;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Desassinar();
        Assinar(Values);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Desassinar();
        base.OnDetachedFromVisualTree(e);
    }

    private void AoMudarLista(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // A lista pode mudar em outra thread: o redesenho sempre vai para a thread da tela.
        if (Dispatcher.UIThread.CheckAccess()) InvalidateVisual();
        else Dispatcher.UIThread.Post(InvalidateVisual);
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
            if (!Valido(values[i]))
            {
                if (atual.Count > 0) { trechos.Add(atual); atual = new List<Point>(); }
                continue;
            }
            // Média dos últimos 4 pontos com leitura, sem atravessar um buraco.
            double soma = 0; int n = 0;
            for (int j = i; j >= 0 && n < Janela && Valido(values[j]); j--) { soma += values[j]!.Value; n++; }
            double v = Math.Clamp(soma / n, min, max);
            double y = Margem + (1 - (v - min) / faixa) * alturaUtil;
            atual.Add(new Point(i * passo, y));
        }
        if (atual.Count > 0) trechos.Add(atual);
        return trechos;
    }

    // Nulo, NaN e infinito contam como sem leitura.
    private static bool Valido(double? v) => v is { } x && double.IsFinite(x);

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
