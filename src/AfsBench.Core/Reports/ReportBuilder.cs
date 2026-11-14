// Ideia adaptada de ResetExplode (MIT): ReportBuilder.cs (HTML de arquivo único, sem números de série).
using System.Globalization;
using System.Text;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Reports;

/// <summary>Tudo que entra no relatório. Vem do que o programa já salvou; nada é medido de novo.</summary>
public sealed record ReportData(
    DateTimeOffset GeneratedAt, HardwareInventory? Inventory, IReadOnlyList<TestRecord> Tests,
    IReadOnlyList<GameSessionRecord> Sessions, IReadOnlyList<CaptureRecord> Captures);

/// <summary>
/// Relatório em HTML de arquivo único (abre em qualquer navegador, sem internet), para mandar depois da live.
/// Privacidade: só entram campos escolhidos um a um; números de série e IDs de dispositivo nunca entram.
/// </summary>
public static class ReportBuilder
{
    public const int MaxTests = 15;
    public const int MaxSessions = 20;
    public const int MaxCaptures = 20;
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Salva em %LocalAppData%\AfsBench\relatorios e devolve o caminho do arquivo.</summary>
    public static string Save(AppPaths paths, ReportData data)
    {
        var dir = Path.Combine(paths.Root, "relatorios");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"relatorio_{data.GeneratedAt.ToLocalTime():yyyy-MM-dd_HHmmss}.html");
        File.WriteAllText(file, Html(data), new UTF8Encoding(false));
        return file;
    }

    public static string Html(ReportData d)
    {
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\">")
          .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">")
          .Append("<title>Relatório AfsBench ").Append(E(Date(d.GeneratedAt))).Append("</title><style>").Append(Css).Append("</style></head><body><main>");

        var inv = d.Inventory;
        // Título curto: "RTX 5060 · XEON E5-2667 V4 · 24 GB de RAM" (os nomes completos ficam na tabela de peças).
        var gpu = inv?.Gpus.FirstOrDefault()?.Name is { } gn ? OverlayDataBuilder.ShortGpu(gn) : null;
        var cpu = inv?.Cpus.FirstOrDefault()?.Name is { } cn ? OverlayDataBuilder.ShortCpu(cn) : null;
        var ram = inv is { Memory.Count: > 0 } ? Units.FormatBytes(inv.Memory.Sum(m => m.CapacityBytes)) + " de RAM" : null;
        sb.Append("<header><div class=\"brand\">AFSBENCH · RELATÓRIO</div><h1>")
          .Append(E(string.Join(" · ", new[] { gpu, cpu, ram }.Where(s => s is not null)) is { Length: > 0 } title ? title : "Meu PC"))
          .Append("</h1><div class=\"muted\">Gerado em ").Append(E(Date(d.GeneratedAt))).Append("</div></header>");

        Tiles(sb, d);
        Parts(sb, inv);
        Tests(sb, d.Tests);
        Games(sb, d.Sessions);
        Captures(sb, d.Captures);

        sb.Append("<footer>Gerado pelo AfsBench. Temperaturas e FPS medidos neste PC; números de série ficam de fora.</footer>")
          .Append("</main></body></html>");
        return sb.ToString();
    }

    private static void Tiles(StringBuilder sb, ReportData d)
    {
        var errors = d.Tests.Sum(t => t.CpuErrors + t.MemoryErrors + t.HardwareErrors);
        var cpuMax = d.Tests.Select(t => MetricMax(t, Metric.CpuTemp)).Max();
        var gpuMax = d.Tests.Select(t => MetricMax(t, Metric.GpuTemp)).Max();
        sb.Append("<section class=\"tiles\">");
        Tile(sb, "TESTES DE ESTRESSE", d.Tests.Count.ToString(PtBr), errors == 0 ? "nenhum erro de hardware" : $"{errors} erro(s)", errors == 0 ? "ok" : "bad");
        Tile(sb, "CPU NO MÁXIMO", Temp(cpuMax), "maior temperatura nos testes", null);
        Tile(sb, "GPU NO MÁXIMO", Temp(gpuMax), "maior temperatura nos testes", null);
        Tile(sb, "PARTIDAS MEDIDAS", d.Sessions.Count.ToString(PtBr),
            $"{d.Sessions.Select(s => s.Game.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()} jogo(s)", null);
        sb.Append("</section>");
    }

    private static void Tile(StringBuilder sb, string label, string value, string sub, string? tone) =>
        sb.Append("<div class=\"tile\"><div class=\"label\">").Append(E(label)).Append("</div><div class=\"big\">").Append(E(value))
          .Append("</div><div class=\"sub ").Append(tone ?? "").Append("\">").Append(E(sub)).Append("</div></div>");

    private static void Parts(StringBuilder sb, HardwareInventory? inv)
    {
        if (inv is null)
            return;
        var rows = new List<(string, string)>();
        foreach (var c in inv.Cpus)
            rows.Add(("Processador", Join(c.Name, $"{c.Cores} núcleos / {c.Threads} threads",
                c.MaxClockMhz is { } mhz ? (mhz / 1000.0).ToString("0.0#", PtBr) + " GHz" : null)));
        foreach (var g in inv.Gpus)
            rows.Add(("Placa de vídeo", Join(g.Name, g.VramBytes is { } v ? Units.FormatBytes(v) : null,
                g.DriverVersion is { } dv ? "driver " + dv : null)));
        if (inv.Memory.Count > 0)
        {
            var m = inv.Memory[0];
            rows.Add(("Memória", Join(Units.FormatBytes(inv.Memory.Sum(x => x.CapacityBytes)),
                $"{inv.Memory.Count} pente(s) de {Units.FormatBytes(m.CapacityBytes)}", m.Type,
                (m.ConfiguredSpeedMts ?? m.SpeedMts) is { } mts ? $"{mts} MT/s" : null,
                Join(m.Manufacturer, m.PartNumber?.Trim()))));
        }
        if (Join(inv.Board.Manufacturer, inv.Board.Model) is { Length: > 0 } board)
            rows.Add(("Placa-mãe", Join(board, inv.Board.BiosVersion is { } b ? "BIOS " + b : null)));
        foreach (var k in inv.Disks)
            rows.Add(("Armazenamento", Join(k.Model, Units.FormatBytes(k.SizeBytes), k.MediaType,
                k.LifePercent is { } life ? $"vida {life}%" : null, k.TemperatureC is { } t ? $"{t} °C" : null)));
        foreach (var mon in inv.Monitors)
            rows.Add(("Monitor", Join(Join(mon.Manufacturer, mon.Model), $"{mon.Width}×{mon.Height}", $"{mon.CurrentRefreshHz} Hz")));
        rows.Add(("Windows", Join(inv.Os.Name, "build " + inv.Os.Build)));

        sb.Append("<section><h2>Peças</h2><table class=\"kv\">");
        foreach (var (k, v) in rows)
            sb.Append("<tr><th>").Append(E(k)).Append("</th><td>").Append(E(v)).Append("</td></tr>");
        sb.Append("</table></section>");
    }

    private static void Tests(StringBuilder sb, IReadOnlyList<TestRecord> tests)
    {
        if (tests.Count == 0)
            return;
        sb.Append("<section><h2>Testes de estresse</h2><table><thead><tr><th>Data</th><th>Teste</th><th>Resultado</th>")
          .Append("<th class=\"n\">Duração</th><th class=\"n\">CPU máx.</th><th class=\"n\">GPU máx.</th><th class=\"n\">FPS médio</th><th class=\"n\">Erros</th></tr></thead><tbody>");
        foreach (var t in tests.OrderByDescending(t => t.StartedAt).Take(MaxTests))
        {
            var (text, tone) = t.Outcome switch
            {
                nameof(TestOutcome.Concluido) => ("Concluído", "ok"),
                nameof(TestOutcome.Interrompido) => ("Interrompido", "warn"),
                nameof(TestOutcome.Abortado) => ("Abortado", "bad"),
                _ => ("Erro", "bad"),
            };
            var errors = t.CpuErrors + t.MemoryErrors + t.HardwareErrors;
            sb.Append("<tr><td>").Append(E(Date(t.StartedAt))).Append("</td><td>").Append(E(t.Profile))
              .Append("</td><td><span class=\"badge ").Append(tone).Append("\">").Append(text).Append("</span></td><td class=\"n\">")
              .Append(Duration(t.EndedAt - t.StartedAt)).Append("</td><td class=\"n\">").Append(Temp(MetricMax(t, Metric.CpuTemp)))
              .Append("</td><td class=\"n\">").Append(Temp(MetricMax(t, Metric.GpuTemp))).Append("</td><td class=\"n\">")
              .Append(Num(t.FpsAverage)).Append("</td><td class=\"n ").Append(errors == 0 ? "ok" : "bad").Append("\">")
              .Append(errors.ToString(PtBr)).Append("</td></tr>");
        }
        sb.Append("</tbody></table></section>");
    }

    private static void Games(StringBuilder sb, IReadOnlyList<GameSessionRecord> sessions)
    {
        if (sessions.Count == 0)
            return;
        sb.Append("<section><h2>Jogos</h2><table><thead><tr><th>Jogo</th><th class=\"n\">Partidas</th><th class=\"n\">Tempo medido</th>")
          .Append("<th class=\"n\">FPS médio</th><th class=\"n\">Pior 1% low</th></tr></thead><tbody>");
        // Agrupa pelo executável: o título da janela muda ("Minecraft 1.21" e "Minecraft 1.21 - Singleplayer").
        foreach (var g in sessions.GroupBy(s => s.Game.ExeName, StringComparer.OrdinalIgnoreCase)
                     .OrderByDescending(g => g.Sum(s => s.Fps.Measured.TotalSeconds)))
        {
            var secs = g.Sum(s => s.Fps.Measured.TotalSeconds);
            // Média pesada pelo tempo medido: uma partida de 2 h vale mais que uma de 2 min.
            var avg = secs > 0 ? g.Sum(s => s.Fps.Average * s.Fps.Measured.TotalSeconds) / secs : g.Average(s => s.Fps.Average);
            var name = g.MaxBy(s => s.StartedAt)!.Game.Name;
            sb.Append("<tr><td>").Append(E(name)).Append("</td><td class=\"n\">").Append(g.Count())
              .Append("</td><td class=\"n\">").Append(Duration(TimeSpan.FromSeconds(secs))).Append("</td><td class=\"n strong\">")
              .Append(Num(avg)).Append("</td><td class=\"n\">").Append(Num(g.Min(s => s.Fps.OnePercentLow))).Append("</td></tr>");
        }
        sb.Append("</tbody></table>");

        sb.Append("<h3>Últimas partidas</h3><table><thead><tr><th>Data</th><th>Jogo</th><th>Resolução</th><th class=\"n\">Duração</th>")
          .Append("<th class=\"n\">Mín</th><th class=\"n\">Méd</th><th class=\"n\">Máx</th><th class=\"n\">1% low</th><th>Gargalo</th></tr></thead><tbody>");
        foreach (var s in sessions.OrderByDescending(s => s.StartedAt).Take(MaxSessions))
        {
            sb.Append("<tr><td>").Append(E(Date(s.StartedAt))).Append("</td><td>").Append(E(s.Game.Name)).Append("</td><td>")
              .Append(E(Resolution(s.Game))).Append("</td><td class=\"n\">").Append(Duration(s.EndedAt - s.StartedAt));
            FpsCells(sb, s.Fps, pointOne: false);
            sb.Append("<td>").Append(E(s.Bottlenecks?.FirstOrDefault() ?? "-")).Append("</td></tr>");
        }
        sb.Append("</tbody></table></section>");
    }

    private static void Captures(StringBuilder sb, IReadOnlyList<CaptureRecord> captures)
    {
        if (captures.Count == 0)
            return;
        sb.Append("<section><h2>Gravações de benchmark</h2><table><thead><tr><th>Data</th><th>Jogo</th><th>Anotação</th><th class=\"n\">Duração</th>")
          .Append("<th class=\"n\">Mín</th><th class=\"n\">Méd</th><th class=\"n\">Máx</th><th class=\"n\">1% low</th><th class=\"n\">0,1% low</th></tr></thead><tbody>");
        foreach (var c in captures.OrderByDescending(c => c.StartedAt).Take(MaxCaptures))
        {
            sb.Append("<tr><td>").Append(E(Date(c.StartedAt))).Append("</td><td>").Append(E(c.Game.Name)).Append("</td><td>")
              .Append(E(c.Note ?? "-")).Append("</td><td class=\"n\">").Append(Duration(c.EndedAt - c.StartedAt));
            FpsCells(sb, c.Fps, pointOne: true);
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table></section>");
    }

    private static void FpsCells(StringBuilder sb, FpsSummary f, bool pointOne)
    {
        sb.Append("</td><td class=\"n\">").Append(Num(f.Min)).Append("</td><td class=\"n strong\">").Append(Num(f.Average))
          .Append("</td><td class=\"n\">").Append(Num(f.Max)).Append("</td><td class=\"n\">").Append(Num(f.OnePercentLow)).Append("</td>");
        if (pointOne)
            sb.Append("<td class=\"n\">").Append(Num(f.PointOnePercentLow)).Append("</td>");
    }

    private static double? MetricMax(TestRecord t, Metric m) => t.Metrics.FirstOrDefault(x => x.Metric == m.ToString())?.Max;
    // Só os caracteres que mudam o HTML; acentos ficam como estão (o arquivo é UTF-8).
    private static string E(string? s) => (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&#39;");
    private static string Date(DateTimeOffset t) => t.ToLocalTime().ToString("dd/MM/yyyy HH:mm", PtBr);
    private static string Num(double? v) => v is { } x && double.IsFinite(x) ? Math.Round(x, MidpointRounding.AwayFromZero).ToString("0", PtBr) : "-";
    private static string Temp(double? v) => v is { } x && double.IsFinite(x) ? Math.Round(x, MidpointRounding.AwayFromZero).ToString("0", PtBr) + " °C" : "-";

    private static string Duration(TimeSpan d) => d.TotalHours >= 1
        ? $"{(int)d.TotalHours}h{d.Minutes:00}"
        : $"{(int)d.TotalMinutes}:{d.Seconds:00}";

    private static string Resolution(GameInfo g) =>
        g is { Width: { } w, Height: { } h } ? $"{w}×{h}" + (g.RefreshHz is { } hz ? $" · {hz} Hz" : "") : "-";

    private static string Join(params string?[] parts) =>
        string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));

    private const string Css = """
        :root{--bg:#0d0b14;--panel:#16131f;--line:#2a2438;--text:#ece9f5;--muted:#9a93ad;--accent:#9b5cff;--ok:#2fd27a;--warn:#ffb020;--bad:#ff4f6a}
        *{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:15px/1.45 "Segoe UI",system-ui,sans-serif}
        main{max-width:1100px;margin:0 auto;padding:32px 16px 48px}
        header{border-bottom:1px solid var(--line);padding-bottom:20px;margin-bottom:24px}
        .brand{color:var(--accent);font-weight:700;letter-spacing:.2em;font-size:12px}
        h1{margin:6px 0 4px;font-size:28px;font-weight:600}h2{margin:32px 0 12px;font-size:20px}h3{margin:24px 0 10px;font-size:15px;color:var(--muted)}
        .muted{color:var(--muted)}
        .tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:12px}
        .tile{background:var(--panel);border:1px solid var(--line);border-radius:14px;padding:16px}
        .label{color:var(--muted);font-size:11px;font-weight:700;letter-spacing:.12em}.big{font-size:34px;font-weight:600;font-variant-numeric:tabular-nums}
        .sub{color:var(--muted);font-size:13px}.ok{color:var(--ok)}.warn{color:var(--warn)}.bad{color:var(--bad)}
        section{overflow-x:auto}table{width:100%;border-collapse:collapse;background:var(--panel);border:1px solid var(--line);border-radius:14px;overflow:hidden}
        th,td{padding:9px 12px;text-align:left;border-bottom:1px solid var(--line);white-space:nowrap}
        thead th{color:var(--muted);font-size:12px;font-weight:600}tr:last-child td,tr:last-child th{border-bottom:0}
        .kv th{color:var(--muted);font-weight:600;width:170px}.kv td{white-space:normal}
        .n{text-align:right;font-variant-numeric:tabular-nums}.strong{font-weight:700}
        .badge{display:inline-block;padding:2px 10px;border-radius:999px;font-size:12px;font-weight:700;background:#ffffff10}
        footer{margin-top:36px;color:var(--muted);font-size:12px;text-align:center}
        """;
}
