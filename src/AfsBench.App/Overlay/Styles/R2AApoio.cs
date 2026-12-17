using System.Globalization;
using AfsBench.App.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Overlay.Styles;

/// <summary>Textos derivados dos cinco modelos em lista (Relatório, Ficha, Linha do tempo, Boletim e Planilha).</summary>
internal static class R2ATextos
{
    /// <summary>"2560×1440 · 165 HZ" vira resolução "2560×1440", altura "1440p" e taxa "165 HZ"; o que falta vem vazio.</summary>
    public static (string Res, string Altura, string Hz) Partes(string? resolucao)
    {
        if (string.IsNullOrWhiteSpace(resolucao)) return ("", "", "");
        var pedacos = resolucao.Split(" · ", 2, StringSplitOptions.TrimEntries);
        string res = pedacos[0];
        string hz = pedacos.Length > 1 ? pedacos[1] : "";
        int x = res.IndexOf('×');
        string altura = x >= 0 && x < res.Length - 1 ? res[(x + 1)..] + "p" : "";
        return (res, altura, hz);
    }

    /// <summary>Rodapé "resolução · Hz · configuração gráfica" com só o que existe; vazio se não há nada.</summary>
    public static string Rodape(OverlayViewModel vm)
    {
        var partes = new List<string>(2);
        if (!string.IsNullOrWhiteSpace(vm.Resolution)) partes.Add(vm.Resolution.Trim());
        if (!string.IsNullOrWhiteSpace(vm.GraphicsNote)) partes.Add(vm.GraphicsNote.Trim());
        return string.Join(" · ", partes);
    }

    /// <summary>Número com o sufixo, ou "-" sozinho quando não há leitura (nada de "-°C").</summary>
    public static string Com(string? valor, string sufixo) => LoteBTextos.Com(valor, sufixo);

    /// <summary>Vazio vira "-".</summary>
    public static string OuTraco(string? s) => string.IsNullOrWhiteSpace(s) ? "-" : s;
}

/// <summary>Conversor das unidades pequenas ao lado de um número: some quando o número é "-" (nada de "-°C").</summary>
public sealed class R2AUnidade : IValueConverter
{
    public static readonly R2AUnidade Instancia = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && s.Length > 0 && s != "-" ? parameter as string ?? "" : "";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// Gráfico do tempo de quadro da Linha do tempo: grade fina de linhas e a linha verde dos últimos quadros. A escala
/// vai do menor ao maior quadro (com pelo menos 2 ms de altura, para uma linha quase reta não virar montanha).
/// Sem leitura, só um traço apagado no meio.
/// </summary>
public sealed class LinhaTempoGrafico : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValoresProperty =
        AvaloniaProperty.Register<LinhaTempoGrafico, IReadOnlyList<double>?>(nameof(Valores));

    private const double Margem = 5;
    private static readonly IPen Grade = new ImmutablePen(new ImmutableSolidColorBrush(Colors.White, 0.07), 1);
    private static readonly IPen Apagado = new ImmutablePen(new ImmutableSolidColorBrush(Colors.White, 0.16), 2);
    private static readonly IPen Linha = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#69DB7C")), 2.6, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

    static LinhaTempoGrafico() => AffectsRender<LinhaTempoGrafico>(ValoresProperty);

    public IReadOnlyList<double>? Valores { get => GetValue(ValoresProperty); set => SetValue(ValoresProperty, value); }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 300 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 80 : availableSize.Height);

    /// <summary>Pontos da linha no tamanho dado, do mais antigo (esquerda) ao mais novo (direita).</summary>
    public static IReadOnlyList<Point> Pontos(IReadOnlyList<double>? valores, Size size)
    {
        var v = valores?.Where(double.IsFinite).ToList() ?? [];
        if (v.Count == 0) return [];
        double lo = v.Min(), hi = v.Max();
        double span = Math.Max(hi - lo, 2);
        double centro = (lo + hi) / 2;
        lo = centro - span / 2;
        double util = Math.Max(0, size.Height - 2 * Margem);
        var pontos = new List<Point>(v.Count);
        for (int i = 0; i < v.Count; i++)
            pontos.Add(new Point(v.Count > 1 ? i * size.Width / (v.Count - 1) : size.Width, Margem + (1 - (v[i] - lo) / span) * util));
        return pontos;
    }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w < 4 || h < 4) return;
        for (double y = 0.5; y < h; y += 22)
            ctx.DrawLine(Grade, new Point(0, y), new Point(w, y));
        var pontos = Pontos(Valores, Bounds.Size);
        if (pontos.Count == 0)
        {
            ctx.DrawLine(Apagado, new Point(0, h / 2), new Point(w, h / 2));
            return;
        }
        if (pontos.Count == 1)
        {
            ctx.DrawEllipse(Linha.Brush, null, pontos[0], 3, 3);
            return;
        }
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(pontos[0], false);
            for (int i = 1; i < pontos.Count; i++) g.LineTo(pontos[i]);
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, Linha, geo);
    }
}
