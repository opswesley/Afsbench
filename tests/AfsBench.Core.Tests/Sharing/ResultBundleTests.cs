using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sharing;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Tests.Sharing;

public sealed class ResultBundleTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 20, 0, 0, TimeSpan.Zero);
    private readonly string root = Path.Combine(Path.GetTempPath(), "afsbench-bundle", Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }

    private static HardwareInventory Inv() => new(T0, new OsInfo("Windows 11", "10", "26200", "x64"), new MotherboardInfo(null, null, null, null, null), [],
        [new MemoryModule("A", 8L << 30, "DDR4", 2400, 2400, "T", "P", "SERIAL-RAM")],
        [new DiskInfo("HD", "SERIAL-DISCO", 1L << 40, "HDD", "SATA", "Saudável", 30, null, null)],
        [new GpuInfo("RTX 5060", @"PCI\VEN_10DE&SUBSYS_SEGREDO", 8L << 30, "1", null)],
        [new MonitorInfo("AOC", "24", "SERIAL-MON", 1920, 1080, 60, 75, null)]);

    private static BenchmarkResult Bench(string test, double score, string config = "x") =>
        new($"{test}-{score}", test, "n", config, T0, T0, "Concluido", null, [], score, 1, null, null, null, null, null);

    private static GameSessionRecord Session(string game, double avg) => new(Guid.NewGuid().ToString("N"), new GameInfo("g", game, 1920, 1080, 60),
        null, null, T0, T0.AddMinutes(10), new FpsSummary(40, avg, 70, 30, 20, TimeSpan.FromMinutes(10), TimeSpan.Zero), []);

    [Fact]
    public void Export_LeavesSerialsOut_AndImportReadsItBack()
    {
        var bundle = ResultBundle.Create("Xeon com HD", T0, Inv(), [Bench("cpu-jogo-v1", 140)], [], [Session("Dragon's Dogma 2", 60)], []);
        var file = BundleStore.Write(bundle, root);
        var text = File.ReadAllText(file);
        Assert.DoesNotContain("SERIAL", text);
        Assert.DoesNotContain("SEGREDO", text);
        Assert.EndsWith(".afsbench", file);

        var store = new BundleStore(new AppPaths(Path.Combine(root, "app")));
        var imported = store.Import(file)!;
        Assert.Equal("Xeon com HD", imported.Name);
        Assert.Single(store.Imported());
    }

    [Fact]
    public void NotABundle_IsRefused()
    {
        Directory.CreateDirectory(root);
        var file = Path.Combine(root, "qualquer.afsbench");
        File.WriteAllText(file, "{\"isso\":\"não é pacote\"}");
        Assert.Null(BundleStore.Read(file));
        File.WriteAllText(file, "lixo");
        Assert.Null(BundleStore.Read(file));
    }

    [Fact]
    public void Compare_BenchmarksAndGames_WithDiffPct_LowerIsBetterFlipped()
    {
        var hd = ResultBundle.Create("HD", T0, null,
            [Bench("cpu-jogo-v1", 140), Bench("carregamento-v1", 20, "Mapa · unidade D:")], [], [Session("Dragon's Dogma 2", 60)], []);
        var ssd = ResultBundle.Create("SSD", T0, null,
            [Bench("cpu-jogo-v1", 140), Bench("carregamento-v1", 5, "Mapa · unidade C:")], [], [Session("Dragon's Dogma 2", 63)], []);
        var rows = BundleComparison.Compare(hd, ssd);
        var load = rows.Single(r => r.Item == "Carregamento de jogo");
        Assert.Equal(75, load.DiffPct!.Value, 1); // 20 s para 5 s: 75% melhor
        Assert.Equal("5,0 s (C:)", load.Right);
        Assert.Equal(0, rows.Single(r => r.Item == "Processador em jogo").DiffPct);
        Assert.Equal(5, rows.Single(r => r.Item == "Dragon's Dogma 2").DiffPct!.Value, 1);
    }
}
