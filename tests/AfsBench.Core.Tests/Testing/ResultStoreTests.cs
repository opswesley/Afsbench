using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using TestResult = AfsBench.Core.Testing.TestResult;

namespace AfsBench.Core.Tests.Testing;

public sealed class ResultStoreTests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-results", Guid.NewGuid().ToString("N")));
    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    private static TestResult Result()
    {
        var stats = new SessionStats();
        stats.Add(ThermalLimitsTests.Snap(ThermalLimitsTests.R("c", "CPU", SensorKind.Temperature, "CPU Package", 70)));
        stats.Add(ThermalLimitsTests.Snap(ThermalLimitsTests.R("c", "CPU", SensorKind.Temperature, "CPU Package", 80)));
        var start = new DateTimeOffset(2026, 11, 13, 10, 5, 0, TimeSpan.FromHours(-3));
        return new TestResult(TestProfiles.Get("rapido-cpu"), TestOutcome.Concluido, null, start, start.AddMinutes(6), stats, 0, 0, 102, new GuardLimits(87, 83));
    }

    [Fact]
    public void Save_WritesReadableJson_AndListsIt()
    {
        var store = new ResultStore(paths);
        var file = store.Save(Result());
        Assert.StartsWith(Path.Combine(paths.Root, "resultados"), file);
        var loaded = store.LoadAll();
        var r = Assert.Single(loaded);
        Assert.Equal("Rápido: CPU", r.Profile);
        Assert.Equal("Concluido", r.Outcome);
        var cpu = Assert.Single(r.Metrics, m => m.Metric == "CpuTemp");
        Assert.Equal((70.0, 75.0, 80.0), (cpu.Min, cpu.Average, cpu.Max));
    }

    [Fact]
    public void Summary_IsOneLine()
    {
        Assert.Equal("Rápido: CPU: Concluido em 06:00 | CPU máx. 80,0 °C (limite 87 °C) | erros: CPU 0, memória 0, hardware 0",
            ResultStore.Summary(Result()));
    }
}
