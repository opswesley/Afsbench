using AfsBench.Windows.Benchmarks;

namespace AfsBench.Windows.Tests.Benchmarks;

public class GpuChildTests
{
    [Fact]
    public void Parse_TakesTheLastJsonLine_IgnoringNoise()
    {
        var r = GpuChild.Parse("aviso do driver\n{\"Score\":1025,\"Details\":{\"FPS médio\":102.5},\"Adapter\":\"RTX 5060\",\"Error\":null}\r\n")!;
        Assert.Equal(1025, r.Score);
        Assert.Equal("RTX 5060", r.Adapter);
        Assert.Null(r.Error);
    }

    [Fact]
    public void Parse_ChildDiedWithoutAnswer_IsNull()
    {
        Assert.Null(GpuChild.Parse(""));
        Assert.Null(GpuChild.Parse("{quebrado"));
    }

    [Fact]
    public void ClosingTheTestWindow_IsAStop_NotAFailure()
    {
        Assert.Throws<OperationCanceledException>(() => GpuChild.ThrowIfFailed(new(null, null, null, GpuChild.Cancelled)));
        Assert.Throws<InvalidOperationException>(() => GpuChild.ThrowIfFailed(new(null, null, null, "driver caiu")));
    }

    // O processo do teste morre sem responder (driver derrubou, por exemplo): vira uma explicação, não um travamento.
    [Fact]
    public void Engine_ChildDiesWithoutAnswer_ExplainsIt()
    {
        var where = Path.Combine(Environment.SystemDirectory, "where.exe");
        using var engine = new GpuChildEngine(GpuChild.Scene, where);
        var ex = Assert.Throws<InvalidOperationException>(() => engine.RunPass(TimeSpan.FromSeconds(1), CancellationToken.None));
        Assert.Contains("sem resposta", ex.Message);
    }

    // Parar no meio: o processo do teste recebe o pedido e o AfsBench volta logo (antes travava a janela).
    [Fact]
    public void Engine_Stop_EndsQuickly()
    {
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        using var engine = new GpuChildEngine(GpuChild.Scene, cmd);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Assert.Throws<OperationCanceledException>(() => engine.RunPass(TimeSpan.FromMinutes(5), cts.Token));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"demorou {sw.Elapsed}");
    }
}
