using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Controls;

/// <summary>
/// Régua da temperatura até o limite (o .lim dos modelos): faixa de verde a vermelho, de 30 °C até o limite em que o
/// AfsBench para o teste, com um tracinho branco no valor de agora. Fraction vai de 0 (30 °C) a 1 (o limite).
/// </summary>
public class LimitRuler : Control
{
    private const double Faixa = 6;
    private const double Marca = 4;

    // As cores da faixa são as do modelo (verde, amarelo e vermelho), iguais em todos os ambientes.
    private static readonly IBrush Gradiente = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        Opacity = 0.9,
        GradientStops =
        {
            new GradientStop(Color.Parse("#5fe0a2"), 0),
            new GradientStop(Color.Parse("#ffd166"), 0.7),
            new GradientStop(Color.Parse("#ff6b86"), 1),
        },
    }.ToImmutable();

    public static readonly StyledProperty<double> FractionProperty =
        AvaloniaProperty.Register<LimitRuler, double>(nameof(Fraction));

    /// <summary>A borda em volta do tracinho (a cor do cartão), para ele se destacar da faixa.</summary>
    public static readonly StyledProperty<IBrush?> RingProperty =
        AvaloniaProperty.Register<LimitRuler, IBrush?>(nameof(Ring));

    static LimitRuler()
    {
        AffectsRender<LimitRuler>(FractionProperty, RingProperty);
        HeightProperty.OverrideDefaultValue<LimitRuler>(16);
    }

    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    public IBrush? Ring { get => GetValue(RingProperty); set => SetValue(RingProperty, value); }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= Marca || h <= 0)
            return;
        context.DrawRectangle(Gradiente, null, new RoundedRect(new Rect(0, (h - Faixa) / 2, w, Faixa), Faixa / 2));
        var f = double.IsFinite(Fraction) ? Math.Clamp(Fraction, 0, 1) : 0;
        var x = Math.Clamp(f * w - Marca / 2, 0, w - Marca);
        if (Ring is { } ring)
            context.DrawRectangle(ring, null, new RoundedRect(new Rect(x - 3, 0, Marca + 6, h), 3));
        context.DrawRectangle(Brushes.White, null, new RoundedRect(new Rect(x, 0, Marca, h), 2));
    }
}
