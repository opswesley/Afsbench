using System.Globalization;
using AfsBench.App.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Overlay.Styles;

/// <summary>Textos derivados dos oito modelos técnicos (tabela, analisador, placa, processador, sistema, tendências, colunas e faixa).</summary>
internal static class TecTextos
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Milissegundos de um fps já formatado ("88" vira "11,4"); "-" sem leitura.</summary>
    public static string Ms(string? fps) => LoteBTextos.MsDeFps(fps) is { } ms && double.IsFinite(ms) ? ms.ToString("0.0", PtBr) : "-";

    /// <summary>Tempo de quadro sem a unidade ("7,0 ms" vira "7,0").</summary>
    public static string MsSemUnidade(string? tempo)
    {
        if (string.IsNullOrWhiteSpace(tempo)) return "-";
        var t = tempo.Trim();
        return t.EndsWith(" ms", StringComparison.Ordinal) ? t[..^3] : t;
    }

    /// <summary>Unidade da VRAM sem total (" / 12 GB" vira "GB").</summary>
    public static string UnidadeVram(string? unidade)
    {
        var t = unidade?.Trim();
        if (string.IsNullOrEmpty(t)) return "GB";
        return t[(t.LastIndexOf(' ') + 1)..];
    }

    /// <summary>"7,2 / 12 GB" (ou "7,2 GB"); "-" sem leitura.</summary>
    public static string VramCompleta(OverlayViewModel vm) => LoteBTextos.Com(vm.Vram, vm.VramUnit);

    /// <summary>Fração de uso da VRAM a partir dos textos já formatados; 0 sem total.</summary>
    public static double VramFracao(OverlayViewModel vm) =>
        MesaNumeros.Total(vm.VramUnit) is { } total ? MesaNumeros.Fracao(vm.Vram, total) : 0;

    /// <summary>Teto do eixo do gráfico de quadros: múltiplo de 4 ms, entre 8 e 400.</summary>
    public static double TetoEixo(IReadOnlyList<double>? valores)
    {
        double max = 0;
        if (valores is not null)
            foreach (var v in valores)
                if (double.IsFinite(v) && v > max) max = v;
        return Math.Clamp(Math.Ceiling(max / 4) * 4, 8, 400);
    }
}

/// <summary>
/// Cabeçalho comum dos modelos técnicos: nome do jogo, marca e gravação numa linha, mais a configuração gráfica logo
/// abaixo. Cada pedaço some sozinho quando vazio e o cabeçalho inteiro some (com a margem) se nada estiver à mostra.
/// </summary>
public partial class TecCabecalho : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public TecCabecalho()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        GameName.IsVisible = LoteBTextos.TemNome(vm);
        Logo.IsVisible = vm.ShowLogo;
        Recording.Text = LoteBTextos.Rec(vm.RecordingText);
        Recording.IsVisible = Recording.Text is not null;
        bool linha = GameName.IsVisible || Logo.IsVisible || Recording.IsVisible;
        Linha.IsVisible = linha;
        GraphicsNote.IsVisible = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
        IsVisible = linha || GraphicsNote.IsVisible;
    }
}

/// <summary>
/// Gráfico de linha dos modelos técnicos: grade horizontal, área suave embaixo e a linha dos valores, do mais antigo
/// (esquerda) ao mais novo (direita). Com Maximo a escala vai de 0 a Maximo (eixo fixo); sem ele a escala segue os
/// valores, mas nunca mais estreita que MinSpan. A linha é feita de segmentos curtos (nada de geometria de traço).
/// </summary>
public sealed class TecGrafico : Control
{
    private const int MaxPontos = 240;
    private const double Margem = 3;

    public static readonly StyledProperty<IReadOnlyList<double>?> ValoresProperty = AvaloniaProperty.Register<TecGrafico, IReadOnlyList<double>?>(nameof(Valores));
    public static readonly StyledProperty<Color> CorProperty = AvaloniaProperty.Register<TecGrafico, Color>(nameof(Cor), Colors.White);
    public static readonly StyledProperty<double> MinSpanProperty = AvaloniaProperty.Register<TecGrafico, double>(nameof(MinSpan), 10);
    public static readonly StyledProperty<double> MaximoProperty = AvaloniaProperty.Register<TecGrafico, double>(nameof(Maximo), double.NaN);
    public static readonly StyledProperty<int> GradeProperty = AvaloniaProperty.Register<TecGrafico, int>(nameof(Grade), 0);

    private static readonly IPen PenaGrade = new ImmutablePen(new ImmutableSolidColorBrush(Colors.White, 0.10), 1);
    private static readonly IPen Apagado = new ImmutablePen(new ImmutableSolidColorBrush(Colors.White, 0.16), 2);

    static TecGrafico() => AffectsRender<TecGrafico>(ValoresProperty, CorProperty, MinSpanProperty, MaximoProperty, GradeProperty);

    public IReadOnlyList<double>? Valores { get => GetValue(ValoresProperty); set => SetValue(ValoresProperty, value); }
    public Color Cor { get => GetValue(CorProperty); set => SetValue(CorProperty, value); }
    public double MinSpan { get => GetValue(MinSpanProperty); set => SetValue(MinSpanProperty, value); }
    /// <summary>Teto fixo do eixo (NaN = escala automática pelos valores).</summary>
    public double Maximo { get => GetValue(MaximoProperty); set => SetValue(MaximoProperty, value); }
    /// <summary>Quantas linhas de grade horizontais entre o topo e a base (0 = nenhuma).</summary>
    public int Grade { get => GetValue(GradeProperty); set => SetValue(GradeProperty, value); }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsFinite(Width) ? Width : 200, double.IsFinite(Height) ? Height : 60);

    /// <summary>Pontos da linha no tamanho dado; valores fora do normal são ignorados e a lista é limitada.</summary>
    public static IReadOnlyList<Point> Pontos(IReadOnlyList<double>? valores, double minSpan, double maximo, Size size)
    {
        if (valores is null || !double.IsFinite(size.Width) || !double.IsFinite(size.Height) || size.Width < 4 || size.Height < 4) return [];
        var v = new List<double>(Math.Min(valores.Count, MaxPontos));
        // Muitos valores: pega só os mais novos, para a linha continuar barata.
        int ini = Math.Max(0, valores.Count - MaxPontos);
        for (int i = ini; i < valores.Count; i++)
            if (double.IsFinite(valores[i])) v.Add(valores[i]);
        if (v.Count == 0) return [];

        double baixo, alto;
        if (double.IsFinite(maximo) && maximo > 0) { baixo = 0; alto = maximo; }
        else
        {
            double lo = v.Min(), hi = v.Max();
            double span = Math.Max(hi - lo, Math.Max(double.IsFinite(minSpan) ? minSpan : 1, 1e-6));
            double centro = (lo + hi) / 2;
            baixo = centro - span / 2;
            alto = centro + span / 2;
        }
        double faixa = Math.Max(alto - baixo, 1e-9);
        double util = Math.Max(0, size.Height - 2 * Margem);
        var pontos = new List<Point>(v.Count);
        for (int i = 0; i < v.Count; i++)
        {
            double f = Math.Clamp((v[i] - baixo) / faixa, 0, 1);
            double x = v.Count > 1 ? i * size.Width / (v.Count - 1) : size.Width;
            pontos.Add(new Point(x, Margem + (1 - f) * util));
        }
        return pontos;
    }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (!double.IsFinite(w) || !double.IsFinite(h) || w < 4 || h < 4) return;
        for (int i = 1; i <= Grade && i < 12; i++)
        {
            double y = Math.Round(h * i / (Grade + 1)) + 0.5;
            context.DrawLine(PenaGrade, new Point(0, y), new Point(w, y));
        }
        var pontos = Pontos(Valores, MinSpan, Maximo, Bounds.Size);
        if (pontos.Count == 0)
        {
            context.DrawLine(Apagado, new Point(0, h / 2), new Point(w, h / 2));
            return;
        }
        var linha = new ImmutablePen(new ImmutableSolidColorBrush(Cor), 2.4);
        if (pontos.Count == 1)
        {
            context.DrawEllipse(linha.Brush, null, pontos[0], 3, 3);
            return;
        }
        // Área: colunas de 2 px até a linha (sem geometria), mais clara que a linha.
        var area = new ImmutableSolidColorBrush(Cor, 0.22);
        for (double x = 0; x < w; x += 2)
        {
            double xm = Math.Min(x + 1, w);
            int s = 1;
            while (s < pontos.Count - 1 && pontos[s].X < xm) s++;
            var a = pontos[s - 1];
            var b = pontos[s];
            double t = b.X > a.X ? Math.Clamp((xm - a.X) / (b.X - a.X), 0, 1) : 0;
            double y = a.Y + (b.Y - a.Y) * t;
            if (double.IsFinite(y) && h - y > 0) context.DrawRectangle(area, null, new Rect(x, y, Math.Min(2, w - x), h - y));
        }
        for (int i = 1; i < pontos.Count; i++)
            context.DrawLine(linha, pontos[i - 1], pontos[i]);
    }
}

/// <summary>Barrinha horizontal reta: trilho claro e preenchimento da cor escolhida. Só dois retângulos.</summary>
public sealed class TecBarra : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<TecBarra, double>(nameof(Value));
    public static readonly StyledProperty<Color> CorProperty = AvaloniaProperty.Register<TecBarra, Color>(nameof(Cor), Colors.White);

    private static readonly IBrush Trilho = new ImmutableSolidColorBrush(Colors.White, 0.16);

    static TecBarra() => AffectsRender<TecBarra>(ValueProperty, CorProperty);

    /// <summary>Fração de 0 a 1.</summary>
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Color Cor { get => GetValue(CorProperty); set => SetValue(CorProperty, value); }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsFinite(Width) ? Width : 100, double.IsFinite(Height) ? Height : 6);

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (!double.IsFinite(w) || !double.IsFinite(h) || w < 2 || h < 1) return;
        context.DrawRectangle(Trilho, null, new Rect(0, 0, w, h));
        double v = double.IsFinite(Value) ? Math.Clamp(Value, 0, 1) : 0;
        if (v * w >= 1) context.DrawRectangle(new ImmutableSolidColorBrush(Cor), null, new Rect(0, 0, v * w, h));
    }
}

/// <summary>
/// Barras verticais de uso por núcleo (0 a 100), com o número do núcleo embaixo. Mais de 16 núcleos são agrupados
/// em 16 barras pela média; sem leitura mostra 16 trilhos vazios.
/// </summary>
public sealed class TecNucleos : Control
{
    private const int Barras = 16;

    public static readonly StyledProperty<IReadOnlyList<double>?> ValoresProperty = AvaloniaProperty.Register<TecNucleos, IReadOnlyList<double>?>(nameof(Valores));
    public static readonly StyledProperty<Color> CorProperty = AvaloniaProperty.Register<TecNucleos, Color>(nameof(Cor), Colors.White);

    private static readonly IBrush Fundo = new ImmutableSolidColorBrush(Colors.White, 0.05);
    private static readonly IBrush Trilho = new ImmutableSolidColorBrush(Colors.White, 0.08);
    private static readonly IBrush Numero = new ImmutableSolidColorBrush(Color.Parse("#C9A27A"));
    private static readonly Typeface Fonte = new("Segoe UI Variable Display, Segoe UI", FontStyle.Normal, FontWeight.SemiBold);

    static TecNucleos() => AffectsRender<TecNucleos>(ValoresProperty, CorProperty);

    public IReadOnlyList<double>? Valores { get => GetValue(ValoresProperty); set => SetValue(ValoresProperty, value); }
    public Color Cor { get => GetValue(CorProperty); set => SetValue(CorProperty, value); }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsFinite(Width) ? Width : 300, double.IsFinite(Height) ? Height : 100);

    /// <summary>As barras (fração 0 a 1) a mostrar: no máximo 16, agrupando por média; vazio sem leitura.</summary>
    public static IReadOnlyList<double> Fracoes(IReadOnlyList<double>? valores)
    {
        if (valores is null || valores.Count == 0) return [];
        int n = Math.Min(valores.Count, 4096);
        int barras = Math.Min(n, Barras);
        var r = new double[barras];
        for (int b = 0; b < barras; b++)
        {
            int de = b * n / barras, ate = Math.Max(de + 1, (b + 1) * n / barras);
            double soma = 0;
            int c = 0;
            for (int i = de; i < ate && i < n; i++)
                if (double.IsFinite(valores[i])) { soma += valores[i]; c++; }
            r[b] = c > 0 ? Math.Clamp(soma / c / 100, 0, 1) : 0;
        }
        return r;
    }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (!double.IsFinite(w) || !double.IsFinite(h) || w < 32 || h < 30) return;
        const double rodape = 20;
        double alturaBarras = h - rodape;
        context.DrawRectangle(Fundo, null, new Rect(0, 0, w, alturaBarras));
        var f = Fracoes(Valores);
        double passo = w / Barras, gap = 3;
        var barra = new ImmutableSolidColorBrush(Cor);
        for (int i = 0; i < Barras; i++)
        {
            double x = i * passo + gap / 2;
            double bw = Math.Max(1, passo - gap);
            context.DrawRectangle(Trilho, null, new Rect(x, 0, bw, alturaBarras));
            if (i < f.Count && f[i] > 0)
            {
                double bh = Math.Max(2, f[i] * alturaBarras);
                context.DrawRectangle(barra, null, new Rect(x, alturaBarras - bh, bw, bh));
            }
            var txt = new FormattedText((i + 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, Fonte, 13, Numero);
            context.DrawText(txt, new Point(x + (bw - txt.Width) / 2, alturaBarras + 2));
        }
    }
}
