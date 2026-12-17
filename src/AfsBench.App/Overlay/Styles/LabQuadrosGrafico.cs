using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay.Styles;

/// <summary>
/// Gráfico do tempo de quadro do "Laboratório de quadros": fundo suave, duas linhas de grade, a linha vermelha
/// tracejada do limite (0,1% low em ms) com o rótulo, a linha azul dos quadros e uma bolinha no quadro mais novo.
/// </summary>
public sealed class LabQuadrosGrafico : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValoresProperty =
        AvaloniaProperty.Register<LabQuadrosGrafico, IReadOnlyList<double>?>(nameof(Valores));
    public static readonly StyledProperty<double> LimiteProperty =
        AvaloniaProperty.Register<LabQuadrosGrafico, double>(nameof(Limite), double.NaN);

    private static readonly IBrush Fundo = new SolidColorBrush(Color.Parse("#0DFFFFFF"));
    private static readonly IPen Grade = new Pen(new SolidColorBrush(Color.Parse("#1FFFFFFF")), 1);
    private static readonly IPen Tracejado = new Pen(new SolidColorBrush(Color.Parse("#FF6B6B")), 1.4, new DashStyle([3, 3], 0));
    private static readonly IPen Linha = new Pen(new SolidColorBrush(Color.Parse("#74C0FC")), 2.4, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private static readonly IBrush Rotulo = new SolidColorBrush(Color.Parse("#FF8787"));
    private static readonly Typeface Fonte = new("Segoe UI Variable Display, Segoe UI", FontStyle.Normal, FontWeight.Bold);

    static LabQuadrosGrafico() => AffectsRender<LabQuadrosGrafico>(ValoresProperty, LimiteProperty);

    public IReadOnlyList<double>? Valores { get => GetValue(ValoresProperty); set => SetValue(ValoresProperty, value); }
    /// <summary>Limite em ms (NaN = sem limite, a linha vermelha some).</summary>
    public double Limite { get => GetValue(LimiteProperty); set => SetValue(LimiteProperty, value); }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 300 : availableSize.Width, Math.Min(double.IsInfinity(availableSize.Height) ? 112 : availableSize.Height, 112));

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w < 4 || h < 4) return;
        ctx.DrawRectangle(Fundo, null, new Rect(0, 0, w, h), 8, 8);
        ctx.DrawLine(Grade, new Point(0, h * 2 / 3), new Point(w, h * 2 / 3));
        ctx.DrawLine(Grade, new Point(0, h / 3), new Point(w, h / 3));

        var valores = Valores?.Where(double.IsFinite).ToList() ?? [];
        bool temLimite = double.IsFinite(Limite) && Limite > 0;
        // O limite fica a ~77% da altura (como no desenho); sem limite a escala segue o maior quadro.
        double topo = temLimite ? Limite * 1.3 : Math.Max(valores.Count > 0 ? valores.Max() * 1.15 : 1, 1);
        double Y(double ms) => h - Math.Clamp(ms / topo, 0, 1) * (h - 3) - 1.5;

        if (temLimite)
        {
            double y = Y(Limite);
            ctx.DrawLine(Tracejado, new Point(0, y), new Point(w, y));
            var txt = new FormattedText(Limite.ToString("0.0", CultureInfo.GetCultureInfo("pt-BR")) + " ms", CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, Fonte, 13, Rotulo);
            ctx.DrawText(txt, new Point(7, y > txt.Height + 4 ? y - txt.Height - 1 : y + 2));
        }

        if (valores.Count < 2) return;
        var geo = new StreamGeometry();
        Point ultimo = default;
        using (var g = geo.Open())
        {
            for (int i = 0; i < valores.Count; i++)
            {
                var p = new Point(i * w / (valores.Count - 1), Y(valores[i]));
                if (i == 0) g.BeginFigure(p, false); else g.LineTo(p);
                ultimo = p;
            }
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, Linha, geo);
        ctx.DrawEllipse(Brushes.White, null, new Point(Math.Min(ultimo.X, w - 4), ultimo.Y), 4, 4);
    }
}

/// <summary>
/// Régua do "Placar de FPS": faixa do mínimo ao máximo em degradê amarelo para verde, um traço branco na média
/// e um azul no FPS de agora. A régua começa um pouco abaixo do mínimo e sobra um pouco depois do máximo.
/// </summary>
public sealed class PlacarFpsRegua : Control
{
    public static readonly StyledProperty<double> MinimoProperty = AvaloniaProperty.Register<PlacarFpsRegua, double>(nameof(Minimo), double.NaN);
    public static readonly StyledProperty<double> MediaProperty = AvaloniaProperty.Register<PlacarFpsRegua, double>(nameof(Media), double.NaN);
    public static readonly StyledProperty<double> MaximoProperty = AvaloniaProperty.Register<PlacarFpsRegua, double>(nameof(Maximo), double.NaN);
    public static readonly StyledProperty<double> AgoraProperty = AvaloniaProperty.Register<PlacarFpsRegua, double>(nameof(Agora), double.NaN);

    private static readonly IBrush Trilho = new SolidColorBrush(Color.Parse("#1FFFFFFF"));
    private static readonly IBrush Faixa = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops = [new GradientStop(Color.Parse("#FFD43B"), 0), new GradientStop(Color.Parse("#69DB7C"), 1)],
    };
    private static readonly IBrush Azul = new SolidColorBrush(Color.Parse("#4DABF7"));

    static PlacarFpsRegua() => AffectsRender<PlacarFpsRegua>(MinimoProperty, MediaProperty, MaximoProperty, AgoraProperty);

    public double Minimo { get => GetValue(MinimoProperty); set => SetValue(MinimoProperty, value); }
    public double Media { get => GetValue(MediaProperty); set => SetValue(MediaProperty, value); }
    public double Maximo { get => GetValue(MaximoProperty); set => SetValue(MaximoProperty, value); }
    public double Agora { get => GetValue(AgoraProperty); set => SetValue(AgoraProperty, value); }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 200 : availableSize.Width, 26);

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height, trilhoH = 12, y0 = (h - trilhoH) / 2;
        ctx.DrawRectangle(Trilho, null, new Rect(0, y0, w, trilhoH), 6, 6);
        if (!double.IsFinite(Minimo) || !double.IsFinite(Maximo) || Maximo < Minimo) return;

        double lo = Minimo * 0.62, hi = Maximo + Math.Max(Maximo - Minimo, Maximo * 0.1) * 0.27;
        if (hi <= lo) hi = lo + 1;
        double X(double fps) => Math.Clamp((fps - lo) / (hi - lo), 0, 1) * w;
        double x0 = X(Minimo), x1 = Math.Max(X(Maximo), x0 + 6);
        ctx.DrawRectangle(Faixa, null, new Rect(x0, y0, x1 - x0, trilhoH), 6, 6);
        if (double.IsFinite(Media)) ctx.DrawRectangle(Brushes.White, null, new Rect(Math.Clamp(X(Media) - 2, 0, w - 4), 0, 4, h), 2, 2);
        if (double.IsFinite(Agora)) ctx.DrawRectangle(Azul, null, new Rect(Math.Clamp(X(Agora) - 3, 0, w - 6), 0, 6, h), 3, 3);
    }
}
