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
/// Relatório em HTML de arquivo único (abre em qualquer navegador; sem internet usa as fontes do Windows), para
/// mandar depois da live. Visual de ficha de telemetria: jogos em barras de FPS com a marca do 1% low, testes em
/// termômetros com a linha do limite, e um "?" em cada termo técnico.
/// Privacidade: só entram campos escolhidos um a um; números de série e IDs de dispositivo nunca entram.
/// </summary>
public static class ReportBuilder
{
    public const int MaxTests = 15;
    public const int MaxSessions = 20;
    public const int MaxCaptures = 20;
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Explicações do "?" (passar o mouse ou tocar), em linguagem simples.</summary>
    public static readonly IReadOnlyDictionary<string, string> Glossary = new Dictionary<string, string>
    {
        ["fps"] = Terms.Fps,
        ["low1"] = Terms.OnePercentLow,
        ["low01"] = Terms.PointOnePercentLow,
        ["minmax"] = Terms.MinMax,
        ["gargalo"] = Terms.Bottleneck,
        ["temp"] = "Maior temperatura durante o teste. A linha clara é o limite de segurança do AfsBench para a peça: " +
                   "passou dele, o teste para sozinho.",
        ["erros"] = "Erros que o próprio Windows registra quando CPU, memória ou placa de vídeo falham (WHEA e reinício do " +
                    "driver de vídeo). Zero é o esperado num PC estável.",
        ["resultado"] = "Concluído: rodou até o fim. Interrompido: alguém parou. Abortado: o AfsBench parou por segurança " +
                        "(temperatura alta, sensor sumiu ou erro de hardware).",
        ["gravacao"] = "Trecho gravado com a tecla de captura durante o jogo, para comparar configurações (ex.: Ultra x Médio).",
    };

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
          .Append("<title>Relatório AfsBench ").Append(E(Date(d.GeneratedAt))).Append("</title>")
          .Append("<link rel=\"preconnect\" href=\"https://fonts.googleapis.com\"><link rel=\"preconnect\" href=\"https://fonts.gstatic.com\" crossorigin>")
          .Append("<link href=\"https://fonts.googleapis.com/css2?family=Barlow+Condensed:wght@500;600;700;800&family=Barlow:wght@400;500;600&display=swap\" rel=\"stylesheet\">")
          .Append("<style>").Append(Css).Append("</style></head><body><main>");

        Hero(sb, d);
        Games(sb, d.Sessions);
        Tests(sb, d.Tests);
        Captures(sb, d.Captures);
        Parts(sb, d.Inventory);

        sb.Append("<footer><span class=\"mark\">AfsBench</span> Relatório gerado em ").Append(E(Date(d.GeneratedAt)))
          .Append(". Temperaturas e FPS medidos neste PC, sem estimativa. Números de série ficam de fora.</footer>")
          .Append("</main></body></html>");
        return sb.ToString();
    }

    // ---------- topo: as peças em destaque e uma frase de resumo ----------

    private static void Hero(StringBuilder sb, ReportData d)
    {
        var inv = d.Inventory;
        // Nomes curtos ("RTX 5060", "XEON E5-2667 V4"); os completos ficam na ficha de peças.
        var gpu = inv?.Gpus.FirstOrDefault()?.Name is { } gn ? OverlayDataBuilder.ShortGpu(gn) : null;
        var cpu = inv?.Cpus.FirstOrDefault()?.Name is { } cn ? OverlayDataBuilder.ShortCpu(cn) : null;
        var ram = inv is { Memory.Count: > 0 } ? Units.FormatBytes(inv.Memory.Sum(m => m.CapacityBytes)) : null;

        sb.Append("<header class=\"hero\"><p class=\"kicker\"><span class=\"mark\">AfsBench</span> Relatório do PC</p><h1>");
        if (gpu is null && cpu is null)
            sb.Append("Meu PC");
        else
        {
            if (gpu is not null)
                sb.Append("<span class=\"part\">").Append(E(gpu)).Append("</span>");
            if (gpu is not null && cpu is not null)
                sb.Append("<span class=\"plus\">+</span>");
            if (cpu is not null)
                sb.Append("<span class=\"part\">").Append(E(cpu)).Append("</span>");
        }
        sb.Append("</h1>");
        if (ram is not null)
            sb.Append("<p class=\"ram\">").Append(E(ram)).Append(" de RAM</p>");

        // Uma frase em vez de quadros de número: o que um amigo quer saber ao abrir.
        var parts = new List<string>();
        if (d.Tests.Count > 0)
        {
            var errors = d.Tests.Sum(t => t.CpuErrors + t.MemoryErrors + t.HardwareErrors);
            parts.Add($"{Plural(d.Tests.Count, "teste de estresse", "testes de estresse")} " +
                      (errors == 0 ? "sem nenhum erro de hardware" : $"com {Plural((int)errors, "erro", "erros")} de hardware"));
        }
        if (d.Sessions.Count > 0)
        {
            var games = d.Sessions.Select(s => s.Game.ExeName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var played = TimeSpan.FromSeconds(d.Sessions.Sum(s => s.Fps.Measured.TotalSeconds));
            parts.Add($"{Plural(d.Sessions.Count, "partida medida", "partidas medidas")} em {Plural(games, "jogo", "jogos")}, " +
                      $"{Duration(played)} de jogo");
        }
        if (parts.Count > 0)
            sb.Append("<p class=\"lede\">").Append(E(string.Join(". ", parts))).Append(".</p>");
        sb.Append("</header>");
    }

    // ---------- jogos: barra do FPS médio com a marca do 1% low ----------

    private static void Games(StringBuilder sb, IReadOnlyList<GameSessionRecord> sessions)
    {
        if (sessions.Count == 0)
            return;
        // Agrupa pelo executável: o título da janela muda ("Minecraft 1.21" e "Minecraft 1.21 - Singleplayer").
        var rows = sessions.GroupBy(s => s.Game.ExeName, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var secs = g.Sum(s => s.Fps.Measured.TotalSeconds);
                // Média pesada pelo tempo medido: uma partida de 2 h vale mais que uma de 2 min.
                var avg = secs > 0 ? g.Sum(s => s.Fps.Average * s.Fps.Measured.TotalSeconds) / secs : g.Average(s => s.Fps.Average);
                var low = secs > 0 ? g.Sum(s => s.Fps.OnePercentLow * s.Fps.Measured.TotalSeconds) / secs : g.Average(s => s.Fps.OnePercentLow);
                return (Name: g.MaxBy(s => s.StartedAt)!.Game.Name, Count: g.Count(), Secs: secs, Avg: avg, Low: low);
            })
            .OrderByDescending(r => r.Avg)
            .ToList();
        var scale = Math.Max(30, rows.Max(r => r.Avg) * 1.08);

        sb.Append("<section><h2>Jogos</h2><p class=\"note\">Barra: FPS médio").Append(Q("fps")).Append(". Traço: 1% low")
          .Append(Q("low1")).Append(". Quanto mais perto o traço estiver do fim da barra, mais liso o jogo.</p><ol class=\"bars\">");
        foreach (var r in rows)
        {
            sb.Append("<li><div class=\"game\"><span class=\"name\">").Append(E(r.Name)).Append("</span><span class=\"meta\">")
              .Append(E(Plural(r.Count, "partida", "partidas"))).Append(", ").Append(Duration(TimeSpan.FromSeconds(r.Secs)))
              .Append("</span></div><div class=\"track\"><div class=\"fill\" style=\"width:").Append(Pct(r.Avg, scale))
              .Append("%\"></div><div class=\"tick\" style=\"left:").Append(Pct(r.Low, scale)).Append("%\"></div></div>")
              .Append("<div class=\"nums\"><b>").Append(Num(r.Avg)).Append("</b><span>1% low ").Append(Num(r.Low)).Append("</span></div></li>");
        }
        sb.Append("</ol>");

        sb.Append("<h3>Últimas partidas</h3><div class=\"scroll\"><table><thead><tr><th>Data</th><th>Jogo</th><th>Resolução</th><th class=\"n\">Duração</th>")
          .Append("<th class=\"n\">Mín").Append(Q("minmax")).Append("</th><th class=\"n\">Méd</th><th class=\"n\">Máx</th><th class=\"n\">1% low").Append(Q("low1"))
          .Append("</th><th>Gargalo").Append(Q("gargalo")).Append("</th></tr></thead><tbody>");
        foreach (var s in sessions.OrderByDescending(s => s.StartedAt).Take(MaxSessions))
        {
            sb.Append("<tr><td class=\"d\">").Append(E(Date(s.StartedAt))).Append("</td><td>").Append(E(s.Game.Name)).Append("</td><td class=\"d\">")
              .Append(E(Resolution(s.Game))).Append("</td><td class=\"n\">").Append(Duration(s.EndedAt - s.StartedAt)).Append("</td>");
            FpsCells(sb, s.Fps, pointOne: false);
            sb.Append("<td>").Append(E(s.Bottlenecks?.FirstOrDefault() ?? "-")).Append("</td></tr>");
        }
        sb.Append("</tbody></table></div></section>");
    }

    // ---------- testes de estresse: termômetro com a linha do limite ----------

    private static void Tests(StringBuilder sb, IReadOnlyList<TestRecord> tests)
    {
        if (tests.Count == 0)
            return;
        sb.Append("<section><h2>Testes de estresse</h2><p class=\"note\">Maior temperatura de cada teste").Append(Q("temp"))
          .Append(". A linha clara é o limite de segurança.</p><ol class=\"tests\">");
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
            sb.Append("<li><div class=\"test\"><span class=\"name\">").Append(E(t.Profile)).Append("</span><span class=\"meta\">")
              .Append(E(Date(t.StartedAt))).Append(", ").Append(Duration(t.EndedAt - t.StartedAt)).Append("</span></div><div class=\"thermos\">");
            Thermo(sb, "CPU", MetricMax(t, Metric.CpuTemp), t.CpuLimitC);
            Thermo(sb, "GPU", MetricMax(t, Metric.GpuTemp), t.GpuLimitC);
            sb.Append("</div><div class=\"status\"><span class=\"chip ").Append(tone).Append("\">").Append(text).Append("</span>")
              .Append("<span class=\"errs ").Append(errors == 0 ? "ok" : "bad").Append("\">")
              .Append(E(errors == 0 ? "0 erros" : Plural((int)errors, "erro", "erros"))).Append("</span>");
            if (t.FpsAverage is { } fps)
                sb.Append("<span class=\"meta\">").Append(Num(fps)).Append(" FPS</span>");
            sb.Append("</div></li>");
        }
        sb.Append("</ol><p class=\"note small\">Resultado").Append(Q("resultado")).Append(" e erros de hardware").Append(Q("erros")).Append(".</p></section>");
    }

    private static void Thermo(StringBuilder sb, string label, double? max, double limit)
    {
        if (max is not { } m || !double.IsFinite(m))
            return;
        // Escala de 20 °C até 15 °C acima do limite: a linha do limite fica sempre no mesmo lugar visual.
        const double from = 20;
        var to = limit + 15;
        var hot = m >= limit - 5;
        sb.Append("<div class=\"thermo\"><span class=\"lbl\">").Append(label).Append("</span><div class=\"tube\"><div class=\"heat")
          .Append(hot ? " hot" : "").Append("\" style=\"width:").Append(Pct(m - from, to - from)).Append("%\"></div><div class=\"limit\" style=\"left:")
          .Append(Pct(limit - from, to - from)).Append("%\" title=\"Limite ").Append(Num(limit)).Append(" °C\"></div></div><b>")
          .Append(Temp(m)).Append("</b></div>");
    }

    // ---------- gravações ----------

    private static void Captures(StringBuilder sb, IReadOnlyList<CaptureRecord> captures)
    {
        if (captures.Count == 0)
            return;
        sb.Append("<section><h2>Gravações de benchmark").Append(Q("gravacao")).Append("</h2><div class=\"scroll\"><table><thead><tr><th>Data</th><th>Jogo</th><th>Anotação</th><th class=\"n\">Duração</th>")
          .Append("<th class=\"n\">Mín").Append(Q("minmax")).Append("</th><th class=\"n\">Méd</th><th class=\"n\">Máx</th><th class=\"n\">1% low").Append(Q("low1"))
          .Append("</th><th class=\"n\">0,1% low").Append(Q("low01")).Append("</th></tr></thead><tbody>");
        foreach (var c in captures.OrderByDescending(c => c.StartedAt).Take(MaxCaptures))
        {
            sb.Append("<tr><td class=\"d\">").Append(E(Date(c.StartedAt))).Append("</td><td>").Append(E(c.Game.Name)).Append("</td><td>")
              .Append(E(c.Note ?? "-")).Append("</td><td class=\"n\">").Append(Duration(c.EndedAt - c.StartedAt)).Append("</td>");
            FpsCells(sb, c.Fps, pointOne: true);
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table></div></section>");
    }

    private static void FpsCells(StringBuilder sb, FpsSummary f, bool pointOne)
    {
        sb.Append("<td class=\"n\">").Append(Num(f.Min)).Append("</td><td class=\"n strong\">").Append(Num(f.Average))
          .Append("</td><td class=\"n\">").Append(Num(f.Max)).Append("</td><td class=\"n\">").Append(Num(f.OnePercentLow)).Append("</td>");
        if (pointOne)
            sb.Append("<td class=\"n\">").Append(Num(f.PointOnePercentLow)).Append("</td>");
    }

    // ---------- ficha de peças ----------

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

        sb.Append("<section><h2>Ficha do PC</h2><dl class=\"spec\">");
        foreach (var (k, v) in rows)
            sb.Append("<div><dt>").Append(E(k)).Append("</dt><dd>").Append(E(v)).Append("</dd></div>");
        sb.Append("</dl></section>");
    }

    // ---------- ajudantes ----------

    /// <summary>O "?": abre a explicação ao passar o mouse, ou ao tocar no celular (foco).</summary>
    private static string Q(string key) =>
        $"<button type=\"button\" class=\"q\" aria-label=\"O que é isso?\">?<span class=\"tip\" role=\"tooltip\">{E(Glossary[key])}</span></button>";

    private static double? MetricMax(TestRecord t, Metric m) => t.Metrics.FirstOrDefault(x => x.Metric == m.ToString())?.Max;

    // Só os caracteres que mudam o HTML; acentos ficam como estão (o arquivo é UTF-8).
    private static string E(string? s) => (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&#39;");

    private static string Date(DateTimeOffset t) => t.ToLocalTime().ToString("dd/MM/yyyy HH:mm", PtBr);
    private static string Num(double? v) => v is { } x && double.IsFinite(x) ? Math.Round(x, MidpointRounding.AwayFromZero).ToString("0", PtBr) : "-";
    private static string Temp(double? v) => v is { } x && double.IsFinite(x) ? Math.Round(x, MidpointRounding.AwayFromZero).ToString("0", PtBr) + " °C" : "-";
    private static string Pct(double v, double of) => (of > 0 ? Math.Clamp(v / of * 100, 0, 100) : 0).ToString("0.#", CultureInfo.InvariantCulture);
    private static string Plural(int n, string one, string many) => $"{n.ToString(PtBr)} {(n == 1 ? one : many)}";

    private static string Duration(TimeSpan d) => d.TotalHours >= 1
        ? $"{(int)d.TotalHours}h{d.Minutes:00}"
        : $"{(int)d.TotalMinutes}:{d.Seconds:00}";

    private static string Resolution(GameInfo g) =>
        g is { Width: { } w, Height: { } h } ? $"{w}×{h}" + (g.RefreshHz is { } hz ? $", {hz} Hz" : "") : "-";

    private static string Join(params string?[] parts) =>
        string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));

    // Paleta: berinjela escura (não preto puro), roxo do AfsBench para FPS, magenta para o 1% low,
    // âmbar-vermelho para calor. Barlow Condensed nos números e títulos (cara de telemetria), Barlow no texto.
    private const string Css = """
        :root{--bg:#120d1c;--panel:#1b1428;--line:#2e2440;--text:#efeaf8;--muted:#a69cbc;--fps:#9b5cff;--low:#ff5fb4;
          --cool:#4fb6ff;--hot:#ff5a3c;--ok:#3ddc8a;--warn:#ffb21f;--bad:#ff4d5e}
        *{box-sizing:border-box}
        body{margin:0;background:var(--bg);color:var(--text);font:16px/1.5 Barlow,"Segoe UI",system-ui,sans-serif}
        main{max-width:1040px;margin:0 auto;padding:40px 16px 56px}
        h1,h2,h3,.nums b,.thermo b,.mark{font-family:"Barlow Condensed","Segoe UI",system-ui,sans-serif}
        .mark{color:var(--fps);font-weight:700;font-size:1.05em;margin-right:.35em}
        .hero{padding:8px 0 28px;border-bottom:2px solid var(--line)}
        .kicker{margin:0 0 6px;color:var(--muted);font-size:15px}
        h1{margin:0;font-weight:800;font-size:clamp(40px,8vw,84px);line-height:.95;letter-spacing:-.01em;display:flex;flex-wrap:wrap;gap:0 .3em;align-items:baseline}
        h1 .plus{color:var(--fps);font-weight:600}
        .ram{margin:10px 0 0;font:600 22px/1.2 "Barlow Condensed",system-ui,sans-serif;color:var(--muted)}
        .lede{margin:18px 0 0;max-width:62ch;font-size:19px}
        h2{font-size:32px;font-weight:700;margin:44px 0 6px;display:flex;align-items:center;gap:8px}
        h3{font-size:21px;font-weight:600;margin:32px 0 10px;color:var(--muted)}
        .note{margin:0 0 18px;color:var(--muted);max-width:70ch}.note.small{font-size:14px;margin-top:12px}
        ol{list-style:none;margin:0;padding:0}
        .bars li{display:grid;grid-template-columns:minmax(150px,240px) 1fr 108px;gap:16px;align-items:center;padding:10px 0;border-bottom:1px solid var(--line)}
        .name{display:block;font-weight:600}.meta{display:block;color:var(--muted);font-size:14px}
        .track{position:relative;height:18px;background:#ffffff0d;border-radius:3px}
        .fill{position:absolute;inset:0 auto 0 0;background:linear-gradient(90deg,#6b34d6,var(--fps));border-radius:3px}
        .tick{position:absolute;top:-5px;bottom:-5px;width:4px;margin-left:-2px;background:var(--low);border-radius:2px;box-shadow:0 0 0 2px var(--bg)}
        .nums{text-align:right;line-height:1.1}.nums b{display:block;font-size:30px;font-weight:700}.nums span{color:var(--low);font-size:14px;font-weight:600}
        .tests li{display:grid;grid-template-columns:minmax(150px,240px) 1fr auto;gap:16px;align-items:center;padding:12px 0;border-bottom:1px solid var(--line)}
        .thermos{display:grid;gap:8px}
        .thermo{display:grid;grid-template-columns:36px 1fr 64px;gap:10px;align-items:center}
        .lbl{color:var(--muted);font-size:13px;font-weight:600}
        .tube{position:relative;height:10px;background:#ffffff0d;border-radius:5px}
        .heat{position:absolute;inset:0 auto 0 0;border-radius:5px;background:linear-gradient(90deg,var(--cool),#ffb21f)}
        .heat.hot{background:linear-gradient(90deg,#ffb21f,var(--hot))}
        .limit{position:absolute;top:-4px;bottom:-4px;width:2px;background:#ffffffcc}
        .thermo b{font-size:22px;font-weight:600;text-align:right}
        .status{display:flex;flex-direction:column;align-items:flex-end;gap:4px;min-width:110px}
        .chip{font-size:13px;font-weight:600;padding:2px 10px;border-radius:999px;border:1px solid currentColor}
        .errs{font-size:14px}.ok{color:var(--ok)}.warn{color:var(--warn)}.bad{color:var(--bad)}
        .scroll{overflow-x:auto}
        table{width:100%;border-collapse:collapse;font-size:15px}
        th{color:var(--muted);font-weight:600;font-size:13px;text-align:left;padding:8px 10px;border-bottom:2px solid var(--line);white-space:nowrap}
        td{padding:9px 10px;border-bottom:1px solid var(--line);white-space:nowrap}
        td.d{color:var(--muted)}.n{text-align:right;font-variant-numeric:tabular-nums}.strong{font-weight:700}
        tbody tr:hover{background:#ffffff08}
        .spec{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:0 32px;margin:12px 0 0}
        .spec div{padding:10px 0;border-bottom:1px solid var(--line)}
        dt{color:var(--muted);font-size:13px;font-weight:600}dd{margin:2px 0 0}
        .q{position:relative;display:inline-grid;place-items:center;width:18px;height:18px;margin-left:5px;padding:0;border:1px solid var(--muted);
          border-radius:50%;background:transparent;color:var(--muted);font:700 11px/1 Barlow,system-ui,sans-serif;cursor:help;vertical-align:middle}
        .q:hover,.q:focus-visible{color:var(--text);border-color:var(--fps);outline:none}
        .q .tip{position:absolute;z-index:5;bottom:calc(100% + 10px);left:50%;transform:translateX(-50%);width:min(300px,80vw);
          padding:12px 14px;background:#2a1f3d;border:1px solid var(--fps);border-radius:8px;color:var(--text);
          font:400 14px/1.45 Barlow,system-ui,sans-serif;text-align:left;white-space:normal;letter-spacing:0;
          visibility:hidden;opacity:0;transition:opacity .12s;pointer-events:none;box-shadow:0 10px 30px #0008}
        .q:hover .tip,.q:focus .tip{visibility:visible;opacity:1}
        th .q .tip{bottom:auto;top:calc(100% + 10px)}
        footer{margin-top:48px;padding-top:18px;border-top:2px solid var(--line);color:var(--muted);font-size:14px}
        @media (max-width:640px){
          .bars li{grid-template-columns:1fr 84px}.bars .track{grid-column:1/-1;grid-row:2}
          .tests li{grid-template-columns:1fr}.status{flex-direction:row;align-items:center;justify-content:flex-start;gap:12px}
        }
        @media (prefers-reduced-motion:reduce){.q .tip{transition:none}}
        """;
}
