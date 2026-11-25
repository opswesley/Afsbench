using AfsBench.App.ViewModels;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

/// <summary>Benchmark e teste de memória não rodam juntos (a banda mediria a memória que o teste ocupa).</summary>
public sealed class BenchmarkMemoryBusyTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "afsbench-busy-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, true);
    }

    [Fact]
    public async Task Benchmark_ComTesteDeMemoriaRodando_NaoRoda()
    {
        var engines = 0;
        var vm = new BenchmarksViewModel(new BenchmarkRunner(new FakeTimeProvider()), new BenchmarkStore(new AppPaths(root)),
            (_, _, _) => { engines++; throw new InvalidOperationException("não deveria rodar"); },
            () => new GuardLimits(87, 83), () => (null, null), () => false, () => true, a => a());

        await vm.RunCommand.ExecuteAsync(vm.Rows.Single(r => r.Test == BenchmarkCatalog.RamBandwidth));

        Assert.Equal(0, engines);
        Assert.False(vm.IsRunning);
        Assert.Equal(BenchmarksViewModel.BusyMessage, vm.Message);
        Assert.Contains("memória", vm.Message);
    }

    private static MemoryViewModel Memory(Func<bool> benchmarkRunning, Action measured, Action checkedRam) =>
        new(MemoryViewModelTests.Inv,
            _ => { measured(); return Task.FromResult(new MemorySpeedResult(78.4, 41.2, 30.5, 35.1)); },
            (p, _, _) => { checkedRam(); return Task.FromResult(new MemoryCheckResult(20L << 30, p, p, 0, [], false, TimeSpan.FromMinutes(12))); },
            a => a())
        {
            BenchmarkRunning = benchmarkRunning,
        };

    [Fact]
    public async Task TesteDaMemoria_ComBenchmarkRodando_NaoComeca()
    {
        int measured = 0, checkedRam = 0;
        var vm = Memory(() => true, () => measured++, () => checkedRam++);

        await vm.StartCheckCommand.ExecuteAsync(null);
        await vm.MeasureCommand.ExecuteAsync(null);

        Assert.Equal(0, checkedRam);
        Assert.Equal(0, measured);
        Assert.False(vm.IsChecking);
        Assert.False(vm.IsMeasuring);
        Assert.Equal(MemoryViewModel.BusyMessage, vm.CheckResultText);
    }

    [Fact]
    public async Task TesteDaMemoria_SemBenchmark_Roda()
    {
        int measured = 0, checkedRam = 0;
        var vm = Memory(() => false, () => measured++, () => checkedRam++);

        await vm.StartCheckCommand.ExecuteAsync(null);
        await vm.MeasureCommand.ExecuteAsync(null);

        Assert.Equal(1, checkedRam);
        Assert.Equal(1, measured);
    }
}
