// Ideia adaptada de ResetExplode (MIT): ReportBuilder.cs (HTML de arquivo único, sem números de série).
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Reports;

/// <summary>Completo (o do botão RELATÓRIO) ou só de jogos (o da aba Jogos, para comparar).</summary>
public enum ReportKind { Completo, Jogos }

/// <summary>Tudo que entra no relatório. Vem do que o programa já salvou; nada é medido de novo.</summary>
/// <param name="GraphicsNotes">Configuração gráfica anotada por jogo (chave: nome do processo, sem .exe).</param>
/// <param name="Oc">Compatibilidade de overclock na BIOS (só no completo).</param>
/// <param name="OnlyExe">Relatório de um jogo só (nome do processo); null = todos.</param>
public sealed record ReportData(
    DateTimeOffset GeneratedAt, HardwareInventory? Inventory, IReadOnlyList<TestRecord> Tests,
    IReadOnlyList<GameSessionRecord> Sessions, IReadOnlyList<CaptureRecord> Captures, IReadOnlyList<BenchmarkResult>? Benchmarks = null,
    IReadOnlyDictionary<string, string>? GraphicsNotes = null, OcGuideResult? Oc = null,
    ReportKind Kind = ReportKind.Completo, string? OnlyExe = null, IReadOnlyDictionary<string, string>? GameNames = null,
    IReadOnlyDictionary<string, string>? AiNotes = null);

/// <summary>
/// Relatório em HTML de arquivo único (abre em qualquer navegador; sem internet usa as fontes do Windows), para
/// mandar depois da live. O visual fica no modelo <c>relatorio.html</c> (o "modelo E" escolhido pelo Lucas: abas,
/// placar, painel por jogo, tema claro e escuro); aqui só entram os dados, num objeto <c>DATA</c> em JSON.
/// Privacidade: só entram campos escolhidos um a um; números de série e IDs de dispositivo nunca entram.
/// </summary>
public static class ReportBuilder
{
    private const string Placeholder = "/*AFSBENCH_DADOS*/{}";
    // Fonte Onest embutida no HTML (@font-face com data:), para o relatório ficar igual ao app mesmo sem internet.
    private const string FontPlaceholder = "/*AFSBENCH_FONTE*/";
    private static readonly Lazy<string> FontFace = new(() =>
    {
        using var stream = typeof(ReportBuilder).Assembly.GetManifestResourceStream("AfsBench.Core.Reports.Onest-Variable.ttf")
            ?? throw new InvalidOperationException("Fonte do relatório não encontrada no programa.");
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return "@font-face{font-family:Onest;font-style:normal;font-weight:100 900;font-display:swap;src:url(data:font/ttf;base64,"
            + Convert.ToBase64String(ms.ToArray()) + ") format(\"truetype\")}";
    });
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly Lazy<string> Template = new(() => LoadTemplate("relatorio.html"));
    // Relatório de jogos: página própria, direta, em tabelas (para comparar configurações e PCs).
    private static readonly Lazy<string> GamesTemplate = new(() => LoadTemplate("relatorio-jogos.html"));

    /// <summary>
    /// Salva em Documentos\AfsBench\Relatórios\&lt;relatorio-dd-MM-aaaa-HHhmm&gt;\relatorio.html (uma pasta por relatório, para nada ficar solto)
    /// e devolve o caminho do arquivo.
    /// </summary>
    public static string Save(AppPaths paths, ReportData data)
    {
        var name = data.Kind == ReportKind.Jogos
            ? "relatorio-jogos" + (data.OnlyExe is { } exe ? "-" + SafeName(exe) : "")
            : "relatorio";
        var stamp = data.GeneratedAt.ToLocalTime().ToString("dd-MM-yyyy-HH'h'mm", System.Globalization.CultureInfo.InvariantCulture);
        var folder = Path.Combine(paths.ReportsDir, $"{name}-{stamp}");
        // Dois relatórios no mesmo minuto: o segundo ganha um número, sem apagar o primeiro.
        for (var n = 2; Directory.Exists(folder); n++)
            folder = Path.Combine(paths.ReportsDir, $"{name}-{stamp}-{n}");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, data.Kind == ReportKind.Jogos ? "relatorio-jogos.html" : "relatorio.html");
        // Grava à parte e troca o nome no fim: nunca sobra um relatório pela metade.
        File.WriteAllText(file + ".tmp", Html(data), new UTF8Encoding(false));
        File.Move(file + ".tmp", file, overwrite: true);
        return file;
    }

    // Vazio quando não se sabe (os modelos escondem), em vez de um "x" solto.
    private static string Resolution(GameInfo g) => g is { Width: { } w, Height: { } h } ? $"{w}x{h}" : "";

    public static string Html(ReportData d) =>
        (d.Kind == ReportKind.Jogos ? GamesTemplate : Template).Value
            .Replace(FontPlaceholder, FontFace.Value, StringComparison.Ordinal)
            .Replace(Placeholder, Json(d), StringComparison.Ordinal);

    /// <summary>
    /// O objeto DATA do modelo. O codificador padrão do System.Text.Json troca &lt;, &gt; e &amp; por < etc.:
    /// uma anotação com "&lt;/script&gt;" não fecha o script da página.
    /// </summary>
    public static string Json(ReportData d) => JsonSerializer.Serialize(Build(d), ReportJsonContext.Default.ReportJson);

    private static ReportJson Build(ReportData d)
    {
        var games = d.Kind == ReportKind.Jogos;
        bool Pick(GameInfo g) => d.OnlyExe is null || string.Equals(g.ExeName, d.OnlyExe, StringComparison.OrdinalIgnoreCase);
        var sessions = d.Sessions.Where(s => Pick(s.Game)).ToList();
        var captures = d.Captures.Where(c => Pick(c.Game)).ToList();
        var (gpuIdx, cpuIdx) = Indexes(d);
        // O nome mostrado é o mesmo do programa: o que o usuário escolheu, ou o título da janela sem as medições ao vivo ("857 fps", "1.2 ms/frame").
        // Dois programas com o mesmo título de janela (vários ports aparecem como "Americas") ganham o nome do executável, para não ficarem iguais.
        string Shown(GameInfo g) => GameNaming.Display(g.ExeName, g.Name, d.GameNames);
        var sharedNames = sessions.Select(s => s.Game).Concat(captures.Select(c => c.Game))
            .GroupBy(Shown, StringComparer.OrdinalIgnoreCase)
            .Where(grp => grp.Select(g => g.ExeName.ToLowerInvariant()).Distinct().Count() > 1)
            .Select(grp => grp.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string Name(GameInfo g) => Shown(g) is var n && sharedNames.Contains(n) ? $"{n} ({g.ExeName})" : n;
        string? Note(GameInfo g) => d.GraphicsNotes is { } n && n.TryGetValue(g.ExeName, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;
        double? Expected(GameInfo g) => (FpsEstimator.Find(Name(g)) ?? FpsEstimator.Find(g.Name)) is { } cat
            ? Math.Round(FpsEstimator.Estimate(cat, gpuIdx.Value, cpuIdx.Value, FpsCalibration.ResolutionKey(g.Width ?? 1920), "Alto", "Desligado").Avg)
            : null;
        var (ratio, balanceText) = FpsEstimator.Balance(gpuIdx.Value, cpuIdx.Value);
        return new(
        Date(d.GeneratedAt),
        games ? "jogos" : "completo",
        d.OnlyExe is null ? null : sessions.Select(s => Name(s.Game)).Concat(captures.Select(c => Name(c.Game))).FirstOrDefault() ?? d.OnlyExe,
        Pc(d.Inventory),
        new BalanceJson(balanceText, Math.Round(FpsEstimator.BalancePosition(ratio), 3), Math.Round(ratio, 2), gpuIdx.Source, cpuIdx.Source),
        games || d.Oc is null ? null : new OcJson(d.Oc.Summary, d.Oc.Chipset,
            [.. d.Oc.Checks.Select(c => new OcItemJson(c.What, c.Support.ToString(), c.Why))]),
        games ? [] : [.. d.Tests.OrderByDescending(t => t.StartedAt).Select(t => new TestJson(
            t.Profile, t.Outcome, t.Reason, Date(t.StartedAt), Math.Round((t.EndedAt - t.StartedAt).TotalMinutes, 1),
            t.CpuLimitC, t.GpuLimitC, MetricMax(t, Metric.CpuTemp), MetricMax(t, Metric.GpuTemp),
            t.CpuErrors + t.MemoryErrors + t.HardwareErrors, t.FpsAverage))],
        [.. sessions.OrderByDescending(s => s.StartedAt).Select(s => new SessionJson(
            Name(s.Game), s.Game.ExeName, Date(s.StartedAt), Math.Round(s.Fps.Measured.TotalMinutes, 1),
            Resolution(s.Game), s.Game.RefreshHz,
            R(s.Fps.Min), R(s.Fps.Average), R(s.Fps.Max), R(s.Fps.OnePercentLow), R(s.Fps.PointOnePercentLow), s.Bottlenecks,
            s.Fps.Excluded is not null, s.Fps.Excluded is { } ex ? Math.Round(ex.TotalMinutes, 1) : null,
            Note(s.Game), Expected(s.Game), FpsCalibration.LooksCapped(s.Fps)))],
        [.. captures.OrderByDescending(c => c.StartedAt).Select(c => new CaptureJson(
            Name(c.Game), c.Note, Date(c.StartedAt), Math.Round((c.EndedAt - c.StartedAt).TotalSeconds),
            R(c.Fps.Min), R(c.Fps.Average), R(c.Fps.Max), R(c.Fps.OnePercentLow), R(c.Fps.PointOnePercentLow), c.Fps.Excluded is not null,
            Resolution(c.Game)))],
        games ? [] : Benchmarks(d.Benchmarks ?? []),
        d.AiNotes is { Count: > 0 } ? d.AiNotes.Where(kv => !string.IsNullOrWhiteSpace(kv.Value)).ToDictionary(kv => kv.Key, kv => kv.Value.Trim().Length > 3000 ? kv.Value.Trim()[..3000] : kv.Value.Trim()) : null);
    }

    /// <summary>Força da placa e do processador para o FPS esperado (tabela; senão os benchmarks do AfsBench; senão um palpite).</summary>
    private static (PartIndex Gpu, PartIndex Cpu) Indexes(ReportData d)
    {
        double? Last(string id) => (d.Benchmarks ?? []).Where(b => b.TestId == id && b.Score is > 0).MaxBy(b => b.StartedAt)?.Score;
        return (FpsEstimator.GpuIndex(d.Inventory?.Gpus.FirstOrDefault()?.Name, Last(BenchmarkCatalog.GpuScene.Id)),
                FpsEstimator.CpuIndex(d.Inventory?.Cpus.FirstOrDefault()?.Name, Last(BenchmarkCatalog.CpuGame.Id)));
    }

    private static string SafeName(string s)
    {
        var t = new string(s.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray()).Trim('-');
        return t.Length == 0 ? "jogo" : t.Length > 40 ? t[..40] : t;
    }

    /// <summary>
    /// A última nota de cada teste em cada configuração (no disco, cada unidade e tamanho de arquivo aparece separado),
    /// com a comparação com a vez anterior.
    /// </summary>
    private static List<BenchJson> Benchmarks(IReadOnlyList<BenchmarkResult> all) =>
        [.. BenchmarkCatalog.All
            .SelectMany(def => all.Where(r => r.TestId == def.Id && r.Score is not null)
                .GroupBy(r => r.Config)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => (def, last: g.MaxBy(r => r.StartedAt)!, count: g.Count())))
            .Select(x =>
            {
                var c = BenchmarkComparison.Of(x.last, all);
                return new BenchJson(x.def.Name, x.last.Config, x.def.Unit, Math.Round(x.last.Score!.Value), Date(x.last.StartedAt),
                    x.last.Reliable, c?.Text, c?.Change.ToString(), x.last.Note, x.count);
            })];

    /// <summary>
    /// Peças sem número de série nem ID de dispositivo. O modelo espera pelo menos uma placa, um processador e um
    /// pente: sem inventário (análise ainda não feita), entra o aviso "não lido" no lugar do nome, nunca um valor inventado.
    /// </summary>
    private static PcJson Pc(HardwareInventory? inv)
    {
        const string NotRead = "não lido (abra a aba Hardware)";
        var cpus = inv?.Cpus.Select(c => new CpuJson(c.Name, c.Cores, c.Threads, c.MaxClockMhz)).ToList() ?? [];
        var gpus = inv?.Gpus.Select(g => new GpuJson(g.Name, g.VramBytes / 1073741824.0, g.DriverVersion)).ToList() ?? [];
        var ram = inv?.Memory.Select(m => new RamJson(m.Type, m.ConfiguredSpeedMts ?? m.SpeedMts, m.Manufacturer, m.PartNumber?.Trim(),
            m.CapacityBytes / 1073741824.0)).ToList() ?? [];
        return new PcJson(
            cpus.Count > 0 ? cpus : [new CpuJson("Processador " + NotRead, null, null, null)],
            gpus.Count > 0 ? gpus : [new GpuJson("Placa de vídeo " + NotRead, null, null)],
            Math.Round(inv?.Memory.Sum(m => m.CapacityBytes) / 1073741824.0 ?? 0, 1),
            ram.Count > 0 ? ram : [new RamJson(null, null, null, null, null)],
            new BoardJson(inv?.Board.Manufacturer, inv?.Board.Model, inv?.Board.BiosVersion),
            inv?.Disks.Select(k => new DiskJson(k.Model, k.SizeBytes / 1e9, k.MediaType, k.LifePercent, k.TemperatureC)).ToList() ?? [],
            inv?.Monitors.Select(m => new MonitorJson(m.Manufacturer, m.Model, m.Width, m.Height, m.CurrentRefreshHz, m.MaxRefreshHz)).ToList() ?? [],
            inv is null ? NotRead : $"{inv.Os.Name} build {inv.Os.Build}");
    }

    private static string LoadTemplate(string name)
    {
        using var stream = typeof(ReportBuilder).Assembly.GetManifestResourceStream("AfsBench.Core.Reports." + name)
            ?? throw new InvalidOperationException("Modelo do relatório não encontrado no programa.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static double? MetricMax(TestRecord t, Metric m) => t.Metrics.FirstOrDefault(x => x.Metric == m.ToString())?.Max;
    private static string Date(DateTimeOffset t) => t.ToLocalTime().ToString("dd/MM/yyyy HH:mm", PtBr);
    private static double R(double v) => double.IsFinite(v) ? Math.Round(v, MidpointRounding.AwayFromZero) : 0;
}

// Formato do objeto DATA do modelo (nomes iguais aos que o JavaScript da página lê).
#pragma warning disable IDE1006
internal sealed record ReportJson(string geradoEm, string modo, string? jogoUnico, PcJson pc, BalanceJson equilibrio, OcJson? overclock,
    IReadOnlyList<TestJson> testesDeEstresse,
    IReadOnlyList<SessionJson> partidas, IReadOnlyList<CaptureJson> gravacoes, IReadOnlyList<BenchJson> benchmarks,
    IReadOnlyDictionary<string, string>? analisesIa = null);
internal sealed record BenchJson(string teste, string config, string unidade, double nota, string inicio, bool confiavel,
    string? comparacao, string? mudanca, string? anotacao, int vezes);
internal sealed record PcJson(IReadOnlyList<CpuJson> cpu, IReadOnlyList<GpuJson> gpu, double ramGb, IReadOnlyList<RamJson> ram,
    BoardJson placaMae, IReadOnlyList<DiskJson> discos, IReadOnlyList<MonitorJson> monitores, string windows);
internal sealed record CpuJson(string Name, int? Cores, int? Threads, int? MaxClockMhz);
internal sealed record GpuJson(string Name, double? VramGb, string? DriverVersion);
internal sealed record RamJson(string? Type, int? ConfiguredSpeedMts, string? Manufacturer, string? Part, double? Gb);
internal sealed record BoardJson(string? Manufacturer, string? Model, string? BiosVersion);
internal sealed record DiskJson(string Model, double Gb, string? MediaType, int? LifePercent, int? TemperatureC);
internal sealed record MonitorJson(string? Manufacturer, string? Model, int Width, int Height, int CurrentRefreshHz, int MaxRefreshHz);
internal sealed record TestJson(string teste, string resultado, string? motivo, string inicio, double minutos, double limiteCpuC,
    double limiteGpuC, double? cpuMaxC, double? gpuMaxC, long errosHardware, double? fpsMedioDoTesteGpu);
internal sealed record SessionJson(string jogo, string exe, string inicio, double minutosMedidos, string resolucao, int? hz,
    double fpsMin, double fpsMedio, double fpsMax, double low1, double low01, IReadOnlyList<string>? gargalo,
    bool filtrado, double? minutosForaDoJogo, string? configGrafica, double? esperado, bool travado);
internal sealed record CaptureJson(string jogo, string? anotacao, string inicio, double segundos,
    double fpsMin, double fpsMedio, double fpsMax, double low1, double low01, bool filtrado, string resolucao);
internal sealed record BalanceJson(string texto, double posicao, double razao, string fontePlaca, string fonteProcessador);
internal sealed record OcJson(string resumo, string? chipset, IReadOnlyList<OcItemJson> itens);
internal sealed record OcItemJson(string oque, string status, string porque);
#pragma warning restore IDE1006

[JsonSerializable(typeof(ReportJson))]
internal sealed partial class ReportJsonContext : JsonSerializerContext;
