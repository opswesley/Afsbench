using AfsBench.App.ViewModels;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;

namespace AfsBench.App.Tests;

public class MemoryViewModelTests
{
    private static HardwareInventory Inv() => Samples.Inventory() with
    {
        Memory =
        [
            new("DIMM_B1", 8L << 30, "DDR4", 2400, 2400, null, "TEAMGROUP-UD4-3200", "1"),
            new("DIMM_C1", 8L << 30, "DDR4", 2667, 2400, null, "RM-D4-8G-3200Z", "2"),
            new("DIMM_D1", 8L << 30, "DDR4", 2667, 2400, null, "RM-D4-8G-3200Z", "3"),
        ],
    };

    private static MemoryViewModel Vm(Func<CancellationToken, Task<MemorySpeedResult>>? speed = null,
        Func<int, IProgress<MemoryCheckProgress>, CancellationToken, Task<MemoryCheckResult>>? check = null) =>
        new(Inv, speed ?? (_ => Task.FromResult(new MemorySpeedResult(78.4, 41.2, 30.5, 35.1))),
            check ?? ((p, _, _) => Task.FromResult(new MemoryCheckResult(20L << 30, p, p, 0, [], false, TimeSpan.FromMinutes(12)))), a => a());

    [Fact]
    public void Summary_FromInventory()
    {
        var vm = Vm();
        vm.RefreshSummary();
        Assert.Equal("24 GB", vm.TotalText);
        Assert.Equal("3 × 8 GB DDR4", vm.ModulesText);
        Assert.Equal("2400 MT/s", vm.ConfiguredSpeedText);
        Assert.Equal("Team Group, Rise Mode", vm.BrandsText);
    }

    [Fact]
    public async Task Measure_ShowsNumbers()
    {
        var vm = Vm();
        await vm.MeasureCommand.ExecuteAsync(null);
        Assert.Equal(("78,4 ns", "41,2 GB/s", "30,5 GB/s", "35,1 GB/s"), (vm.LatencyText, vm.ReadText, vm.WriteText, vm.CopyText));
        Assert.False(vm.IsMeasuring);
    }

    [Fact]
    public async Task Check_NoErrors_IsApproved()
    {
        var vm = Vm();
        vm.SelectedPasses = 3;
        await vm.StartCheckCommand.ExecuteAsync(null);
        Assert.Equal("APROVADA", vm.CheckVerdict);
        Assert.Equal("Nenhum erro em 3 passadas sobre 20 GB.", vm.CheckResultText);
        Assert.Equal(Zone.Ok, vm.CheckZone);
    }

    [Fact]
    public async Task Check_WithErrors_IsRejected()
    {
        var vm = Vm(check: (p, _, _) => Task.FromResult(new MemoryCheckResult(20L << 30, 1, p, 7,
            [new MemoryErrorInfo(1, "Xadrez", 4096, 1, 3)], false, TimeSpan.FromMinutes(3))));
        await vm.StartCheckCommand.ExecuteAsync(null);
        Assert.Equal("COM ERROS", vm.CheckVerdict);
        Assert.Equal(Zone.Perigo, vm.CheckZone);
        Assert.Contains("7 erros", vm.CheckResultText);
    }

    // O teste de RAM também esquenta a CPU; no limite, para.
    [Fact]
    public async Task Check_StopsWhenCpuTooHot()
    {
        CancellationToken seen = default;
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (p, _, ct) => { seen = ct; ct.Register(() => gate.TrySetResult(new MemoryCheckResult(1, 0, p, 0, [], true, TimeSpan.Zero))); return gate.Task; });
        var run = vm.StartCheckCommand.ExecuteAsync(null);
        vm.Preview(new SensorSnapshot(DateTimeOffset.Now, [new SensorReading("c", "/cpu", "Xeon", "CPU", SensorKind.Temperature, "CPU Package", 99, "°C")]));
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(seen.IsCancellationRequested);
        Assert.Equal("CPU chegou a 99 °C (limite 85 °C). Teste de memória parado.", vm.CheckResultText);
    }
}
