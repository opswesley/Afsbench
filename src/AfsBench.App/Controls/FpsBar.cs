using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Controls;

/// <summary>
/// Barra do FPS de um jogo: o trilho, a parte cheia até o valor e, quando o monitor é conhecido, um risco nos Hz dele
/// (passou do risco, o jogo roda acima do que o monitor mostra). Sem Hz, não desenha o risco.
/// </summary>
public class FpsBar : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<FpsBar, double>(nameof(Value));
    public static readonly StyledProperty<double> MaxProperty = AvaloniaProperty.Register<FpsBar, double>(nameof(Max), 240);
    public static readonly StyledProperty<int?> HzProperty = AvaloniaProperty.Register<FpsBar, int?>(nameof(Hz));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<FpsBar, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<FpsBar, IBrush?>(nameof(Track));
    public static readonly StyledProperty<IBrush?> MarkProperty = AvaloniaProperty.Register<FpsBar, IBrush?>(nameof(Mark));

    /// <summary>Altura da barra em si (o risco passa 4 para cima e para baixo).</summary>
    public const double BarHeight = 12;

    static FpsBar() => AffectsRender<FpsBar>(ValueProperty, MaxProperty, HzProperty, FillProperty, TrackProperty, MarkProperty);

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    /// <summary>FPS que enche a barra toda.</summary>
    public double Max { get => GetValue(MaxProperty); set => SetValue(MaxProperty, value); }
    /// <summary>Hz do monitor principal; null não desenha o risco.</summary>
    public int? Hz { get => GetValue(HzProperty); set => SetValue(HzProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public IBrush? Mark { get => GetValue(MarkProperty); set => SetValue(MarkProperty, value); }

    /// <summary>Posição (0 a 1) do risco dos Hz, ou null quando não há risco. Existe para os testes.</summary>
    internal double? MarkPosition => Hz is { } hz && hz > 0 && Max > 0 ? Math.Clamp(hz / Max, 0, 1) : null;

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 120 : availableSize.Width, BarHeight + 8);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var w = Bounds.Width;
        if (w <= 0)
            return;
        var top = (Bounds.Height - BarHeight) / 2;
        context.DrawRectangle(Track, null, new Rect(0, top, w, BarHeight), 6, 6);
        if (Max > 0 && Value > 0)
        {
            // Barra curta demais some: o mínimo é um círculo da altura da barra.
            var fw = Math.Max(BarHeight, Math.Min(1, Value / Max) * w);
            context.DrawRectangle(Fill, null, new Rect(0, top, fw, BarHeight), 6, 6);
        }
        if (MarkPosition is { } p)
            context.DrawRectangle(Mark, null, new Rect(Math.Min(w - 2, p * w - 1), top - 4, 2, BarHeight + 8));
    }
}
