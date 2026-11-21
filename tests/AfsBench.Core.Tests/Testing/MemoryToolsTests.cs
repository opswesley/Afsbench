using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Testing;

public class MemoryCheckTests
{
    private const long Small = 16L << 20; // 16 MB: rápido nos testes automáticos

    [Fact]
    public void Budget_LeavesRoomForWindows() => Assert.Equal(8L << 30, MemoryCheck.Budget(10L << 30));
    [Fact] public void Budget_LittleMemory_IsZero() => Assert.Equal(0, MemoryCheck.Budget(1L << 30));

    [Fact]
    public async Task HealthyMemory_NoErrors_AllPatternsAndPasses()
    {
        var progress = new List<MemoryCheckProgress>();
        var check = new MemoryCheck(() => 0) { ChunkBytes = 4L << 20 };
        var r = await check.RunAsync(2, new SyncProgress<MemoryCheckProgress>(progress.Add), TestContext.Current.CancellationToken, Small);
        Assert.Equal(0, r.Errors);
        Assert.Equal(2, r.PassesDone);
        Assert.Equal(Small, r.TestedBytes);
        Assert.False(r.Cancelled);
        Assert.Equal(MemoryCheck.PatternNames, progress.Where(p => p.Pass == 1).Select(p => p.PatternName).Distinct());
    }

    // Simula um bit trocado na RAM depois da gravação: o teste precisa achar.
    [Fact]
    public async Task FlippedBit_IsFound()
    {
        var check = new MemoryCheck(() => 0) { ChunkBytes = 4L << 20, AfterWrite = (chunk, pattern) => { if (pattern == 0) chunk[1234] ^= 1L << 7; } };
        var r = await check.RunAsync(1, null, TestContext.Current.CancellationToken, Small);
        Assert.True(r.Errors >= 1);
        var e = r.FirstErrors[0];
        Assert.Equal(1234 * 8, e.Offset);
        Assert.Equal(1L << 7, e.Expected ^ e.Actual);
    }

    [Fact]
    public async Task Cancel_StopsEarly()
    {
        using var cts = new CancellationTokenSource();
        var check = new MemoryCheck(() => 0) { ChunkBytes = 4L << 20 };
        cts.Cancel();
        var r = await check.RunAsync(5, null, cts.Token, Small);
        Assert.True(r.Cancelled);
        Assert.True(r.PassesDone < 5);
    }

    private sealed class SyncProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}

public class MemorySpeedTests
{
    [Fact]
    public void Measure_SmallSizes_ReturnsPositiveNumbers()
    {
        var r = MemorySpeed.Measure(TestContext.Current.CancellationToken, latencyBytes: 8L << 20, bandwidthBytes: 16L << 20, latencySteps: 200_000, repeats: 1);
        Assert.True(r.LatencyNs > 0);
        Assert.True(r.ReadGBs > 0);
        Assert.True(r.WriteGBs > 0);
        Assert.True(r.CopyGBs > 0);
    }
}
