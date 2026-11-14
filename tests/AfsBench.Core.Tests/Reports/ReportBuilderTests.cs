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
    public void HasThePartsTestsAndGames()
    {
        var html = ReportBuilder.Html(Data());
        Assert.Contains("NVIDIA GeForce RTX 5060", html);
        Assert.Contains("8 núcleos / 16 threads", html);
        Assert.Contains("M393A2K40BB1", html);
        Assert.Contains("Extremo: CPU", html);
        Assert.Contains("81 °C", html);
        Assert.Contains("Abortado", html);
        Assert.Contains("EA SPORTS FC 27", html);
        Assert.Contains("Limitado pela GPU em 80% do tempo", html);
    }

    [Fact]
    public void GameAverage_IsWeightedByMeasuredTime()
    {
        // 30 min a 75 e 10 min a 65: (75*30 + 65*10) / 40 = 72,5 -> 73 (não 70).
        var html = ReportBuilder.Html(Data());
        Assert.Contains("<b>73</b>", html);
    }

    [Fact]
    public void ShortTitle_AndGamesGroupedByExe()
    {
        var mc1 = Session(80, 10) with { Game = new GameInfo("javaw", "Minecraft 1.21.11", 1920, 1080, 60) };
        var mc2 = Session(90, 10) with { Game = new GameInfo("javaw", "Minecraft 1.21.11 - Singleplayer", 1920, 1080, 60), StartedAt = T0.AddDays(1) };
        var html = ReportBuilder.Html(Data() with { Sessions = [mc1, mc2] });
        Assert.Contains("<span class=\"part\">RTX 5060</span><span class=\"plus\">+</span><span class=\"part\">XEON E5-2667 V4</span>", html);
        Assert.Contains("<span class=\"name\">Minecraft 1.21.11 - Singleplayer</span><span class=\"meta\">2 partidas", html);
    }

    [Fact]
    public void EscapesTextTypedByTheUser()
    {
        var html = ReportBuilder.Html(Data());
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("Ultra &lt;script&gt;", html);
    }

    [Fact]
    public void Tiles_CountHardwareErrors()
    {
        var html = ReportBuilder.Html(Data());
        Assert.Contains("com 2 erros de hardware", html);
        Assert.Contains("nenhum erro de hardware", ReportBuilder.Html(Data() with { Tests = [Test()] }));
    }

    [Fact]
    public void EveryTermHasItsQuestionMark()
    {
        var html = ReportBuilder.Html(Data());
        Assert.Contains(ReportBuilder.Glossary["low1"], html);
        Assert.Contains(ReportBuilder.Glossary["low01"], html);
        Assert.Contains(ReportBuilder.Glossary["gargalo"], html);
        Assert.Contains(ReportBuilder.Glossary["temp"], html);
    }

    [Fact]
    public void EmptyData_StillMakesAPage()
    {
        var html = ReportBuilder.Html(new ReportData(T0, null, [], [], []));
        Assert.StartsWith("<!doctype html>", html);
        Assert.Contains("Meu PC", html);
        Assert.DoesNotContain("Testes de estresse</h2>", html);
    }

    [Fact]
    public void Save_WritesUnderRelatorios()
    {
        var root = Path.Combine(Path.GetTempPath(), "afsbench-report", Guid.NewGuid().ToString("N"));
        try
        {
            var file = ReportBuilder.Save(new AppPaths(root), Data());
            Assert.Equal(Path.Combine(root, "relatorios"), Path.GetDirectoryName(file));
            Assert.Contains("Relatório do PC", File.ReadAllText(file));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
