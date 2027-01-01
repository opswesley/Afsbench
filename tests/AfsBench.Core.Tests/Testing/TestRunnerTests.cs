using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using Microsoft.Extensions.Time.Testing;
using TestResult = AfsBench.Core.Testing.TestResult;

namespace AfsBench.Core.Tests.Testing;

public class RamBudgetTests
{
    [Fact] public void Uses60Percent() => Assert.Equal((long)(20L * (1L << 30) * 0.6), RamBudget.Compute(20L << 30));
    [Fact] public void AlwaysLeaves3GbFree() => Assert.Equal(2L << 30, RamBudget.Compute(5L << 30));
    [Fact] public void LittleMemory_IsZero() => Assert.Equal(0, RamBudget.Compute(2L << 30));
}

internal sealed class FakeCpuRam : ICpuRamLoad
{
    public bool Running { get; private set; }
    public long CpuErrors { get; set; }
    public long MemoryErrors { get; set; }
    public long MemoryPasses { get; set; }
    public long MemoryAllocatedBytes { get; set; } = 1L << 30;
    public (bool Cpu, bool Ram)? Started { get; private set; }
    public CpuMode Mode { get; private set; }
    public void Start(bool cpu, bool ram, CpuMode mode = CpuMode.Normal) { Running = true; Started = (cpu, ram); Mode = mode; }
    public void Stop() => Running = false;
}

internal sealed class FakeGpu : IGpuLoad
{
    public bool Running { get; private set; }
    public bool ClosedByUser { get; set; }
    public string? Error { get; set; }
    public string? AdapterUsed => "RTX teste";
    public double Fps { get; set; } = 100;
    public bool StartedOnce { get; private set; }
    public void Start(GpuIntensity intensity, string? adapterName) { Running = true; StartedOnce = true; }
    public void Stop() => Running = false;
    public IReadOnlyList<double> DrainFrameTimes() => Running ? [10, 10, 12] : [];
}

internal sealed class FakeErrors : IHardwareErrorSource
{
    public int Count { get; set; }
    public int CountSince(DateTimeOffset since) => Count;
}

/// <summary>Registro de eventos lento: a consulta só responde quando <see cref="Gate"/> abre.</summary>
internal sealed class SlowErrors : IHardwareErrorSource
{
    public ManualResetEventSlim Gate { get; } = new();
    public ManualResetEventSlim Asked { get; } = new();
    public int Count { get; set; }

    public int CountSince(DateTimeOffset since)
    {
        Asked.Set();
        Gate.Wait(TimeSpan.FromSeconds(10));
        return Count;
    }
}

public class TestRunnerTests
{
    private readonly FakeCpuRam cpuRam = new();
    private readonly FakeGpu gpu = new();
    private readonly FakeErrors errors = new();
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 11, 13, 20, 0, 0, TimeSpan.Zero));
    private readonly List<TestProgress> progress = [];

    // Perfil curto: 2 s aquecendo, 3 s testando, 2 s resfriando (1 leitura por segundo).
    private static TestProfile Profile(bool cpu = true, bool ram = false, bool gpu = false) =>
        new("t", "Teste", "teste", new TestLoads(cpu, ram, gpu), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(2));

    private TestRunner Runner() => new(cpuRam, gpu, errors, time);

    private SensorSnapshot Snap(double? cpuTemp = 60, double? gpuTemp = 55) => new(time.GetUtcNow(),
    [
        ThermalLimitsTests.R("c", "CPU", SensorKind.Temperature, "CPU Package", cpuTemp),
        ThermalLimitsTests.R("g", "GPU", SensorKind.Temperature, "GPU Core", gpuTemp),
    ]);

    /// <summary>Alimenta uma leitura por segundo até o teste acabar (ou o limite de leituras).</summary>
    private async Task<TestResult> Drive(TestRunner runner, Task<TestResult> run, Func<int, SensorSnapshot>? snap = null, int max = 30)
    {
        for (var i = 0; i < max && !run.IsCompleted; i++)
        {
            runner.Feed(snap?.Invoke(i) ?? Snap());
            await WaitIdle(runner, run);
            time.Advance(TimeSpan.FromSeconds(1));
        }
        return await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    private static async Task WaitIdle(TestRunner runner, Task run)
    {
        for (var i = 0; i < 200 && runner.Pending > 0 && !run.IsCompleted; i++)
            await Task.Delay(2, TestContext.Current.CancellationToken);
    }

    private Task<TestResult> Start(TestRunner runner, TestProfile p, RunOptions? o = null, CancellationToken ct = default)
    {
        runner.Progress += x => { lock (progress) progress.Add(x); };
        return runner.RunAsync(p, o ?? new RunOptions(), ct);
    }

    [Fact]
    public async Task FullRun_Completes_AndStopsLoads()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile()));
        Assert.Equal(TestOutcome.Concluido, result.Outcome);
        Assert.False(cpuRam.Running);
        Assert.Equal((true, false), cpuRam.Started);
        Assert.Contains(progress, p => p.Stage == TestStage.Aquecendo);
        Assert.Contains(progress, p => p.Stage == TestStage.Testando);
        Assert.Contains(progress, p => p.Stage == TestStage.Resfriando);
    }

    // Pouca RAM livre: o teste de memória não reservou nada, então não pode sair "Concluído, 0 erros".
    [Fact]
    public async Task RamTest_WithNoMemoryReserved_IsNotAPass()
    {
        cpuRam.MemoryAllocatedBytes = 0;
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile(cpu: false, ram: true)));
        Assert.Equal(TestOutcome.Erro, result.Outcome);
        Assert.Equal(TestRunner.NoMemoryTested, result.Reason);
    }

    // Só o período "Testando" entra nas estatísticas.
    [Fact]
    public async Task Stats_OnlyFromTestingStage()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile()), i => Snap(cpuTemp: 60 + i));
        Assert.Equal(3, result.Stats[Metric.CpuTemp].Count);
    }

    [Fact]
    public async Task Overheat_Aborts_WithReason_AndStopsLoads()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile()), i => Snap(cpuTemp: i < 3 ? 60 : 95));
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Equal("CPU chegou a 95 °C (limite 85 °C).", result.Reason);
        Assert.False(cpuRam.Running);
    }

    [Fact]
    public async Task NoCpuTemp_AtStart_RefusesToStart()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile()), _ => Snap(cpuTemp: null));
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Null(cpuRam.Started);
        Assert.Equal("Sem leitura de temperatura da CPU. Abra o AfsBench como administrador e confira o driver PawnIO.", result.Reason);
    }

    [Fact]
    public async Task AlreadyHot_RefusesToStart()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile()), _ => Snap(cpuTemp: 80));
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Null(cpuRam.Started);
    }

    [Fact]
    public async Task ProtectedGpu_RefusesGpuTest()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile(cpu: false, gpu: true), new RunOptions(GpuProtected: true)));
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Equal("A placa de vídeo está marcada como protegida. Teste de GPU bloqueado.", result.Reason);
        Assert.False(gpu.StartedOnce);
    }

    [Fact]
    public async Task UserCancel_IsInterrupted_AndStopsLoads()
    {
        using var cts = new CancellationTokenSource();
        var runner = Runner();
        var run = Start(runner, Profile(), ct: cts.Token);
        var result = await Drive(runner, run, i => { if (i == 3) cts.Cancel(); return Snap(); });
        Assert.Equal(TestOutcome.Interrompido, result.Outcome);
        Assert.False(cpuRam.Running);
    }

    // Monitoramento parou de mandar leituras: sem informação, para.
    [Fact]
    public async Task SensorsStop_Aborts()
    {
        var runner = Runner();
        var run = Start(runner, Profile());
        runner.Feed(Snap());
        await WaitIdle(runner, run);
        for (var i = 0; i < 10 && !run.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
        var result = await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Equal("As leituras dos sensores pararam. Teste parado por segurança.", result.Reason);
        Assert.False(cpuRam.Running);
    }

    [Fact]
    public async Task GpuRun_RecordsFps()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile(cpu: false, gpu: true)));
        Assert.Equal(TestOutcome.Concluido, result.Outcome);
        Assert.Equal(100, result.Stats.Fps.Average);
        Assert.NotNull(result.Stats.OnePercentLowFps);
        Assert.False(gpu.Running);
    }

    [Fact]
    public async Task GpuError_IsError()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile(cpu: false, gpu: true)), i => { if (i == 3) gpu.Error = "falhou o DirectX"; return Snap(); });
        Assert.Equal(TestOutcome.Erro, result.Outcome);
        Assert.Equal("Erro no teste de GPU: falhou o DirectX", result.Reason);
    }

    [Fact]
    public async Task MemoryErrors_Abort()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile(cpu: false, ram: true)), i => { if (i == 3) cpuRam.MemoryErrors = 2; return Snap(); });
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Equal(2, result.MemoryErrors);
    }

    [Fact]
    public async Task ExtremeProfile_StartsCpuInExtremeMode()
    {
        var runner = Runner();
        await Drive(runner, Start(runner, TestProfiles.Get("extremo-cpu") with
        {
            Warmup = TimeSpan.FromSeconds(1), Run = TimeSpan.FromSeconds(1), Cooldown = TimeSpan.FromSeconds(1),
        }));
        Assert.Equal(CpuMode.Extremo, cpuRam.Mode);
    }

    [Fact]
    public async Task HardwareErrors_Abort()
    {
        var runner = Runner();
        errors.Count = 1;
        var result = await Drive(runner, Start(runner, Profile() with { Run = TimeSpan.FromSeconds(20) }), i => { Thread.Sleep(5); return Snap(); });
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Equal("O Windows registrou 1 erro de hardware durante o teste.", result.Reason);
    }

    // Erro registrado só nos últimos segundos de carga: a consulta feita ao desligar pega, com ou sem resfriamento.
    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public async Task HardwareErrorAtTheEndOfTheLoad_IsNotLost(int cooldownSeconds)
    {
        var runner = new TestRunner(cpuRam, gpu, new ErrorsAfterLoad(cpuRam), time);
        var profile = Profile() with { Cooldown = TimeSpan.FromSeconds(cooldownSeconds) };
        var result = await Drive(runner, Start(runner, profile));
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Equal("O Windows registrou 1 erro de hardware durante o teste.", result.Reason);
        Assert.Equal(1, result.HardwareErrors);
    }

    private sealed class ErrorsAfterLoad(FakeCpuRam load) : IHardwareErrorSource
    {
        public int CountSince(DateTimeOffset since) => load.Running ? 0 : 1;
    }

    // O registro de eventos do Windows chegou a levar ~5 s dentro do programa: as leituras não podem esperar por ele.
    [Fact]
    public async Task SlowHardwareErrorLog_DoesNotHoldReadings()
    {
        using var release = new ManualResetEventSlim();
        var runner = new TestRunner(cpuRam, gpu, new BlockingErrors(release), time);
        var run = Start(runner, Profile());
        // 7 leituras: preparação, carga e resfriamento. Só na última (carga já desligada) o teste espera a resposta.
        for (var i = 0; i < 7; i++)
        {
            runner.Feed(Snap());
            await WaitIdle(runner, run);
            Assert.Equal(0, runner.Pending);
            time.Advance(TimeSpan.FromSeconds(1));
        }
        release.Set();
        await Drive(runner, run);
    }

    private sealed class BlockingErrors(ManualResetEventSlim release) : IHardwareErrorSource
    {
        public int CountSince(DateTimeOffset since)
        {
            release.Wait(TimeSpan.FromSeconds(10));
            return 0;
        }
    }

    [Fact]
    public async Task CpuCalculationErrors_Abort()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile()), i => { if (i == 3) cpuRam.CpuErrors = 1; return Snap(); });
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Equal("1 erro de cálculo na CPU: o processador está instável.", result.Reason);
        Assert.Equal(1, result.CpuErrors);
    }

    [Fact]
    public async Task CpuLimit_FromTjMax()
    {
        var runner = Runner();
        var result = await Drive(runner, Start(runner, Profile()), _ => new SensorSnapshot(time.GetUtcNow(),
        [
            ThermalLimitsTests.R("c1", "CPU", SensorKind.Temperature, "CPU Core #1", 40),
            ThermalLimitsTests.R("c2", "CPU", SensorKind.Temperature, "CPU Core #1 Distance to TjMax", 62),
        ]));
        Assert.Equal(102, result.CpuTjMax);
        Assert.Equal(87, result.Limits.CpuC);
    }

    // Perfil longo o bastante para Parar no meio do "Testando".
    private static TestProfile LongProfile() =>
        new("t", "Teste", "teste", new TestLoads(true, false, false), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(2));

    private async Task FeedSome(TestRunner runner, Task run, int count)
    {
        for (var i = 0; i < count && !run.IsCompleted; i++)
        {
            runner.Feed(Snap());
            await WaitIdle(runner, run);
            time.Advance(TimeSpan.FromSeconds(1));
        }
    }

    [Fact]
    public async Task Parar_ConfereOsErrosDeHardwareUmaUltimaVez()
    {
        var runner = Runner();
        using var cts = new CancellationTokenSource();
        var run = Start(runner, LongProfile(), ct: cts.Token);
        await FeedSome(runner, run, 3); // menos de 5 leituras: nenhuma consulta feita ainda
        errors.Count = 1; // erro nos últimos segundos
        cts.Cancel();
        var result = await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(TestOutcome.Interrompido, result.Outcome);
        Assert.Equal(1, result.HardwareErrors);
        Assert.False(cpuRam.Running);
    }

    // Fechar a janela da GPU agora conta como Parar: também passa pela última conferência dos erros de hardware.
    [Fact]
    public async Task FecharAJanelaDaGpu_ConfereOsErrosDeHardwareUmaUltimaVez()
    {
        var runner = Runner();
        var run = Start(runner, LongProfile() with { Loads = new TestLoads(false, false, true) });
        await FeedSome(runner, run, 3); // menos de 5 leituras: nenhuma consulta feita ainda
        errors.Count = 1; // erro nos últimos segundos
        gpu.ClosedByUser = true;
        var result = await Drive(runner, run, max: 3);
        Assert.Equal(TestOutcome.Abortado, result.Outcome);
        Assert.Equal(SafetyGuard.GpuWindowClosedMessage, result.Reason);
        Assert.Equal(1, result.HardwareErrors);
        Assert.False(gpu.Running);
    }

    [Fact]
    public async Task Parar_EsperaAConsultaQueJaEstavaRodando()
    {
        var slow = new SlowErrors();
        var runner = new TestRunner(cpuRam, gpu, slow, time);
        using var cts = new CancellationTokenSource();
        var run = Start(runner, LongProfile(), ct: cts.Token);
        await FeedSome(runner, run, 6); // a 5ª leitura com carga dispara a consulta, que fica presa
        Assert.True(slow.Asked.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        cts.Cancel();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.False(run.IsCompleted); // esperando a consulta (o relógio falso não andou)
        slow.Count = 2;
        slow.Gate.Set();
        var result = await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(2, result.HardwareErrors);
        Assert.False(cpuRam.Running);
    }

    [Fact]
    public async Task Parar_ConsultaQueNaoResponde_EsperaSo2s()
    {
        var slow = new SlowErrors();
        var runner = new TestRunner(cpuRam, gpu, slow, time);
        using var cts = new CancellationTokenSource();
        var run = Start(runner, LongProfile(), ct: cts.Token);
        try
        {
            await FeedSome(runner, run, 2);
            cts.Cancel();
            Assert.True(slow.Asked.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            Assert.False(cpuRam.Running); // a carga já desligou enquanto espera
            for (var i = 0; i < 100 && !run.IsCompleted; i++)
            {
                await Task.Delay(5, TestContext.Current.CancellationToken);
                time.Advance(TimeSpan.FromMilliseconds(500));
            }
            var result = await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(TestOutcome.Interrompido, result.Outcome);
            Assert.Equal(0, result.HardwareErrors);
        }
        finally
        {
            slow.Gate.Set();
        }
    }
}
