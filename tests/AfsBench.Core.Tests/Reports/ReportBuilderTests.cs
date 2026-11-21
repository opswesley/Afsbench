using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Reports;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Reports;

public sealed class ReportBuilderTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 14, 21, 0, 0, TimeSpan.FromHours(-3));

    private static HardwareInventory Inventory() => new(T0,
        new OsInfo("Windows 11 Pro", "10.0", "26200", "x64"),
        new MotherboardInfo("HUANANZHI", "X99-H9S", "AMI", "5.11", null),
        [new CpuInfo("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "Intel", 8, 16, 3200, 3600, null, null, null, [])],
        [new MemoryModule("DIMM0", 16L << 30, "DDR4", 2400, 2133, "Samsung", "M393A2K40BB1 ", "SERIAL-RAM-123")],
        [new DiskInfo("Kingston NV2", "SERIAL-DISK-456", 1_000_000_000_000, "SSD", "NVMe", "OK", 40, 100, null) { LifePercent = 98 }],
        [new GpuInfo("NVIDIA GeForce RTX 5060", "PCI\\VEN_10DE&DEV_2D05&SUBSYS_SECRET", 8L << 30, "581.57", null)],
        [new MonitorInfo("AOC", "24G2", "SERIAL-MON-789", 1920, 1080, 75, 75, null)]);

    private static TestRecord Test(string outcome = "Concluido", int hwErrors = 0) => new("extremo-cpu", "Extremo: CPU", outcome, null,
        T0, T0.AddMinutes(10), 87, 83, 102, 0, 0, hwErrors,
        [new MetricRecord("CpuTemp", 60, 79.4, 81), new MetricRecord("GpuTemp", 40, 45, 52)], null, null, null, null, null);

    private static readonly GameInfo Fc = new("FC27", "EA SPORTS FC 27", 1920, 1080, 75);

    private static GameSessionRecord Session(double avg, double minutes, string? bottleneck = "Limitado pela GPU em 80% do tempo") =>
        new(Guid.NewGuid().ToString("N"), Fc, "RTX 5060", "XEON", T0, T0.AddMinutes(minutes),
            new FpsSummary(60, avg, 90, 55, 40, TimeSpan.FromMinutes(minutes)), [], bottleneck is null ? null : [bottleneck]);

    private static ReportData Data() => new(T0, Inventory(), [Test(), Test("Abortado", 2)],
        [Session(75, 30), Session(65, 10)],
        [new CaptureRecord("c1", Fc, "Ultra <script>", "RTX 5060", "XEON", T0, T0.AddSeconds(42), new FpsSummary(70, 76, 82, 66, 60, TimeSpan.FromSeconds(42)))]);

    [Fact]
    public void NeverIncludesSerialsOrDeviceIds()
    {
        var html = ReportBuilder.Html(Data());
        Assert.DoesNotContain("SERIAL", html);
        Assert.DoesNotContain("SUBSYS", html);
        Assert.DoesNotContain("VEN_10DE", html);
    }

    [Fact]
    public void FillsTheTemplateWithTheData()
    {
        var html = ReportBuilder.Html(Data());
        Assert.DoesNotContain("/*AFSBENCH_DADOS*/", html);
        Assert.Contains("\"Name\":\"NVIDIA GeForce RTX 5060\"", html);
        Assert.Contains("\"Part\":\"M393A2K40BB1\"", html);
        Assert.Contains("\"teste\":\"Extremo: CPU\"", html);
        Assert.Contains("\"cpuMaxC\":81", html);
        Assert.Contains("\"exe\":\"FC27\"", html);
        Assert.Contains("Limitado pela GPU em 80% do tempo", html);
        Assert.Contains("\"errosHardware\":2", html);
    }

    [Fact]
    public void MarksWhichSessionsLeftMenusAndLoadingOut()
    {
        var filtered = Session(60, 10) with { Fps = new FpsSummary(45, 60, 61, 44, 40, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(2)) };
        var json = ReportBuilder.Json(Data() with { Sessions = [filtered, Session(73, 30)] });
        Assert.Contains("\"filtrado\":true,\"minutosForaDoJogo\":2", json);
        Assert.Contains("\"filtrado\":false,\"minutosForaDoJogo\":null", json);
    }

    [Fact]
    public void Benchmarks_LastScoreOfEachTest_WithComparison()
    {
        AfsBench.Core.Benchmarks.BenchmarkResult B(int day, double? score, string? note = null) => new(
            $"b{day}", "cpu-render-multi-v1", "x", "y", T0.AddDays(day), T0.AddDays(day), score is null ? "Abortado" : "Concluido", null,
            [], score, 1, null, null, null, null, null, note);
        var json = ReportBuilder.Json(Data() with { Benchmarks = [B(0, 400), B(2, 432, "pasta nova"), B(3, null)] });
        Assert.Contains("\"nota\":432", json);
        Assert.Contains("\"mudanca\":\"Melhor\"", json);
        Assert.Contains("\"vezes\":2", json);
        Assert.DoesNotContain("\"nota\":400", json);
    }

    [Fact]
    public void TextTypedByTheUser_CannotCloseTheScript()
    {
        var html = ReportBuilder.Html(Data() with
        {
            Captures = [new CaptureRecord("c2", Fc, "</script><script>alert(1)</script>", null, null, T0, T0.AddSeconds(30),
                new FpsSummary(1, 2, 3, 1, 1, TimeSpan.FromSeconds(30)))],
        });
        Assert.DoesNotContain("</script><script>alert", html);
        Assert.Contains("\u003C/script\u003E", html);
    }

    [Fact]
    public void NoInventory_SaysNotRead_InsteadOfInventing()
    {
        var json = ReportBuilder.Json(new ReportData(T0, null, [], [], []));
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.StartsWith("Placa de vídeo não lido", doc.RootElement.GetProperty("pc").GetProperty("gpu")[0].GetProperty("Name").GetString());
        Assert.Contains("\"partidas\":[]", json);
    }

    [Fact]
    public void Save_WritesUnderRelatorios()
    {
        var root = Path.Combine(Path.GetTempPath(), "afsbench-report", Guid.NewGuid().ToString("N"));
        try
        {
            var file = ReportBuilder.Save(new AppPaths(root), Data());
            Assert.Equal(Path.Combine(root, "relatorios"), Path.GetDirectoryName(file));
            Assert.Contains("const DATA = {", File.ReadAllText(file));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
