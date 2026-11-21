using AfsBench.App.ViewModels;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Testing;

namespace AfsBench.App.Tests;

internal sealed class NullCpuRam : ICpuRamLoad
{
    public bool Running { get; private set; }
    public long CpuErrors => 0;
    public long MemoryErrors => 0;
    public long MemoryPasses => 0;
    public long MemoryAllocatedBytes => 0;
    public void Start(bool cpu, bool ram, CpuMode mode = CpuMode.Normal) => Running = true;
    public void Stop() => Running = false;
}

internal sealed class NullGpu : IGpuLoad
{
    public bool Running { get; private set; }
    public bool ClosedByUser => false;
    public string? Error => null;
    public string? AdapterUsed => null;
    public double Fps => 0;
    public void Start(GpuIntensity intensity, string? adapterName) => Running = true;
    public void Stop() => Running = false;
    public IReadOnlyList<double> DrainFrameTimes() => [];
}

internal sealed class NoErrors : IHardwareErrorSource
{
    public int CountSince(DateTimeOffset since) => 0;
}

public class TempTileTests
{
    [Fact]
    public void Normal_IsOk()
    {
        var t = new TempTile("CPU");
        t.Update(60, 62, 85);
        Assert.Equal(("60,0 °C", "máx. 62,0 °C", "limite 85 °C", Zone.Ok), (t.ValueText, t.MaxText, t.LimitText, t.Zone));
        Assert.Equal(60 / 85.0, t.Fraction, 3);
    }

    [Fact] public void NearLimit_IsWarning() { var t = new TempTile("CPU"); t.Update(81, 81, 85); Assert.Equal(Zone.Alerta, t.Zone); }
    [Fact] public void AtLimit_IsDanger() { var t = new TempTile("CPU"); t.Update(85, 85, 85); Assert.Equal(Zone.Perigo, t.Zone); }

    [Fact]
    public void NoReading()
    {
        var t = new TempTile("CPU");
        t.Update(null, null, 85);
        Assert.Equal(("sem leitura", 0.0), (t.ValueText, t.Fraction));
    }
}

public sealed class TestsViewModelTests : IDisposable
{
    private readonly TempPaths temp = new();
    private readonly SettingsStore settings;
    private readonly TestRunner runner = new(new NullCpuRam(), new NullGpu(), new NoErrors(), TimeProvider.System);

    public TestsViewModelTests() => settings = new SettingsStore(temp.Paths);
    public void Dispose() => temp.Dispose();

    private TestsViewModel Vm(string? gpuId = "PCI-5060") => new(runner, settings, () => gpuId, a => a());

    [Fact]
    public void SelectProfile_OnlyOneSelected()
    {
        var vm = Vm();
        vm.SelectProfileCommand.Execute(vm.Profiles[2]);
        Assert.Same(vm.Profiles[2], vm.Selected);
        Assert.Single(vm.Profiles, p => p.IsSelected);
    }

    // Parado, os medidores mostram a temperatura atual (para a live já começar com números na tela).
    [Fact]
    public void Idle_ShowsCurrentTemps()
    {
        var vm = Vm();
        vm.Preview(new SensorSnapshot(DateTimeOffset.Now,
        [
            new SensorReading("c", "/cpu", "Xeon", "CPU", SensorKind.Temperature, "CPU Package", 37, "°C"),
            new SensorReading("g", "/gpu", "RTX", "GPU", SensorKind.Temperature, "GPU Core", 41, "°C"),
        ]));
        Assert.Equal("37,0 °C", vm.CpuTemp.ValueText);
        Assert.Equal("41,0 °C", vm.GpuTemp.ValueText);
        Assert.Equal("limite 85 °C", vm.CpuTemp.LimitText);
    }

    [Fact]
    public void GpuProtected_IsSaved()
    {
        Vm().GpuProtected = true;
        Assert.Contains("PCI-5060", settings.Load().ProtectedComponentIds);
        Assert.True(Vm().GpuProtected);
        Vm().GpuProtected = false;
        Assert.Empty(settings.Load().ProtectedComponentIds);
    }

    [Fact]
    public async Task Run_Completes_ShowsResult()
    {
        var vm = Vm();
        vm.Selected = new ProfileItem(new TestProfile("t", "Teste", "d", new TestLoads(true, false, false),
            TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1)));
        var run = vm.StartCommand.ExecuteAsync(null);
        Assert.True(vm.IsRunning);

        var t0 = DateTimeOffset.Now;
        for (var i = 0; i < 10 && !run.IsCompleted; i++)
        {
            runner.Feed(new SensorSnapshot(t0.AddSeconds(i),
                [new SensorReading("c", "/cpu", "Xeon", "CPU", SensorKind.Temperature, "CPU Package", 50 + i, "°C")]));
            for (var k = 0; k < 100 && runner.Pending > 0; k++)
                await Task.Delay(2, TestContext.Current.CancellationToken);
        }
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.False(vm.IsRunning);
        Assert.NotNull(vm.Result);
        Assert.Equal("CONCLUÍDO", vm.Result.OutcomeText);
        Assert.Contains(vm.Result.Rows, r => r.Name == "Temperatura CPU");
    }
}
