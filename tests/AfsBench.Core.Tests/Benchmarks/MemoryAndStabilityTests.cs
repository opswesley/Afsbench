using AfsBench.Core.Benchmarks;
using AfsBench.Core.Benchmarks.Engines;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using AfsBench.Core.Tests.Testing;
using Microsoft.Extensions.Time.Testing;
using TestResult = AfsBench.Core.Testing.TestResult;

namespace AfsBench.Core.Tests.Benchmarks;

public sealed class StabilityMilestonesTests
{
    [Fact]
    public void Level_42min_Estavel() => Assert.Equal((30, "estável"), StabilityMilestones.Level(TimeSpan.FromMinutes(42)));

    [Fact]
    public void Level_5min_PoucoTempo() => Assert.Equal((0, "pouco tempo"), StabilityMilestones.Level(TimeSpan.FromMinutes(5)));

    [Theory]
    [InlineData(10, 10, "o básico passou")]
    [InlineData(29.9, 10, "o básico passou")]
    [InlineData(30, 30, "estável")]
    [InlineData(60, 60, "peça usada confirmada")]
    [InlineData(500, 60, "peça usada confirmada")]
    [InlineData(0, 0, "pouco tempo")]
    public void Level_Marcos(double minutes, int reached, string label) =>
        Assert.Equal((reached, label), StabilityMilestones.Level(TimeSpan.FromMinutes(minutes)));

    [Fact]
    public void Level_TempoNegativo_PoucoTempo() => Assert.Equal((0, "pouco tempo"), StabilityMilestones.Level(TimeSpan.FromMinutes(-3)));

    [Fact]
    public void Marcos_E_Nota()
    {
        Assert.Equal([10, 30, 60], StabilityMilestones.Marks);
        Assert.Equal("30 minutos sem nenhum problema = peça estável. Para peça usada, vale deixar 1 hora.", StabilityMilestones.Note);
        Assert.DoesNotContain("—", StabilityMilestones.Note);
    }
}

public sealed class MemoryBenchmarkTests
{
    [Fact]
    public void Catalog_TemBandaELatencia()
    {
        Assert.Contains(BenchmarkCatalog.RamBandwidth, BenchmarkCatalog.All);
        Assert.Contains(BenchmarkCatalog.RamLatency, BenchmarkCatalog.All);
        Assert.Equal(("ram-banda-v1", "Memória: banda", "GB/s", BenchmarkPart.Memoria),
            (BenchmarkCatalog.RamBandwidth.Id, BenchmarkCatalog.RamBandwidth.Name, BenchmarkCatalog.RamBandwidth.Unit, BenchmarkCatalog.RamBandwidth.Part));
        Assert.Equal(("ram-latencia-v1", "Memória: latência", "ns", BenchmarkPart.Memoria),
            (BenchmarkCatalog.RamLatency.Id, BenchmarkCatalog.RamLatency.Name, BenchmarkCatalog.RamLatency.Unit, BenchmarkCatalog.RamLatency.Part));
        Assert.Same(BenchmarkCatalog.RamLatency, BenchmarkCatalog.Find("ram-latencia-v1"));
    }

    [Fact]
    public void Latencia_MenorEMelhor()
    {
        Assert.True(BenchmarkCatalog.RamLatency.LowerIsBetter);
        Assert.False(BenchmarkCatalog.RamBandwidth.LowerIsBetter);

        // 80 ns antes, 70 ns agora: caiu o tempo, então melhorou.
        var before = Result(BenchmarkCatalog.RamLatency, 80, new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero));
        var now = Result(BenchmarkCatalog.RamLatency, 70, new DateTimeOffset(2026, 11, 2, 10, 0, 0, TimeSpan.Zero));
        Assert.Equal(BenchmarkChange.Melhor, BenchmarkComparison.Of(now, [before, now])!.Change);
    }

    [Fact]
    public void Memoria_NaoPrecisaDeSensor_NemEsquentaPeca()
    {
        Assert.False(BenchmarkCatalog.RamBandwidth.NeedsSensors);
        Assert.False(BenchmarkCatalog.RamLatency.HeatsCpu);
        Assert.True(BenchmarkCatalog.CpuMulti.NeedsSensors);
        Assert.True(BenchmarkCatalog.GpuScene.NeedsSensors);
        Assert.False(BenchmarkCatalog.Disk.NeedsSensors);
    }

    [Fact]
    public void Banda_NotaELeitura_ComOsTresNumeros()
    {
        using var engine = MemorySpeedEngine.Bandwidth(_ => (40.5, 30.2, 55.1));
        Assert.Null(engine.Prepare(CancellationToken.None));
        var pass = engine.RunPass(TimeSpan.FromSeconds(2), CancellationToken.None);
        Assert.Equal(40.5, pass.Score);
        Assert.Equal(40.5, pass.Details![MemorySpeedEngine.ReadKey]);
        Assert.Equal(30.2, pass.Details[MemorySpeedEngine.WriteKey]);
        Assert.Equal(55.1, pass.Details[MemorySpeedEngine.CopyKey]);
    }

    [Fact]
    public void Latencia_NotaEmNs()
    {
        using var engine = MemorySpeedEngine.Latency(_ => 78.4);
        Assert.Equal(78.4, engine.RunPass(TimeSpan.FromSeconds(2), CancellationToken.None).Score);
    }

    [Fact]
    public void MedicaoImpossivel_ViraErro()
    {
        using var engine = MemorySpeedEngine.Latency(_ => double.NaN);
        Assert.Throws<BenchmarkUnavailableException>(() => engine.RunPass(TimeSpan.Zero, CancellationToken.None));
    }

    [Fact]
    public async Task Banda_PeloRunner_SemLeituraDeSensor_Conclui()
    {
        var values = new Queue<double>([10, 41, 40, 42]); // aquecimento + 3 passadas
        var engine = MemorySpeedEngine.Bandwidth(_ => (values.Dequeue(), 1, 2));
        var r = await new BenchmarkRunner(new FakeTimeProvider()).RunAsync(BenchmarkCatalog.RamBandwidth, engine, new GuardLimits(87, 83),
            ("Xeon", null), CancellationToken.None);
        Assert.Equal("Concluido", r.Outcome);
        Assert.Equal(41, r.Score);
        Assert.Equal("ram-banda-v1", r.TestId);
    }

    internal static BenchmarkResult Result(BenchmarkDefinition def, double score, DateTimeOffset at) =>
        new($"{at:yyyyMMddHHmmss}_{def.Id}", def.Id, def.Name, def.Config, at, at, "Concluido", null, [score, score, score], score, 0,
            null, null, null, null, null);
}

public sealed class StabilityTests
{
    private readonly FakeCpuRam cpuRam = new();
    private readonly FakeGpu gpu = new();
    private readonly FakeErrors errors = new();
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 11, 13, 20, 0, 0, TimeSpan.Zero));

    private static readonly DateTimeOffset Start = new(2026, 11, 13, 20, 0, 0, TimeSpan.Zero);
    private int minute;

    /// <summary>
    /// Leitura com a hora "do sensor" andando 1 min por vez, enquanto o relógio falso anda só 1 s (o teste para
    /// se ficar 4 s sem leitura). Assim dá para simular 43 minutos sem esperar.
    /// </summary>
    private SensorSnapshot Snap(double? cpuTemp = 60, double? gpuTemp = 55) => new(Start.AddMinutes(minute++),
    [
        ThermalLimitsTests.R("c", "CPU", SensorKind.Temperature, "CPU Package", cpuTemp),
        ThermalLimitsTests.R("g", "GPU", SensorKind.Temperature, "GPU Core", gpuTemp),
    ]);

    private static async Task WaitIdle(TestRunner runner, Task run)
    {
        for (var i = 0; i < 200 && runner.Pending > 0 && !run.IsCompleted; i++)
            await Task.Delay(2, TestContext.Current.CancellationToken);
    }

    /// <summary>Entrega leituras: o Open não tem fim, então quem para é o teste (ou a guarda).</summary>
    private async Task Feed(TestRunner runner, Task run, int count, Func<int, SensorSnapshot>? snap = null)
    {
        for (var i = 0; i < count && !run.IsCompleted; i++)
        {
            runner.Feed(snap?.Invoke(i) ?? Snap());
            await WaitIdle(runner, run);
            time.Advance(TimeSpan.FromSeconds(1));
        }
    }

    [Fact]
    public void Estabilidade_Catalogo()
    {
        Assert.True(BenchmarkCatalog.CpuStability.Open);
        Assert.True(BenchmarkCatalog.GpuStability.Open);
        Assert.False(BenchmarkCatalog.RamStability.Open);
        Assert.Equal(BenchmarkPart.Memoria, BenchmarkCatalog.RamStability.Part);
        Assert.Equal(TimeSpan.FromMinutes(12), BenchmarkCatalog.RamStability.Estimated);
        Assert.DoesNotContain(BenchmarkCatalog.CpuStability, BenchmarkCatalog.All); // não é teste de nota
        Assert.Equal([BenchmarkCatalog.CpuStability, BenchmarkCatalog.RamStability, BenchmarkCatalog.GpuStability], BenchmarkCatalog.Stability);
        Assert.Same(BenchmarkCatalog.GpuStability, BenchmarkCatalog.Find("gpu-estabilidade-v1"));
        Assert.True(BenchmarkCatalog.IsStability("ram-estabilidade-v1"));
        Assert.False(BenchmarkCatalog.IsStability("cpu-render-multi-v1"));
        Assert.All(BenchmarkCatalog.All.Concat(BenchmarkCatalog.Stability), d => Assert.DoesNotContain("—", d.Name + d.Config + d.Description));
    }

    [Fact]
    public void Perfil_UsaOMotorDosTestesDeEstresse_SemLimite()
    {
        var cpu = StabilityRunner.ProfileFor(BenchmarkCatalog.CpuStability);
        Assert.True(cpu.Open);
        Assert.Equal(TestProfiles.Get("extremo-cpu").Loads, cpu.Loads);
        Assert.Equal(CpuMode.Extremo, cpu.CpuMode);
        var g = StabilityRunner.ProfileFor(BenchmarkCatalog.GpuStability);
        Assert.Equal(TestProfiles.Get("extremo-gpu").Loads, g.Loads);
        Assert.Equal(GpuIntensity.Extrema, g.Intensity);
        Assert.Throws<ArgumentException>(() => StabilityRunner.ProfileFor(BenchmarkCatalog.RamStability));
    }

    [Fact]
    public async Task Open_SoParaNoParar_EGravaMinutosSemProblema()
    {
        var runner = new TestRunner(cpuRam, gpu, errors, time);
        var stability = new StabilityRunner(runner);
        var seen = new List<StabilityProgress>();
        stability.Progress += p => { lock (seen) seen.Add(p); };
        using var cts = new CancellationTokenSource();
        var run = stability.RunAsync(BenchmarkCatalog.CpuStability, new RunOptions(), ("Xeon", null), cts.Token);

        // 43 leituras com 1 min entre elas (0 a 42 min): bem mais que qualquer perfil fixo, e o teste segue rodando.
        await Feed(runner, run, 43, i => Snap(cpuTemp: 60 + i % 5));
        Assert.False(run.IsCompleted);
        Assert.True(cpuRam.Running);
        Assert.Equal(CpuMode.Extremo, cpuRam.Mode);

        cts.Cancel();
        runner.Feed(Snap());
        var r = await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.False(cpuRam.Running);
        Assert.Equal("Concluido", r.Outcome);
        Assert.Null(r.Reason);
        Assert.Equal("cpu-estabilidade-v1", r.TestId);
        Assert.Equal(42, r.Score!.Value, 1);
        Assert.Equal(64, r.CpuMaxC);
        Assert.Equal(0, r.Details![StabilityRunner.ErrorsKey]);
        Assert.Equal("42 min sem problema", StabilityMilestones.Summary(r));
        Assert.Equal("Xeon", r.Cpu);
        lock (seen)
        {
            Assert.Contains(seen, p => p.Reached == 30 && p.Label == "estável");
            Assert.Equal(TimeSpan.FromMinutes(42), seen[^1].Elapsed);
        }
    }

    [Fact]
    public async Task Open_GuardaParaPorTemperatura_GravaOMotivo()
    {
        var runner = new TestRunner(cpuRam, gpu, errors, time);
        var run = new StabilityRunner(runner).RunAsync(BenchmarkCatalog.CpuStability, new RunOptions(), (null, null), CancellationToken.None);

        await Feed(runner, run, 30, i => Snap(cpuTemp: i < 12 ? 60 : 95));
        var r = await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.False(cpuRam.Running);
        Assert.Equal("Abortado", r.Outcome);
        Assert.Equal("CPU chegou a 95 °C (limite 85 °C).", r.Reason);
        Assert.Null(r.Score); // parou com problema: não é "N min sem problema"
        Assert.Equal(12, r.Details![StabilityRunner.MinutesKey], 1);
        Assert.Equal("Parou aos 12 min: CPU chegou a 95 °C (limite 85 °C).", StabilityMilestones.Summary(r));
    }

    [Fact]
    public async Task Open_ErroDeCalculo_ParaEGravaOsErros()
    {
        var runner = new TestRunner(cpuRam, gpu, errors, time);
        var run = new StabilityRunner(runner).RunAsync(BenchmarkCatalog.CpuStability, new RunOptions(), (null, null), CancellationToken.None);
        await Feed(runner, run, 3);
        cpuRam.CpuErrors = 2;
        await Feed(runner, run, 3);
        var r = await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("Abortado", r.Outcome);
        Assert.Equal(2, r.Details![StabilityRunner.ErrorsKey]);
        Assert.Equal(2, r.Details[StabilityRunner.CpuErrorsKey]);
    }

    [Fact]
    public void ParadoPorVoce_ComErroDeHardwareAtrasado_NaoContaComoSemProblema()
    {
        var at = time.GetUtcNow();
        var test = new TestResult(StabilityRunner.ProfileFor(BenchmarkCatalog.CpuStability), TestOutcome.Interrompido, "Teste parado pelo usuário.",
            at, at.AddMinutes(20), new SessionStats(), 0, 1, null, new GuardLimits(85, 83)) { LoadTime = TimeSpan.FromMinutes(20) };
        var r = StabilityRunner.FromTest(BenchmarkCatalog.CpuStability, test, (null, null));
        Assert.Equal("Abortado", r.Outcome);
        Assert.Null(r.Score);
        Assert.Equal(1, r.Details![StabilityRunner.ErrorsKey]);
    }

    [Fact]
    public async Task SoAceitaEstabilidadeSemLimite()
    {
        var runner = new TestRunner(cpuRam, gpu, errors, time);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new StabilityRunner(runner).RunAsync(BenchmarkCatalog.CpuMulti, new RunOptions(), (null, null), CancellationToken.None));
    }

    [Fact]
    public async Task DuasEstabilidades_AoMesmoTempo_ASegundaERecusada()
    {
        var runner = new TestRunner(cpuRam, gpu, errors, time);
        var stability = new StabilityRunner(runner);
        using var cts = new CancellationTokenSource();
        var first = stability.RunAsync(BenchmarkCatalog.CpuStability, new RunOptions(), (null, null), cts.Token);
        Assert.True(stability.IsRunning);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            stability.RunAsync(BenchmarkCatalog.GpuStability, new RunOptions(), (null, null), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new StabilityRunner(runner).RunAsync(BenchmarkCatalog.GpuStability, new RunOptions(), (null, null), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            stability.RunMemoryAsync((_, _, _) => throw new InvalidOperationException("não deveria rodar"), null, (null, null), CancellationToken.None));

        cts.Cancel();
        await first.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(stability.IsRunning);
    }

    [Fact]
    public async Task BenchmarkRunner_RecusaDefinicaoSemLimite() =>
        await Assert.ThrowsAsync<ArgumentException>(() => new BenchmarkRunner(new FakeTimeProvider())
            .RunAsync(BenchmarkCatalog.CpuStability, MemorySpeedEngine.Latency(_ => 1), new GuardLimits(87, 83), (null, null), CancellationToken.None));

    [Fact]
    public async Task Open_PerdeALeituraDosSensores_Para()
    {
        var runner = new TestRunner(cpuRam, gpu, errors, time);
        var run = new StabilityRunner(runner).RunAsync(BenchmarkCatalog.CpuStability, new RunOptions(), (null, null), CancellationToken.None);
        await Feed(runner, run, 5);
        Assert.False(run.IsCompleted);
        time.Advance(TestRunner.SensorTimeout + TimeSpan.FromSeconds(1)); // sem nenhuma leitura nova
        var r = await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.False(cpuRam.Running);
        Assert.Equal("Abortado", r.Outcome);
        Assert.Equal("As leituras dos sensores pararam. Teste parado por segurança.", r.Reason);
        Assert.Null(r.Score);
        Assert.Equal(4, r.Details![StabilityRunner.MinutesKey], 1);
    }

    [Fact]
    public async Task ParadoNaPreparacao_ViraInterrompidoSemNota()
    {
        var runner = new TestRunner(cpuRam, gpu, errors, time);
        using var cts = new CancellationTokenSource();
        var run = new StabilityRunner(runner).RunAsync(BenchmarkCatalog.CpuStability, new RunOptions(), (null, null), cts.Token);
        cts.Cancel(); // antes da primeira leitura: a carga nem ligou
        var r = await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Null(cpuRam.Started);
        Assert.Equal("Interrompido", r.Outcome);
        Assert.Null(r.Score);
        Assert.Equal("Parado por você antes de começar.", r.Reason);
        Assert.NotEqual("0 min sem problema", StabilityMilestones.Summary(r));
    }

    [Fact]
    public async Task Memoria_ChamaOTesteCompleto_EGravaOResultado()
    {
        int? askedPasses = null;
        MemoryCheckRecord? saved = null;
        var r = await new StabilityRunner(new TestRunner(cpuRam, gpu, errors, time), time).RunMemoryAsync(
            (passes, _, _) =>
            {
                askedPasses = passes;
                time.Advance(TimeSpan.FromMinutes(12));
                return Task.FromResult(new MemoryCheckResult(8L << 30, passes, passes, 0, [], false, TimeSpan.FromMinutes(12)));
            }, null, ("Xeon", null), CancellationToken.None, rec => saved = rec);

        Assert.Equal(StabilityRunner.MemoryPasses, askedPasses);
        Assert.Equal("Concluido", r.Outcome);
        Assert.Equal("ram-estabilidade-v1", r.TestId);
        Assert.Equal(12, r.Score);
        Assert.Equal(0, r.Details![StabilityRunner.ErrorsKey]);
        Assert.Equal(3, r.Details[StabilityRunner.PassesKey]);
        Assert.Equal("Nenhum erro em 3 passadas (12 min)", StabilityMilestones.Summary(r));
        Assert.Equal(new MemoryCheckRecord(time.GetUtcNow(), 3, 0, 8L << 30, TimeSpan.FromMinutes(12)), saved);
    }

    [Fact]
    public void Memoria_ComErros_ViraAbortadoComOsErros()
    {
        var at = time.GetUtcNow();
        var r = StabilityRunner.FromMemory(new MemoryCheckResult(8L << 30, 3, 3, 5, [], false, TimeSpan.FromMinutes(12)), at, at.AddMinutes(12), (null, null));
        Assert.Equal("Abortado", r.Outcome);
        Assert.Null(r.Score);
        Assert.Equal(5, r.Details![StabilityRunner.ErrorsKey]);
        Assert.Equal("5 erros de memória: a memória tem defeito ou está instável", StabilityMilestones.Summary(r));
    }

    [Fact]
    public void Memoria_Parada_ViraInterrompido_SemPoucaMemoria_ViraErro()
    {
        var at = time.GetUtcNow();
        var stopped = StabilityRunner.FromMemory(new MemoryCheckResult(8L << 30, 1, 3, 0, [], true, TimeSpan.FromMinutes(4)), at, at.AddMinutes(4), (null, null));
        Assert.Equal("Interrompido", stopped.Outcome);
        Assert.Null(stopped.Score);
        var empty = StabilityRunner.FromMemory(new MemoryCheckResult(0, 0, 3, 0, [], false, TimeSpan.Zero), at, at, (null, null));
        Assert.Equal("Erro", empty.Outcome);
        Assert.Equal("Pouca memória livre para o teste.", empty.Reason);
    }

    [Fact]
    public void Estabilidade_NaoComparaComAVezAnterior()
    {
        var a = MemoryBenchmarkTests.Result(BenchmarkCatalog.CpuStability, 10, time.GetUtcNow());
        var b = MemoryBenchmarkTests.Result(BenchmarkCatalog.CpuStability, 60, time.GetUtcNow().AddDays(1));
        Assert.Null(BenchmarkComparison.Of(b, [a, b]));
    }
}

public sealed class BenchmarkHistoryCompatTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "afsbench-hist-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, true);
    }

    [Fact]
    public void ArquivoAntigo_ContinuaAbrindo_EEstabilidadeVaiEVolta()
    {
        var store = new BenchmarkStore(new AppPaths(root));
        Directory.CreateDirectory(store.Directory);
        // Formato salvo pelas versões anteriores (sem nenhum campo novo).
        File.WriteAllText(Path.Combine(store.Directory, "2026-11-16_101010_cpu-render-multi-v1.json"), """
            {
              "Id": "2026-11-16_101010_cpu-render-multi-v1",
              "TestId": "cpu-render-multi-v1",
              "Name": "Processador: todos os núcleos",
              "Config": "Render 960x540, todas as threads",
              "StartedAt": "2026-11-16T10:10:10-03:00",
              "EndedAt": "2026-11-16T10:12:00-03:00",
              "Outcome": "Concluido",
              "Reason": null,
              "Passes": [400, 410, 405],
              "Score": 405,
              "VariationPct": 2.4,
              "CpuMaxC": 70,
              "GpuMaxC": null,
              "Details": null,
              "Cpu": "Xeon",
              "Gpu": null
            }
            """);
        var at = new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
        var test = new TestResult(StabilityRunner.ProfileFor(BenchmarkCatalog.CpuStability), TestOutcome.Interrompido, "Teste parado pelo usuário.",
            at, at.AddMinutes(42), new SessionStats(), 0, 0, null, new GuardLimits(85, 83)) { LoadTime = TimeSpan.FromMinutes(42) };
        store.Save(StabilityRunner.FromTest(BenchmarkCatalog.CpuStability, test, ("Xeon", null)));

        var all = store.LoadAll();
        Assert.Equal(2, all.Count);
        Assert.Equal(405, all.Single(r => r.TestId == "cpu-render-multi-v1").Score);
        var s = all.Single(r => r.TestId == "cpu-estabilidade-v1");
        Assert.Equal("42 min sem problema", StabilityMilestones.Summary(s));
        Assert.Equal(42, s.Details![StabilityRunner.MinutesKey]);
    }
}

/// <summary>Fechar a janela do teste de GPU durante a Estabilidade conta como Parar (não como problema da placa).</summary>
public sealed class StabilityGpuWindowTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 13, 20, 0, 0, TimeSpan.Zero);

    private static TestResult Result(TestOutcome outcome, string? reason, int hwErrors = 0, double loadMinutes = 18) =>
        new(StabilityRunner.ProfileFor(BenchmarkCatalog.GpuStability), outcome, reason, T0, T0.AddMinutes(loadMinutes),
            new SessionStats(), 0, hwErrors, null, new GuardLimits(87, 83)) { LoadTime = TimeSpan.FromMinutes(loadMinutes) };

    [Fact]
    public void FecharAJanela_SemErro_ContaComoParar()
    {
        var r = StabilityRunner.FromTest(BenchmarkCatalog.GpuStability, Result(TestOutcome.Abortado, SafetyGuard.GpuWindowClosedMessage), (null, "RTX 5060"));
        Assert.Equal("Concluido", r.Outcome);
        Assert.Equal(18, r.Score);
        Assert.Equal("18 min sem problema", StabilityMilestones.Summary(r));
    }

    [Fact]
    public void FecharAJanela_ComErro_ContinuaComProblema()
    {
        var r = StabilityRunner.FromTest(BenchmarkCatalog.GpuStability, Result(TestOutcome.Abortado, SafetyGuard.GpuWindowClosedMessage, hwErrors: 1), (null, null));
        Assert.Equal("Abortado", r.Outcome);
        Assert.Null(r.Score);
    }

    [Fact]
    public void OutraParadaDaGuarda_ContinuaAbortada()
    {
        var r = StabilityRunner.FromTest(BenchmarkCatalog.GpuStability, Result(TestOutcome.Abortado, "GPU chegou a 90 °C (limite 83 °C)."), (null, null));
        Assert.Equal("Abortado", r.Outcome);
        Assert.Equal("Parou aos 18 min: GPU chegou a 90 °C (limite 83 °C).", StabilityMilestones.Summary(r));
    }
}
