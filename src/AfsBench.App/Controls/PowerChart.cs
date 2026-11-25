using System.Collections.Specialized;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AfsBench.App.Controls;

/// <summary>
/// Gráfico do consumo da placa (os últimos 2 minutos): área clarinha e linha na cor da peça, e a linha tracejada do
/// limite do perfil com o valor à direita. A escala é fixa (0 a Max). Com menos leituras que Slots, a linha cresce
/// a partir da direita. Valores nulos cortam a linha. Só escuta a lista enquanto está na tela.
/// </summary>
public class PowerChart : Control
{
    private const double Topo = 24, Base = 4;
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static readonly StyledProperty<IReadOnlyList<double?>?> ValuesProperty =
        AvaloniaProperty.Register<PowerChart, IReadOnlyList<double?>?>(nameof(Values));
    public static readonly StyledProperty<double> MaxProperty = AvaloniaProperty.Register<PowerChart, double>(nameof(Max), 160);
    public static readonly StyledProperty<double?> LimitProperty = AvaloniaProperty.Register<PowerChart, double?>(nameof(Limit));
    public static readonly StyledProperty<int> SlotsProperty = AvaloniaProperty.Register<PowerChart, int>(nameof(Slots), 120);
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<PowerChart, IBrush?>(nameof(Stroke));
    public static readonly StyledProperty<IBrush?> LimitBrushProperty = AvaloniaProperty.Register<PowerChart, IBrush?>(nameof(LimitBrush));

    static PowerChart()
    {
        AffectsRender<PowerChart>(ValuesProperty, MaxProperty, LimitProperty, SlotsProperty, StrokeProperty, LimitBrushProperty);
        ValuesProperty.Changed.AddClassHandler<PowerChart>((c, _) => c.TrocarLista());
    }

    public IReadOnlyList<double?>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public double Max { get => GetValue(MaxProperty); set => SetValue(MaxProperty, value); }
    public double? Limit { get => GetValue(LimitProperty); set => SetValue(LimitProperty, value); }
    public int Slots { get => GetValue(SlotsProperty); set => SetValue(SlotsProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public IBrush? LimitBrush { get => GetValue(LimitBrushProperty); set => SetValue(LimitBrushProperty, value); }

    private INotifyCollectionChanged? _assinada;

    /// <summary>Quantas listas este controle está escutando agora (0 ou 1). Existe para os testes.</summary>
    internal int AssinaturasAtivas => _assinada is null ? 0 : 1;

    private void TrocarLista()
    {
        if (!this.IsAttachedToVisualTree()) return;
        Desassinar();
        Assinar();
    }

    private void Assinar()
    {
        if (Values is INotifyCollectionChanged n)
        {
            n.CollectionChanged += AoMudarLista;
            _assinada = n;
        }
    }

    private void Desassinar()
    {
        if (_assinada is not null) _assinada.CollectionChanged -= AoMudarLista;
        _assinada = null;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Desassinar();
        Assinar();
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

    /// <summary>Altura (y) de um valor, com a escala fixa de 0 a max (o topo deixa lugar para o texto do limite).</summary>
    public static double Y(double watts, double max, double height) =>
        Topo + (1 - Math.Clamp(watts / (max > 0 ? max : 1), 0, 1)) * Math.Max(0, height - Topo - Base);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 0 || h <= 0) return;

        if (Values is { Count: > 0 } valores && Stroke is { } stroke)
        {
            var slots = Math.Max(Slots, valores.Count);
            var passo = slots > 1 ? w / (slots - 1) : 0;
            var inicio = slots - valores.Count;
            var area = stroke is ISolidColorBrush sc ? new SolidColorBrush(sc.Color, 0.14) : null;
            var pen = new Pen(stroke, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            Point P(int k) => new((inicio + k) * passo, Y(valores[k]!.Value, Max, h));
            var i = 0;
            while (i < valores.Count)
            {
                if (valores[i] is null) { i++; continue; }
                var j = i;
                while (j < valores.Count && valores[j] is not null) j++;
                // Trecho [i, j): área até o chão e a linha por cima. Um ponto sozinho vira uma bolinha.
                if (j - i == 1)
                    context.DrawEllipse(stroke, null, P(i), 1.5, 1.5);
                else
                {
                    if (area is not null)
                    {
                        var fundo = new StreamGeometry();
                        using (var g = fundo.Open())
                        {
                            g.BeginFigure(new Point(P(i).X, h), true);
                            for (var k = i; k < j; k++) g.LineTo(P(k));
                            g.LineTo(new Point(P(j - 1).X, h));
                            g.EndFigure(true);
                        }
                        context.DrawGeometry(area, null, fundo);
                    }
                    var linha = new StreamGeometry();
                    using (var g = linha.Open())
                    {
                        g.BeginFigure(P(i), false);
                        for (var k = i + 1; k < j; k++) g.LineTo(P(k));
                        g.EndFigure(false);
                    }
                    context.DrawGeometry(null, pen, linha);
                }
                i = j;
            }
        }

        if (Limit is { } limite && LimitBrush is { } cor)
        {
            var y = Y(limite, Max, h);
            context.DrawLine(new Pen(cor, 2, new DashStyle([4, 4], 0)), new Point(0, y), new Point(w, y));
            var texto = new FormattedText($"{limite.ToString("0", PtBr)} W", PtBr, FlowDirection.LeftToRight,
                new Typeface(TextElement.GetFontFamily(this)), 14, cor);
            context.DrawText(texto, new Point(w - 6 - texto.Width, y - 4 - texto.Height));
        }
    }
}
