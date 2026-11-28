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
    public long MemoryAllocatedBytes => 1L << 30;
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
        Assert.Equal(("60", "máx. 62 °C", "25 °C até o limite de 85 °C", Zone.Ok), (t.Number, t.MaxShort, t.HeadroomText, t.Zone));
        Assert.Equal((60 - 30) / (85.0 - 30), t.RulerFraction, 3);
    }

    [Fact] public void NearLimit_IsWarning() { var t = new TempTile("CPU"); t.Update(81, 81, 85); Assert.Equal(Zone.Alerta, t.Zone); }
    [Fact] public void AtLimit_IsDanger() { var t = new TempTile("CPU"); t.Update(85, 85, 85); Assert.Equal(Zone.Perigo, t.Zone); }

    [Fact]
    public void NoReading()
    {
        var t = new TempTile("CPU");
        t.Update(null, null, 85);
        Assert.Equal(((string?)null, 0.0, "limite de 85 °C"), (t.Number, t.RulerFraction, t.HeadroomText));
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
        Assert.Equal("37", vm.CpuTemp.Number);
        Assert.Equal("41", vm.GpuTemp.Number);
        Assert.Equal("48 °C até o limite de 85 °C", vm.CpuTemp.HeadroomText);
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
        Assert.Equal("Concluído", vm.Result.OutcomeText);
        Assert.True(vm.ShowingResult);
        Assert.Equal("Concluído", vm.StageText);
        Assert.Contains(vm.Result.Rows, r => r.Name == "Temperatura do processador");
    }

    private static SensorReading Cpu(SensorKind kind, string name, double? v, string unit) => new($"/intelcpu/0/{kind}/{name}", "/intelcpu/0", "Intel Xeon E5-2667 v4", "CPU", kind, name, v, unit);
    private static SensorReading Gpu(SensorKind kind, string name, double? v, string unit) => new($"/gpu-nvidia/0/{kind}/{name}", "/gpu-nvidia/0", "NVIDIA GeForce RTX 5060", "GPU", kind, name, v, unit);

    /// <summary>Uma leitura do PC do Lucas (Xeon E5-2667 v4 e RTX 5060) no meio do teste "Padrão: PC inteiro".</summary>
    internal static SensorSnapshot Leitura(DateTimeOffset at, double cpuT, double gpuT, double cpuU = 100, double gpuU = 99,
        double cpuW = 112, double gpuW = 138, double cpuMhz = 3180, double gpuMhz = 2805) => new(at,
    [
        Cpu(SensorKind.Temperature, "CPU Package", cpuT, "°C"),
        Cpu(SensorKind.Load, "CPU Total", cpuU, "%"),
        Cpu(SensorKind.Clock, "CPU Core #1", cpuMhz, "MHz"),
        Cpu(SensorKind.Power, "CPU Package", cpuW, "W"),
        Gpu(SensorKind.Temperature, "GPU Core", gpuT, "°C"),
        Gpu(SensorKind.Load, "GPU Core", gpuU, "%"),
        Gpu(SensorKind.Clock, "GPU Core", gpuMhz, "MHz"),
        Gpu(SensorKind.Power, "GPU Package", gpuW, "W"),
    ]);

    private static TestProgress Progresso(SensorSnapshot s, TestStage stage = TestStage.Testando, double totalRemaining = 228,
        double stageRemaining = 108, double? fps = 236, GuardDecision? guard = null) =>
        new(stage, TimeSpan.FromSeconds(stageRemaining), TimeSpan.FromSeconds(totalRemaining), guard ?? GuardDecision.Ok, s, fps, new GuardLimits(95, 87));

    // A linha de cada quadro mostra só o último minuto: 60 leituras, uma por segundo, no mesmo anel (sem lista nova).
    [Fact]
    public void UltimoMinuto_GuardaSo60Segundos()
    {
        var vm = Vm();
        var anel = vm.CpuTempSpark;
        var t0 = DateTimeOffset.Now;
        for (var i = 0; i < 90; i++)
            vm.Apply(Progresso(Leitura(t0.AddSeconds(i), 30 + i * 0.5, 40)));

        Assert.Same(anel, vm.CpuTempSpark);
        Assert.Equal(60, vm.CpuTempSpark.Count);
        Assert.Equal(30 + 30 * 0.5, vm.CpuTempSpark[0]);
        Assert.Equal(30 + 89 * 0.5, vm.CpuTempSpark.Last);
        Assert.All(new[] { vm.GpuTempSpark, vm.FpsSpark, vm.CpuLoadSpark, vm.GpuLoadSpark, vm.GpuClockSpark, vm.CpuPowerSpark, vm.GpuPowerSpark, vm.CpuClockSpark },
            s => Assert.Equal(60, s.Count));

        // Com leituras de meio em meio segundo, entra só uma por segundo: o anel continua cobrindo 60 segundos.
        var t1 = t0.AddSeconds(90);
        for (var i = 0; i < 20; i++)
            vm.Apply(Progresso(Leitura(t1.AddSeconds(i * 0.5), 90, 40)));
        Assert.Equal(60, vm.CpuTempSpark.Count);
        Assert.Equal(90, vm.CpuTempSpark.Last);
        Assert.Equal(30 + 40 * 0.5, vm.CpuTempSpark[0]);
    }

    // As escalas das linhas são fixas (do modelo aprovado): a linha não estica para encher o quadro.
    [Fact]
    public void Escalas_FixasDoModelo()
    {
        Assert.Equal((30.0, 100.0), (LiveScale.TempMin, LiveScale.TempMax));
        Assert.Equal((0.0, 105.0), (LiveScale.LoadMin, LiveScale.LoadMax));
        Assert.Equal((0.0, 300.0), (LiveScale.FpsMin, LiveScale.FpsMax));
        Assert.Equal((0.0, 160.0), (LiveScale.PowerMin, LiveScale.PowerMax));
        Assert.Equal((0.0, 3200.0), (LiveScale.GpuClockMin, LiveScale.GpuClockMax));
        Assert.Equal((0.0, 4.0), (LiveScale.CpuClockMin, LiveScale.CpuClockMax));
    }

    [Fact]
    public void Quadros_ValoresDoTesteRodando()
    {
        var vm = Vm();
        var t0 = DateTimeOffset.Now;
        for (var i = 0; i < 60; i++)
            vm.Apply(Progresso(Leitura(t0.AddSeconds(i), 77 + (i % 2), 70, cpuU: 99 + (i % 2), gpuW: 136 + (i % 5))));
        Assert.Equal(("78", "70"), (vm.CpuTemp.Number, vm.GpuTemp.Number));
        Assert.Equal("17 °C até o limite de 95 °C", vm.CpuTemp.HeadroomText);
        Assert.Equal("17 °C até o limite de 87 °C", vm.GpuTemp.HeadroomText);
        Assert.Equal((78 - 30) / (95.0 - 30), vm.CpuTemp.RulerFraction, 3);
        Assert.Equal("máx. 78 °C", vm.CpuTemp.MaxShort);
        Assert.Equal(("100", "99", "236", "2.805", "112", "140", "3,2"),
            (vm.CpuLoadValue, vm.GpuLoadValue, vm.FpsValue, vm.GpuClockValue, vm.CpuPowerValue, vm.GpuPowerValue, vm.CpuClockValue));
        Assert.Equal("mín. 99, média 100, máx. 100", vm.CpuLoadSub);
        Assert.Equal("mín. 136, média 138, máx. 140", vm.GpuPowerSub);
        Assert.Equal("mín. 3,2, média 3,2, máx. 3,2", vm.CpuClockSub);
    }

    [Fact]
    public void Fps_SemPlaca_SemLeitura()
    {
        var vm = Vm();
        vm.Apply(Progresso(Leitura(DateTimeOffset.Now, 50, 40), fps: null));
        Assert.Null(vm.FpsValue);
        Assert.Null(vm.FpsSpark.Last);
    }

    [Fact]
    public void Lista_PorNivel_ComPecaETempo()
    {
        var vm = Vm();
        Assert.Equal(9, vm.Profiles.Count);
        Assert.Equal(["Rápido", null, "Padrão", null, "Longo", null, "Extremo", null, null], vm.Profiles.Select(p => p.GroupHeader));
        var pc = vm.Profiles.Single(p => p.Profile.Id == "padrao-completo");
        Assert.Equal(("Padrão", "PC inteiro", "monitor", "14 min"), (pc.Level, pc.PartName, pc.IconKey, pc.DurationText));
        Assert.Equal("Processador, memória e placa de vídeo juntos", pc.ShortDescription);
        var ram = vm.Profiles.Single(p => p.Profile.Id == "ram");
        Assert.Equal(("Padrão", "Memória RAM", "memory"), (ram.Level, ram.PartName, ram.IconKey));
        var x = vm.Profiles.Single(p => p.Profile.Id == "extremo-gpu");
        Assert.Equal(("Extremo", "Placa de vídeo", "gpu", true), (x.Level, x.PartName, x.IconKey, x.IsExtreme));
        Assert.DoesNotContain(vm.Profiles, p => p.PartName.Contains(':'));
    }

    [Fact]
    public void Etapas_BarraERotulos()
    {
        var vm = Vm();
        vm.Selected = vm.Profiles.Single(p => p.Profile.Id == "padrao-completo");
        Assert.Equal([120.0, 600.0, 120.0], vm.Stages.Select(s => s.Weight));
        var etapas = vm.Stages;
        // 6:12 de 14:00: aquecimento cheio, teste com 252 de 600 segundos e o resfriamento vazio.
        vm.Apply(Progresso(Leitura(DateTimeOffset.Now, 70, 60), TestStage.Testando, totalRemaining: 468, stageRemaining: 348));
        Assert.Same(etapas, vm.Stages);
        Assert.Equal(1, vm.Stages[0].Fill, 3);
        Assert.Equal(252 / 600.0, vm.Stages[1].Fill, 3);
        Assert.Equal(0, vm.Stages[2].Fill, 3);
        Assert.Equal(["Aquecimento", "Teste, agora (5:48)", "Resfriamento"], vm.Stages.Select(s => s.Label));
        Assert.Equal([false, true, false], vm.Stages.Select(s => s.IsCurrent));
        Assert.Equal(("7:48", "faltam, de 14:00"), (vm.ClockText, vm.ClockSub));
    }

    [Fact]
    public void FaixaDoLimite_OkEAviso()
    {
        var vm = Vm();
        vm.Selected = vm.Profiles.Single(p => p.Profile.Id == "padrao-completo");
        vm.Preview(Leitura(DateTimeOffset.Now, 40, 38));
        Assert.Equal("O AfsBench para sozinho se o processador chegar a 85 °C ou a placa de vídeo a 83 °C.", vm.LimitText);
        Assert.False(vm.GuardIsWarning);

        vm.Apply(Progresso(Leitura(DateTimeOffset.Now, 70, 60)));
        Assert.Equal("Tudo dentro do limite. O AfsBench para sozinho se o processador chegar a 95 °C ou a placa de vídeo a 87 °C.", vm.LimitText);

        vm.Apply(Progresso(Leitura(DateTimeOffset.Now, 91, 60), guard: new GuardDecision(GuardLevel.Warning, "CPU perto do limite: 91 °C de 95 °C.")));
        Assert.True(vm.GuardIsWarning);
        Assert.Equal("CPU perto do limite: 91 °C de 95 °C.", vm.LimitText);

        vm.Selected = vm.Profiles.Single(p => p.Profile.Id == "rapido-gpu");
        vm.Apply(Progresso(Leitura(DateTimeOffset.Now, 50, 60)));
        Assert.Equal("Tudo dentro do limite. O AfsBench para sozinho se a placa de vídeo chegar a 87 °C.", vm.LimitText);
    }

    [Fact]
    public void Resultado_AlternaComOsQuadros()
    {
        var vm = Vm();
        Assert.False(vm.ShowingResult);
        Assert.False(vm.ShowResultCommand.CanExecute(null));
        vm.ShowLiveCommand.Execute(null);
        Assert.False(vm.ShowingResult);
    }

    // O FPS some no meio do teste (uma leitura sem quadro): a linha de baixo continua com o último minuto.
    [Fact]
    public void FpsSub_LeituraSemFps_MantemOMinuto()
    {
        var vm = Vm();
        vm.Selected = vm.Profiles.Single(p => p.Profile.Id == "padrao-completo");
        Assert.Equal("aparece quando a cena da placa de vídeo rodar", vm.FpsSub);
        var t0 = DateTimeOffset.Now;
        for (var i = 0; i < 10; i++)
            vm.Apply(Progresso(Leitura(t0.AddSeconds(i), 60, 60), fps: 230 + i * 2));
        Assert.Equal("mín. 230, média 239, máx. 248", vm.FpsSub);
        vm.Apply(Progresso(Leitura(t0.AddSeconds(10), 60, 60), fps: null));
        Assert.Null(vm.FpsValue);
        Assert.Equal("mín. 230, média 239, máx. 248", vm.FpsSub);

        var cpu = Vm();
        cpu.Selected = cpu.Profiles.Single(p => p.Profile.Id == "rapido-cpu");
        cpu.Apply(Progresso(Leitura(t0, 60, 40), fps: null));
        Assert.Equal("só nos testes da placa de vídeo", cpu.FpsSub);
    }
}
