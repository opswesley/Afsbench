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

    [Theory]
    [InlineData(ReportKind.Completo)]
    [InlineData(ReportKind.Jogos)]
    public void UsesOnestFontAndNoiteAzulColors(ReportKind kind)
    {
        var html = ReportBuilder.Html(Data() with { Kind = kind });
        Assert.Contains("@font-face{font-family:Onest", html);
        Assert.Contains("url(data:font/ttf;base64,AAEAAA", html);
        Assert.Contains("#0a1228", html);
        Assert.Contains("#3ed6ff", html);
        Assert.DoesNotContain("#2F5BEA", html);
        Assert.DoesNotContain("AFSBENCH_FONTE", html);
        Assert.DoesNotContain("fonts.googleapis.com", html);
        if (Environment.GetEnvironmentVariable("AFSBENCH_SAVEART") == "1")
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, $"amostra-{kind}.html"), html);
    }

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
    public void Benchmarks_EachDriveSeparately()
    {
        AfsBench.Core.Benchmarks.BenchmarkResult D(int day, string drive, double score) => new(
            $"d{day}", "disco-v1", "Disco", $"Arquivo de 1 GB · unidade {drive}", T0.AddDays(day), T0.AddDays(day), "Concluido", null,
            [], score, 1, null, null, null, null, null);
        var json = ReportBuilder.Json(Data() with { Benchmarks = [D(0, "C:", 3000), D(1, "Z:", 180), D(2, "C:", 3100)] });
        Assert.Contains("unidade C:", json);
        Assert.Contains("unidade Z:", json);
        Assert.Contains("\"nota\":3100", json);
        Assert.Contains("\"nota\":180", json);
        Assert.DoesNotContain("\"nota\":3000", json);
    }

    [Fact]
    public void NewData_GraphicsNote_Expected_Balance_AndOc()
    {
        var cs2 = new GameInfo("cs2", "Counter-Strike 2", 1920, 1080, 144);
        var s = new GameSessionRecord("s1", cs2, null, null, T0, T0.AddMinutes(20), new FpsSummary(90, 240, 400, 150, 100, TimeSpan.FromMinutes(20)), []);
        var oc = OcGuide.Build("Intel Xeon E5-2667 v4", "INTEL", "X99-H9S", "X99", false);
        var json = ReportBuilder.Json(Data() with
        {
            Sessions = [s],
            GraphicsNotes = new Dictionary<string, string> { ["cs2"] = "Baixo, 1080p, sem anti-aliasing" },
            Oc = oc,
        });
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var p = doc.RootElement.GetProperty("partidas")[0];
        Assert.Equal("Baixo, 1080p, sem anti-aliasing", p.GetProperty("configGrafica").GetString());
        Assert.True(p.GetProperty("esperado").GetDouble() > 0);
        Assert.False(p.GetProperty("travado").GetBoolean());
        Assert.Equal("completo", doc.RootElement.GetProperty("modo").GetString());
        Assert.False(string.IsNullOrEmpty(doc.RootElement.GetProperty("equilibrio").GetProperty("texto").GetString()));
        Assert.Equal("X99", doc.RootElement.GetProperty("overclock").GetProperty("chipset").GetString());
    }

    [Fact]
    public void GamesReport_OnlyGames_AndCanBeOneGame()
    {
        var other = new GameInfo("League of Legends", "League of Legends", 1920, 1080, 75);
        var lol = new GameSessionRecord("l1", other, null, null, T0, T0.AddMinutes(30), new FpsSummary(90, 117, 121, 100, 80, TimeSpan.FromMinutes(30)), []);
        var d = Data() with { Sessions = [Session(75, 30), lol], Kind = ReportKind.Jogos, OnlyExe = "fc27", Oc = OcGuide.Build("x", null, null, null, false) };
        using var doc = System.Text.Json.JsonDocument.Parse(ReportBuilder.Json(d));
        var root = doc.RootElement;
        Assert.Equal("jogos", root.GetProperty("modo").GetString());
        Assert.Equal("EA SPORTS FC 27", root.GetProperty("jogoUnico").GetString());
        Assert.Equal(1, root.GetProperty("partidas").GetArrayLength());
        Assert.Equal(1, root.GetProperty("gravacoes").GetArrayLength());
        Assert.Equal(0, root.GetProperty("testesDeEstresse").GetArrayLength());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, root.GetProperty("overclock").ValueKind);

        var root2 = Path.Combine(Path.GetTempPath(), "afsbench-report", Guid.NewGuid().ToString("N"));
        try { {
            var saved = ReportBuilder.Save(new AppPaths(root2), d);
            Assert.Equal("relatorio-jogos.html", Path.GetFileName(saved));
            Assert.StartsWith("relatorio-jogos-fc27-", new DirectoryInfo(Path.GetDirectoryName(saved)!).Name);
        } }
        finally { if (Directory.Exists(root2)) Directory.Delete(root2, true); }
        // LoL travado em ~120 é marcado para a comparação com o esperado não enganar.
        Assert.Contains("\"travado\":true", ReportBuilder.Json(d with { OnlyExe = null }));
    }

    [Fact]
    public void GamesReport_UsesItsOwnDirectPage()
    {
        var games = ReportBuilder.Html(Data() with { Kind = ReportKind.Jogos });
        var full = ReportBuilder.Html(Data());
        Assert.Contains("AfsBench · relatório de jogos", games);
        Assert.Contains("Resumo por jogo", games);
        Assert.DoesNotContain("/*AFSBENCH_DADOS*/", games);
        Assert.DoesNotContain("Resumo por jogo", full);
        Assert.DoesNotContain("SERIAL", games);
    }

    [Fact]
    public void Save_WritesUnderRelatorios()
    {
        var root = Path.Combine(Path.GetTempPath(), "afsbench-report", Guid.NewGuid().ToString("N"));
        try
        {
            var file = ReportBuilder.Save(new AppPaths(root), Data());
            Assert.Equal(Path.Combine(root, "documentos", "Relatórios"), Directory.GetParent(Path.GetDirectoryName(file)!)!.FullName);
            Assert.StartsWith("relatorio-", new DirectoryInfo(Path.GetDirectoryName(file)!).Name);
            Assert.Equal("relatorio.html", Path.GetFileName(file));
            // Segundo relatório no mesmo minuto: outra pasta, o primeiro continua lá.
            var second = ReportBuilder.Save(new AppPaths(root), Data());
            Assert.NotEqual(file, second);
            Assert.True(File.Exists(file) && File.Exists(second));
            Assert.Contains("const DATA = {", File.ReadAllText(file));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
