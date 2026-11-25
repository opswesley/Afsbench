using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Controls;

/// <summary>
/// Régua da temperatura até o limite (o .lim dos modelos): faixa de Low a High (verde, amarelo e vermelho, pelas chaves
/// Afs.Ok, Afs.Warn e Afs.Bad), de 30 °C até o limite em que o AfsBench para o teste, com um tracinho (Marker) no valor de
/// agora. Fraction vai de 0 (30 °C) a 1 (o limite).
/// </summary>
public class LimitRuler : Control
{
    private const double Faixa = 6;
    private const double Marca = 4;

    public static readonly StyledProperty<double> FractionProperty =
        AvaloniaProperty.Register<LimitRuler, double>(nameof(Fraction));
    public static readonly StyledProperty<IBrush?> LowProperty = AvaloniaProperty.Register<LimitRuler, IBrush?>(nameof(Low));
    public static readonly StyledProperty<IBrush?> MidProperty = AvaloniaProperty.Register<LimitRuler, IBrush?>(nameof(Mid));
    public static readonly StyledProperty<IBrush?> HighProperty = AvaloniaProperty.Register<LimitRuler, IBrush?>(nameof(High));
    public static readonly StyledProperty<IBrush?> MarkerProperty = AvaloniaProperty.Register<LimitRuler, IBrush?>(nameof(Marker));

    /// <summary>A borda em volta do tracinho (a cor do cartão), para ele se destacar da faixa.</summary>
    public static readonly StyledProperty<IBrush?> RingProperty =
        AvaloniaProperty.Register<LimitRuler, IBrush?>(nameof(Ring));

    private readonly CachedGradient gradiente = new(0.9, 0, 0.7, 1);

    static LimitRuler()
    {
        AffectsRender<LimitRuler>(FractionProperty, RingProperty, LowProperty, MidProperty, HighProperty, MarkerProperty);
        HeightProperty.OverrideDefaultValue<LimitRuler>(16);
    }

    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    public IBrush? Low { get => GetValue(LowProperty); set => SetValue(LowProperty, value); }
    public IBrush? Mid { get => GetValue(MidProperty); set => SetValue(MidProperty, value); }
    public IBrush? High { get => GetValue(HighProperty); set => SetValue(HighProperty, value); }
    public IBrush? Marker { get => GetValue(MarkerProperty); set => SetValue(MarkerProperty, value); }
    public IBrush? Ring { get => GetValue(RingProperty); set => SetValue(RingProperty, value); }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= Marca || h <= 0)
            return;
        var faixa = gradiente.Get(Low, Mid, High);
        context.DrawRectangle(faixa, null, new RoundedRect(new Rect(0, (h - Faixa) / 2, w, Faixa), Faixa / 2));
        var f = double.IsFinite(Fraction) ? Math.Clamp(Fraction, 0, 1) : 0;
        var x = Math.Clamp(f * w - Marca / 2, 0, w - Marca);
        if (Ring is { } ring)
            context.DrawRectangle(ring, null, new RoundedRect(new Rect(x - 3, 0, Marca + 6, h), 3));
        context.DrawRectangle(Marker ?? Brushes.White, null, new RoundedRect(new Rect(x, 0, Marca, h), 2));
    }
}

/// <summary>
/// Faixa de etapa da barra do topo (.stages): trilho (Track) e o preenchimento de From a To (Afs.AccentA ao Afs.Ok),
/// canto redondo. Value vai de 0 a 1.
/// </summary>
public class StageFill : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<StageFill, double>(nameof(Value));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<StageFill, IBrush?>(nameof(Track));
    public static readonly StyledProperty<IBrush?> FromProperty = AvaloniaProperty.Register<StageFill, IBrush?>(nameof(From));
    public static readonly StyledProperty<IBrush?> ToProperty = AvaloniaProperty.Register<StageFill, IBrush?>(nameof(To));

    private readonly CachedGradient gradiente = new(1, 0, 1);

    static StageFill()
    {
        AffectsRender<StageFill>(ValueProperty, TrackProperty, FromProperty, ToProperty);
        HeightProperty.OverrideDefaultValue<StageFill>(12);
    }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public IBrush? From { get => GetValue(FromProperty); set => SetValue(FromProperty, value); }
    public IBrush? To { get => GetValue(ToProperty); set => SetValue(ToProperty, value); }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 0 || h <= 0)
            return;
        var r = h / 2;
        if (Track is { } track)
            context.DrawRectangle(track, null, new RoundedRect(new Rect(0, 0, w, h), r));
        var v = double.IsFinite(Value) ? Math.Clamp(Value, 0, 1) : 0;
        if (v <= 0)
            return;
        // O gradiente cobre a largura toda da etapa; o preenchimento mostra só a parte já feita.
        using (context.PushClip(new RoundedRect(new Rect(0, 0, Math.Max(h, w * v), h), r)))
            context.DrawRectangle(gradiente.Get(From, To), null, new Rect(0, 0, w, h));
    }
}

/// <summary>
/// Gradiente horizontal feito das cores de pincéis do tema (2 ou 3 paradas, posições fixas). Só é refeito quando alguma
/// cor muda (a troca de ambiente muda a cor do mesmo pincel), para não criar um pincel novo a cada desenho.
/// </summary>
internal sealed class CachedGradient(double opacity, params double[] offsets)
{
    private readonly Color[] cores = new Color[offsets.Length];
    private IBrush? atual;

    public IBrush Get(IBrush? a, IBrush? b, IBrush? c = null)
    {
        var mudou = atual is null || Cor(a) != cores[0] || Cor(b) != cores[1] || (cores.Length > 2 && Cor(c) != cores[2]);
        if (!mudou)
            return atual!;
        cores[0] = Cor(a);
        cores[1] = Cor(b);
        if (cores.Length > 2)
            cores[2] = Cor(c);
        var paradas = new ImmutableGradientStop[cores.Length];
        for (var i = 0; i < cores.Length; i++)
            paradas[i] = new ImmutableGradientStop(offsets[i], cores[i]);
        atual = new ImmutableLinearGradientBrush(paradas, opacity, startPoint: new RelativePoint(0, 0, RelativeUnit.Relative),
            endPoint: new RelativePoint(1, 0, RelativeUnit.Relative));
        return atual;
    }

    private static Color Cor(IBrush? b) => b is ISolidColorBrush s ? s.Color : Colors.Transparent;
}
