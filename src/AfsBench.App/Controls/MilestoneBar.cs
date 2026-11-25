using System.Globalization;
using AfsBench.Core.Benchmarks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace AfsBench.App.Controls;

/// <summary>
/// Barra dos marcos da Estabilidade (o "milestones" do modelo de Benchmarks): trilho, o tempo rodado pintado da cor da
/// peça até o verde, e os tracinhos de 10, 30 e 60 minutos com o rótulo embaixo. O tracinho fica verde quando o tempo
/// passou dele. A barra vai até 70 minutos.
/// </summary>
public class MilestoneBar : Control
{
    /// <summary>Onde a barra termina, em minutos (um pouco depois do último marco).</summary>
    public const double MaxMinutes = 70;

    private const double TrilhoY = 12, TrilhoAltura = 8, MarcaLargura = 4, MarcaAltura = 20, RotuloY = 28, Fonte = 11.5;

    public static readonly StyledProperty<double> MinutesProperty = AvaloniaProperty.Register<MilestoneBar, double>(nameof(Minutes));
    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<MilestoneBar, IBrush?>(nameof(Accent));
    public static readonly StyledProperty<IBrush?> DoneProperty = AvaloniaProperty.Register<MilestoneBar, IBrush?>(nameof(Done));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<MilestoneBar, IBrush?>(nameof(Track));
    public static readonly StyledProperty<IBrush?> IdleProperty = AvaloniaProperty.Register<MilestoneBar, IBrush?>(nameof(Idle));
    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        TextElement.FontFamilyProperty.AddOwner<MilestoneBar>();

    private readonly CachedGradient gradiente = new(1, 0, 1);

    // Rótulos prontos ("10 min"), refeitos só quando muda a cor ou a fonte (não a cada minuto).
    private readonly FormattedText?[] rotulos = new FormattedText?[StabilityMilestones.Marks.Count];
    private readonly IBrush?[] corDoRotulo = new IBrush?[StabilityMilestones.Marks.Count];
    private FontFamily? fonteDosRotulos;

    static MilestoneBar()
    {
        AffectsRender<MilestoneBar>(MinutesProperty, AccentProperty, DoneProperty, TrackProperty, IdleProperty, FontFamilyProperty);
        HeightProperty.OverrideDefaultValue<MilestoneBar>(46);
    }

    public double Minutes { get => GetValue(MinutesProperty); set => SetValue(MinutesProperty, value); }
    public IBrush? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public IBrush? Done { get => GetValue(DoneProperty); set => SetValue(DoneProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public IBrush? Idle { get => GetValue(IdleProperty); set => SetValue(IdleProperty, value); }
    public FontFamily FontFamily { get => GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

    /// <summary>Posição de um tempo na barra, de 0 a 1.</summary>
    public static double Fraction(double minutes) => double.IsFinite(minutes) ? Math.Clamp(minutes / MaxMinutes, 0, 1) : 0;

    /// <summary>Quantos marcos o tempo já passou (0 a 3). Existe para os testes.</summary>
    public static int Reached(double minutes) => StabilityMilestones.Marks.Count(m => minutes >= m);

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        if (w <= MarcaLargura * 2)
            return;
        // Os rótulos das pontas não podem sair da barra: o trilho fica com uma folga de cada lado.
        const double folga = 22;
        var x0 = folga;
        var largura = Math.Max(1, w - folga * 2);
        var trilho = new RoundedRect(new Rect(x0, TrilhoY, largura, TrilhoAltura), TrilhoAltura / 2);
        if (Track is { } track)
            context.DrawRectangle(track, null, trilho);
        var f = Fraction(Minutes);
        if (f > 0)
            using (context.PushClip(new RoundedRect(new Rect(x0, TrilhoY, Math.Max(TrilhoAltura, largura * f), TrilhoAltura), TrilhoAltura / 2)))
                context.DrawRectangle(gradiente.Get(Accent, Done), null, new Rect(x0, TrilhoY, largura, TrilhoAltura));

        for (var i = 0; i < StabilityMilestones.Marks.Count; i++)
        {
            var m = StabilityMilestones.Marks[i];
            var feito = Minutes >= m;
            var cor = feito ? Done : Idle;
            var x = x0 + largura * Fraction(m);
            if (cor is not null)
                context.DrawRectangle(cor, null, new RoundedRect(new Rect(x - MarcaLargura / 2, TrilhoY - 6, MarcaLargura, MarcaAltura), 2));
            if (Rotulo(i, cor) is { } texto)
                context.DrawText(texto, new Point(x - texto.Width / 2, RotuloY));
        }
    }

    private FormattedText? Rotulo(int i, IBrush? cor)
    {
        if (cor is null)
            return null;
        if (!ReferenceEquals(fonteDosRotulos, FontFamily))
        {
            fonteDosRotulos = FontFamily;
            Array.Clear(rotulos);
        }
        if (rotulos[i] is null || !ReferenceEquals(corDoRotulo[i], cor))
        {
            corDoRotulo[i] = cor;
            rotulos[i] = new FormattedText($"{StabilityMilestones.Marks[i]} min", CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight,
                new Typeface(FontFamily), Fonte, cor);
        }
        return rotulos[i];
    }
}

/// <summary>
/// Histórico em linha de um teste (o "spark" das linhas de Benchmarks): a nota de cada vez, da mais antiga à mais
/// nova, ligadas por uma linha com uma bolinha em cada vez (a última maior). A escala vai da menor à maior nota, mas
/// nunca fica menor que 5% da média (uma diferença pequena, dentro da variação normal, não vira uma queda forte). Com
/// <see cref="LowerIsBetter"/> (latência, carregamento) o eixo fica de ponta-cabeça: melhorar sempre sobe.
/// </summary>
public class HistorySpark : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty =
        AvaloniaProperty.Register<HistorySpark, IReadOnlyList<double>?>(nameof(Values));
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<HistorySpark, IBrush?>(nameof(Stroke));
    public static readonly StyledProperty<bool> LowerIsBetterProperty =
        AvaloniaProperty.Register<HistorySpark, bool>(nameof(LowerIsBetter));

    /// <summary>Faixa mínima da escala, em fração da média.</summary>
    public const double MinSpan = 0.05;

    private IPen? caneta;
    private IBrush? corDaCaneta;

    static HistorySpark()
    {
        AffectsRender<HistorySpark>(ValuesProperty, StrokeProperty, LowerIsBetterProperty);
    }

    public IReadOnlyList<double>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public bool LowerIsBetter { get => GetValue(LowerIsBetterProperty); set => SetValue(LowerIsBetterProperty, value); }

    /// <summary>Os pontos no tamanho dado (margem de 5 nas pontas e em cima e embaixo).</summary>
    public static IReadOnlyList<Point> Points(IReadOnlyList<double> values, Size size, bool lowerIsBetter = false)
    {
        if (values.Count < 2)
            return [];
        double lo = values.Min(), hi = values.Max();
        // Faixa no mínimo de 5% da média, em volta do meio das notas, mais 15% de folga em cima e embaixo.
        var span = Math.Max(hi - lo, Math.Max(Math.Abs(values.Average()) * MinSpan, 1e-9));
        var mid = (hi + lo) / 2;
        lo = mid - span * 0.65;
        hi = mid + span * 0.65;
        const double m = 5;
        var w = Math.Max(0, size.Width - 2 * m);
        var h = Math.Max(0, size.Height - 2 * m);
        var pts = new Point[values.Count];
        for (var i = 0; i < values.Count; i++)
        {
            var f = (values[i] - lo) / (hi - lo);
            if (lowerIsBetter)
                f = 1 - f;
            pts[i] = new Point(m + i * w / (values.Count - 1), m + (1 - f) * h);
        }
        return pts;
    }

    public override void Render(DrawingContext context)
    {
        if (Values is not { Count: >= 2 } valores || Stroke is not { } cor)
            return;
        if (caneta is null || !ReferenceEquals(corDaCaneta, cor))
        {
            corDaCaneta = cor;
            caneta = new Pen(cor, 2.4, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        }
        var pts = Points(valores, Bounds.Size, LowerIsBetter);
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(pts[0], false);
            for (var i = 1; i < pts.Count; i++)
                ctx.LineTo(pts[i]);
            ctx.EndFigure(false);
        }
        context.DrawGeometry(null, caneta, geo);
        for (var i = 0; i < pts.Count; i++)
        {
            var r = i == pts.Count - 1 ? 4 : 2.4;
            context.DrawEllipse(cor, null, pts[i], r, r);
        }
    }
}
