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
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3), $"demorou {sw.Elapsed}");
    }

    [Fact]
    public void Render_Cancel_StopsFast()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        new CpuRenderEngine(2).RunPass(TimeSpan.FromSeconds(30), cts.Token);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"demorou {sw.Elapsed}");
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
