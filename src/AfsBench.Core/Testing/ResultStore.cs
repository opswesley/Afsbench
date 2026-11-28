using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AfsBench.Core.Formatting;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Testing;

public sealed record MetricRecord(string Metric, double? Min, double? Average, double? Max);

/// <summary>Resultado salvo em disco (um arquivo JSON por teste, em %LocalAppData%\AfsBench\resultados).</summary>
public sealed record TestRecord(
    string ProfileId, string Profile, string Outcome, string? Reason, DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    double CpuLimitC, double GpuLimitC, double? CpuTjMax, long CpuErrors, long MemoryErrors, int HardwareErrors,
    IReadOnlyList<MetricRecord> Metrics, double? FpsMin, double? FpsAverage, double? FpsMax, double? OnePercentLow, double? PointOnePercentLow,
    bool CpuPowerUnreliable = false);

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(TestRecord))]
internal sealed partial class ResultJsonContext : JsonSerializerContext;

public sealed class ResultStore(AppPaths paths)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public string Directory => Path.Combine(paths.Root, "resultados");

    public string Save(TestResult result)
    {
        var file = Path.Combine(Directory,
            $"{result.StartedAt.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture)}_{result.Profile.Id}.json");
        JsonFileStore.Save(file, ToRecord(result), ResultJsonContext.Default.TestRecord);
        return file;
    }

    public IReadOnlyList<TestRecord> LoadAll()
    {
        if (!System.IO.Directory.Exists(Directory))
            return [];
        return System.IO.Directory.GetFiles(Directory, "*.json")
            .Order()
            .Select(f => JsonFileStore.TryLoad(f, ResultJsonContext.Default.TestRecord))
            .OfType<TestRecord>()
            .ToList();
    }

    public static TestRecord ToRecord(TestResult r) => new(
        r.Profile.Id, r.Profile.Name, r.Outcome.ToString(), r.Reason, r.StartedAt, r.EndedAt,
        r.Limits.CpuC, r.Limits.GpuC, r.CpuTjMax, r.CpuErrors, r.MemoryErrors, r.HardwareErrors,
        Enum.GetValues<Metric>().Where(m => r.Stats[m].Count > 0)
            .Select(m => new MetricRecord(m.ToString(), r.Stats[m].Min, r.Stats[m].Average, r.Stats[m].Max)).ToList(),
        r.Stats.Fps.Min, r.Stats.Fps.Average, r.Stats.Fps.Max, r.Stats.OnePercentLowFps, r.Stats.PointOnePercentLowFps,
        r.CpuPowerUnreliable);

    /// <summary>Uma linha para o log.</summary>
    public static string Summary(TestResult r)
    {
        var d = r.EndedAt - r.StartedAt;
        var parts = new List<string> { $"{r.Profile.Name}: {r.Outcome} em {(int)d.TotalMinutes:00}:{d.Seconds:00}" };
        if (r.Reason is not null)
            parts.Add(r.Reason);
        if (r.Stats[Metric.CpuTemp].Max is { } c)
            parts.Add($"CPU máx. {Units.Format(c, "°C", 1)} (limite {r.Limits.CpuC.ToString("0", PtBr)} °C)");
        if (r.Stats[Metric.GpuTemp].Max is { } g)
            parts.Add($"GPU máx. {Units.Format(g, "°C", 1)} (limite {r.Limits.GpuC.ToString("0", PtBr)} °C)");
        if (r.Stats.Fps.Average is { } fps)
            parts.Add($"FPS médio {fps.ToString("0", PtBr)}");
        parts.Add($"erros: CPU {r.CpuErrors}, memória {r.MemoryErrors}, hardware {r.HardwareErrors}");
        return string.Join(" | ", parts);
    }
}
