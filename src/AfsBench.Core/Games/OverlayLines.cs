// Lista de itens adaptada de ResetExplode (MIT): OverlayMetrics.cs (o que o overlay pode mostrar, e os padrões).
using System.Globalization;

namespace AfsBench.Core.Games;

/// <summary>Item que pode aparecer no overlay personalizado. Grupo = a linha onde ele entra.</summary>
public sealed record OverlayItem(string Key, string Group, string Label, bool Default);

/// <summary>Linha pronta do overlay personalizado (ex.: "GPU" · "98%  74 °C  2580 MHz").</summary>
public sealed record OverlayLine(string Label, string Value);

/// <summary>
/// Overlay personalizado (estilo RTSS/Afterburner): o usuário marca o que aparece e cada peça vira uma linha só com
/// os itens marcados. Só mostra o que existe: sem leitura, o item some da linha (em vez de "-").
/// </summary>
public static class OverlayLines
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static IReadOnlyList<OverlayItem> All { get; } =
    [
        new("fps", "FPS", "FPS agora", true),
        new("frametime", "FPS", "Tempo do quadro (ms)", true),
        new("low1", "FPS", "1% low (piores momentos)", true),
        new("minmax", "FPS", "Mínimo e máximo da partida", false),
        new("graph", "FPS", "Gráfico do tempo de quadro", true),
        new("gpu_load", "GPU", "Uso", true),
        new("gpu_temp", "GPU", "Temperatura", true),
        new("gpu_hotspot", "GPU", "Hotspot (ponto mais quente)", false),
        new("gpu_clock", "GPU", "Clock", true),
        new("gpu_power", "GPU", "Consumo", true),
        new("gpu_fan", "GPU", "Ventoinha", false),
        new("vram", "VRAM", "Memória da placa em uso", true),
        new("cpu_load", "CPU", "Uso total", true),
        new("cpu_core", "CPU", "Núcleo mais ocupado", false),
        new("cpu_temp", "CPU", "Temperatura", true),
        new("cpu_clock", "CPU", "Clock", false),
        new("ram", "RAM", "RAM em uso (GB)", true),
        new("ram_pct", "RAM", "RAM em uso (%)", false),
        new("warning", "Outros", "Aviso de gargalo", true),
        new("game", "Outros", "Nome do jogo", false),
        new("clock", "Outros", "Hora", false),
    ];

    public static IReadOnlyList<string> Defaults { get; } = [.. All.Where(i => i.Default).Select(i => i.Key)];

    public static IReadOnlyList<OverlayLine> Build(OverlayData d, IReadOnlyCollection<string> keys, DateTime now)
    {
        bool On(string key) => keys.Contains(key);
        var lines = new List<OverlayLine>();
        void Line(string label, params string?[] parts)
        {
            var text = string.Join("   ", parts.Where(p => p is not null));
            if (text.Length > 0)
                lines.Add(new OverlayLine(label, text));
        }

        Line("FPS",
            On("fps") ? Num(d.Fps) ?? "-" : null,
            On("frametime") && d.FrameTimeMs is { } ft ? ft.ToString("0.0", PtBr) + " ms" : null,
            On("low1") && d.Stats is { } s1 ? "1% " + Num(s1.OnePercentLow) : null,
            On("minmax") && d.Stats is { } s2 ? $"mín {Num(s2.Min)} · máx {Num(s2.Max)}" : null);
        Line("GPU",
            On("gpu_load") ? Unit(d.GpuLoad, "%") : null,
            On("gpu_temp") ? Unit(d.GpuTemp, " °C") : null,
            On("gpu_hotspot") && d.GpuHotspot is not null ? "hot " + Unit(d.GpuHotspot, " °C") : null,
            On("gpu_clock") ? Unit(d.GpuClock, " MHz") : null,
            On("gpu_power") ? Unit(d.GpuPower, " W") : null,
            On("gpu_fan") ? d.FanRpm is not null ? Unit(d.FanRpm, " RPM") : Unit(d.FanPercent, "% fan") : null);
        Line("VRAM",
            On("vram") && d.VramUsedGb is { } v ? v.ToString("0.0", PtBr) + (d.VramTotalGb is { } t ? $" / {t:0} GB" : " GB") : null);
        Line("CPU",
            On("cpu_load") ? Unit(d.CpuLoad, "%") : null,
            On("cpu_core") && d.CoreLoads is { Count: > 0 } c ? "núcleo " + Unit(c.Max(), "%") : null,
            On("cpu_temp") ? Unit(d.CpuTemp, " °C") : null,
            On("cpu_clock") && d.CpuClockGhz is { } g ? g.ToString("0.0", PtBr) + " GHz" : null);
        Line("RAM",
            On("ram") && d.RamUsedGb is { } r ? r.ToString("0.0", PtBr) + " GB" : null,
            On("ram_pct") ? Unit(d.RamLoad, "%") : null);
        if (On("warning") && d.Warning is { } w)
            lines.Add(new OverlayLine("!", $"{w.Title} · {w.Detail}"));
        if (On("game") && d.Game is { } game)
            lines.Add(new OverlayLine("JOGO", game.Name));
        if (On("clock"))
            lines.Add(new OverlayLine("HORA", now.ToString("HH:mm", PtBr)));
        return lines;
    }

    private static string? Num(double? v) => v is { } x && double.IsFinite(x) ? Math.Round(x).ToString("0", PtBr) : null;
    private static string? Unit(double? v, string unit) => Num(v) is { } n ? n + unit : null;
}
