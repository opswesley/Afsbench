using AfsBench.App.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Overlay.Styles;

/// <summary>Textos compostos dos oito modelos técnicos (ficha, painel, cartão, console, gráfico, boletim, linha do tempo e mesa).</summary>
internal static class TecBTextos
{
    public static bool Falta(string? s) => string.IsNullOrWhiteSpace(s) || s == "-";

    /// <summary>Junta só o que tem leitura; sem nada vira "-".</summary>
    public static string Junta(string sep, params string?[] partes)
    {
        var ok = partes.Where(p => !Falta(p)).ToArray();
        return ok.Length == 0 ? "-" : string.Join(sep, ok);
    }

    /// <summary>Mínimo, médio e máximo numa linha só ("96 · 138 · 171").</summary>
    public static string Mmm(OverlayViewModel vm, string sep = " · ") => Junta(sep, vm.Min, vm.Average, vm.Max);

    /// <summary>Temperatura e hotspot da placa com a unidade no fim ("74 · 86 °C").</summary>
    public static string TempHot(OverlayViewModel vm, string sep = " · ")
    {
        string t = Junta(sep, vm.GpuTemp, vm.GpuHotspot);
        return t == "-" ? t : t + " °C";
    }

    public static string TempUso(OverlayViewModel vm, string sep)
    {
        var partes = new[] { LoteBTextos.Com(vm.CpuTemp, " °C"), LoteBTextos.Com(vm.CpuLoad, " %") };
        return Junta(sep, partes);
    }

    public static string UsoConsumo(OverlayViewModel vm, string sep) =>
        Junta(sep, LoteBTextos.Com(vm.GpuLoad, " %"), LoteBTextos.Com(vm.GpuPower, " W"));

    public static string Vram(OverlayViewModel vm) => Falta(vm.Vram) ? "-" : vm.Vram + vm.VramUnit;

    /// <summary>RAM usada com a porcentagem ("18,4 GB · 58 %").</summary>
    public static string Ram(OverlayViewModel vm, string sep = " · ") =>
        Falta(vm.Ram) ? "-" : Junta(sep, vm.Ram + " GB", LoteBTextos.Com(vm.RamPercent, " %"));

    public static string Com(string? v, string suf) => LoteBTextos.Com(v, suf);

    /// <summary>"2560×1440" e "165 HZ" separados; vazios quando a resolução é desconhecida.</summary>
    public static (string Res, string Hz) ResHz(OverlayViewModel vm)
    {
        var (res, _, hz) = R2ATextos.Partes(vm.Resolution);
        return (res, hz);
    }

    /// <summary>Resolução, Hz e configuração gráfica numa linha (vazio sem nada).</summary>
    public static string Rodape(OverlayViewModel vm) => R2ATextos.Rodape(vm);

    public static bool TemConfig(OverlayViewModel vm) => !string.IsNullOrWhiteSpace(vm.GraphicsNote);
}

/// <summary>
/// Gráfico do tempo de quadro dos modelos técnicos: grade de 3 linhas, área suave e a linha feita de segmentos curtos
/// (sem geometria de caminho). Pede tamanho fixo (Width e Height) e nunca desenha com menos de 2 valores finitos.
/// </summary>
public sealed class TecBGrafico : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValoresProperty =
        AvaloniaProperty.Register<TecBGrafico, IReadOnlyList<double>?>(nameof(Valores));
    public static readonly StyledProperty<Color> CorProperty =
        AvaloniaProperty.Register<TecBGrafico, Color>(nameof(Cor), Color.Parse("#69DB7C"));

    private const int MaxPontos = 160;
    private static readonly IPen Grade = new ImmutablePen(new ImmutableSolidColorBrush(Colors.White, 0.10), 1);
    private static readonly IPen Apagado = new ImmutablePen(new ImmutableSolidColorBrush(Colors.White, 0.18), 2);

    static TecBGrafico() => AffectsRender<TecBGrafico>(ValoresProperty, CorProperty);

    public IReadOnlyList<double>? Valores { get => GetValue(ValoresProperty); set => SetValue(ValoresProperty, value); }
    public Color Cor { get => GetValue(CorProperty); set => SetValue(CorProperty, value); }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsFinite(availableSize.Width) ? availableSize.Width : 0, double.IsFinite(availableSize.Height) ? availableSize.Height : 0);

    /// <summary>Pontos no tamanho dado; escala do menor ao maior quadro (mínimo de 2 ms de altura). Vazio com menos de 2 valores.</summary>
    public static IReadOnlyList<Point> Pontos(IReadOnlyList<double>? valores, Size size)
    {
        if (valores is null || !double.IsFinite(size.Width) || !double.IsFinite(size.Height) || size.Width < 4 || size.Height < 4) return [];
        var todos = valores.Where(double.IsFinite).ToList();
        if (todos.Count < 2) return [];
        if (todos.Count > MaxPontos)
        {
            double passo = (double)todos.Count / MaxPontos;
            todos = Enumerable.Range(0, MaxPontos).Select(i => todos[(int)(i * passo)]).ToList();
        }
        double lo = todos.Min(), hi = todos.Max();
        double span = Math.Max(hi - lo, 2);
        double centro = (lo + hi) / 2;
        lo = centro - span / 2;
        const double margem = 4;
        double util = Math.Max(1, size.Height - 2 * margem);
        var pontos = new List<Point>(todos.Count);
        for (int i = 0; i < todos.Count; i++)
        {
            double y = margem + (1 - (todos[i] - lo) / span) * util;
            pontos.Add(new Point(i * size.Width / (todos.Count - 1), Math.Clamp(y, 0, size.Height)));
        }
        return pontos;
    }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (!double.IsFinite(w) || !double.IsFinite(h) || w < 4 || h < 4) return;
        for (int i = 1; i <= 3; i++)
        {
            double y = Math.Round(h * i / 4) + 0.5;
            ctx.DrawLine(Grade, new Point(0, y), new Point(w, y));
        }
        var pontos = Pontos(Valores, Bounds.Size);
        if (pontos.Count < 2)
        {
            ctx.DrawLine(Apagado, new Point(0, h / 2), new Point(w, h / 2));
            return;
        }
        var cor = Cor;
        var area = new ImmutableSolidColorBrush(cor, 0.22);
        var pena = new ImmutablePen(new ImmutableSolidColorBrush(cor), 1.8);
        double passoX = w / (pontos.Count - 1);
        for (int i = 0; i < pontos.Count; i++)
        {
            double x0 = Math.Max(0, pontos[i].X - passoX / 2), x1 = Math.Min(w, pontos[i].X + passoX / 2);
            if (x1 - x0 > 0 && h - pontos[i].Y > 0) ctx.DrawRectangle(area, null, new Rect(x0, pontos[i].Y, x1 - x0, h - pontos[i].Y));
        }
        for (int i = 1; i < pontos.Count; i++)
            ctx.DrawLine(pena, pontos[i - 1], pontos[i]);
    }
}
