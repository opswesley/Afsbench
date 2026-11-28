using AfsBench.Core.Benchmarks.Engines;

namespace AfsBench.Core.Tests.Benchmarks;

/// <summary>Fumaça: frações de segundo, só para ver que os motores sobem, medem e param no tempo.</summary>
public sealed class CpuEngineTests
{
    [Fact]
    public void Render_SingleThread_GivesAScore_AndStopsOnTime()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var pass = new CpuRenderEngine(1).RunPass(TimeSpan.FromMilliseconds(400), CancellationToken.None);
        Assert.True(pass.Score > 0);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"demorou {sw.Elapsed}"); // folga para PC ocupado
    }

    [Fact]
    public void Render_Cancel_StopsFast()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        new CpuRenderEngine(2).RunPass(TimeSpan.FromSeconds(30), cts.Token);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(8), $"demorou {sw.Elapsed}"); // sem parar, levaria 30 s
    }

    [Fact]
    public void GameSim_GivesFps()
    {
        // A simulação aquece 2 s por conta própria antes de medir.
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        var pass = new CpuGameEngine().RunPass(TimeSpan.FromMilliseconds(500), cts.Token);
        Assert.True(pass.Score > 0);
        Assert.True(pass.Details!.ContainsKey("FPS nos piores momentos"));
    }
}

public sealed class DiskEngineTests
{
    [Fact]
    public void SmallFile_GivesSpeeds_AndCleansUp()
    {
        var dir = Path.Combine(Path.GetTempPath(), "afsbench-disk", Guid.NewGuid().ToString("N"));
        using (var engine = new DiskEngine(dir, fileMb: 16))
        {
            Assert.Null(engine.Prepare(CancellationToken.None));
            var pass = engine.RunPass(TimeSpan.Zero, CancellationToken.None);
            Assert.True(pass.Score > 0);
            Assert.True(pass.Details!["Leitura sequencial (MB/s)"] > 0);
        }
        Assert.False(Directory.Exists(dir));
    }
}

public sealed class MapLoadEngineTests
{
    [Fact]
    public void SmallMap_GivesSeconds_AndCleansOnlyItsFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "afsbench-mapa", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "do-usuario.txt"), "não pode sumir");
        using (var engine = new MapLoadEngine(dir, packBytes: 8L << 20, assetCount: 20, assetBytes: 4096))
        {
            Assert.Null(engine.Prepare(CancellationToken.None));
            var pass = engine.RunPass(TimeSpan.Zero, CancellationToken.None);
            Assert.True(pass.Score > 0);
            Assert.True(pass.Details!["Arquivos por segundo"] > 0);
        }
        Assert.Equal(["do-usuario.txt"], Directory.GetFiles(dir).Select(Path.GetFileName));
        Directory.Delete(dir, true);
    }
}
