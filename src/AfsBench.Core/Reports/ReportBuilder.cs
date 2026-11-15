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

/// <summary>Tudo que entra no relatório. Vem do que o programa já salvou; nada é medido de novo.</summary>
public sealed record ReportData(
    DateTimeOffset GeneratedAt, HardwareInventory? Inventory, IReadOnlyList<TestRecord> Tests,
    IReadOnlyList<GameSessionRecord> Sessions, IReadOnlyList<CaptureRecord> Captures, IReadOnlyList<BenchmarkResult>? Benchmarks = null);

/// <summary>
/// Relatório em HTML de arquivo único (abre em qualquer navegador; sem internet usa as fontes do Windows), para
/// mandar depois da live. O visual fica no modelo <c>relatorio.html</c> (o "modelo E" escolhido pelo Lucas: abas,
/// placar, painel por jogo, tema claro e escuro); aqui só entram os dados, num objeto <c>DATA</c> em JSON.
/// Privacidade: só entram campos escolhidos um a um; números de série e IDs de dispositivo nunca entram.
/// </summary>
public static class ReportBuilder
{
    private const string Placeholder = "/*AFSBENCH_DADOS*/{}";
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly Lazy<string> Template = new(LoadTemplate);

    /// <summary>Salva em %LocalAppData%\AfsBench\relatorios e devolve o caminho do arquivo.</summary>
    public static string Save(AppPaths paths, ReportData data)
    {
        var dir = Path.Combine(paths.Root, "relatorios");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"relatorio_{data.GeneratedAt.ToLocalTime():yyyy-MM-dd_HHmmss}.html");
        File.WriteAllText(file, Html(data), new UTF8Encoding(false));
        return file;
    }

    public static string Html(ReportData d) => Template.Value.Replace(Placeholder, Json(d), StringComparison.Ordinal);

    /// <summary>
    /// O objeto DATA do modelo. O codificador padrão do System.Text.Json troca &lt;, &gt; e &amp; por < etc.:
    /// uma anotação com "&lt;/script&gt;" não fecha o script da página.
    /// </summary>
    public static string Json(ReportData d) => JsonSerializer.Serialize(Build(d), ReportJsonContext.Default.ReportJson);

    private static ReportJson Build(ReportData d) => new(
        Date(d.GeneratedAt),
        Pc(d.Inventory),
        [.. d.Tests.OrderByDescending(t => t.StartedAt).Select(t => new TestJson(
            t.Profile, t.Outcome, t.Reason, Date(t.StartedAt), Math.Round((t.EndedAt - t.StartedAt).TotalMinutes, 1),
            t.CpuLimitC, t.GpuLimitC, MetricMax(t, Metric.CpuTemp), MetricMax(t, Metric.GpuTemp),
            t.CpuErrors + t.MemoryErrors + t.HardwareErrors, t.FpsAverage))],
        [.. d.Sessions.OrderByDescending(s => s.StartedAt).Select(s => new SessionJson(
            s.Game.Name, s.Game.ExeName, Date(s.StartedAt), Math.Round(s.Fps.Measured.TotalMinutes, 1),
            $"{s.Game.Width}x{s.Game.Height}", s.Game.RefreshHz,
            R(s.Fps.Min), R(s.Fps.Average), R(s.Fps.Max), R(s.Fps.OnePercentLow), R(s.Fps.PointOnePercentLow), s.Bottlenecks,
            s.Fps.Excluded is not null, s.Fps.Excluded is { } ex ? Math.Round(ex.TotalMinutes, 1) : null))],
        [.. d.Captures.OrderByDescending(c => c.StartedAt).Select(c => new CaptureJson(
            c.Game.Name, c.Note, Date(c.StartedAt), Math.Round((c.EndedAt - c.StartedAt).TotalSeconds),
            R(c.Fps.Min), R(c.Fps.Average), R(c.Fps.Max), R(c.Fps.OnePercentLow), R(c.Fps.PointOnePercentLow), c.Fps.Excluded is not null))],
        Benchmarks(d.Benchmarks ?? []));

    /// <summary>A última nota de cada teste, com a comparação com a vez anterior (o que o relatório mostra).</summary>
    private static List<BenchJson> Benchmarks(IReadOnlyList<BenchmarkResult> all) =>
        [.. BenchmarkCatalog.All
            .Select(def => (def, last: all.Where(r => r.TestId == def.Id && r.Score is not null).MaxBy(r => r.StartedAt)))
            .Where(x => x.last is not null)
            .Select(x =>
            {
                var c = BenchmarkComparison.Of(x.last!, all);
                return new BenchJson(x.def.Name, x.def.Config, x.def.Unit, Math.Round(x.last!.Score!.Value), Date(x.last.StartedAt),
                    x.last.Reliable, c?.Text, c?.Change.ToString(), x.last.Note, all.Count(r => r.TestId == x.def.Id && r.Score is not null));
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

    private static string LoadTemplate()
    {
        using var stream = typeof(ReportBuilder).Assembly.GetManifestResourceStream("AfsBench.Core.Reports.relatorio.html")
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
internal sealed record ReportJson(string geradoEm, PcJson pc, IReadOnlyList<TestJson> testesDeEstresse,
    IReadOnlyList<SessionJson> partidas, IReadOnlyList<CaptureJson> gravacoes, IReadOnlyList<BenchJson> benchmarks);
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
    bool filtrado, double? minutosForaDoJogo);
internal sealed record CaptureJson(string jogo, string? anotacao, string inicio, double segundos,
    double fpsMin, double fpsMedio, double fpsMax, double low1, double low01, bool filtrado);
#pragma warning restore IDE1006

[JsonSerializable(typeof(ReportJson))]
internal sealed partial class ReportJsonContext : JsonSerializerContext;
