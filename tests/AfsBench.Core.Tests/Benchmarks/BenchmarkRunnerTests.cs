using AfsBench.Core.Benchmarks;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.Core.Tests.Benchmarks;

public sealed class BenchmarkRunnerTests
{
    private static readonly GuardLimits Limits = new(87, 83);
    private static readonly BenchmarkDefinition Test = BenchmarkCatalog.CpuMulti with { Warmup = TimeSpan.FromMilliseconds(1), Pass = TimeSpan.FromMilliseconds(1) };

    private static SensorSnapshot Temps(double cpu, double gpu = 50) => new(DateTimeOffset.Now,
    [
        new SensorReading("c", "cpu", "CPU", "CPU", SensorKind.Temperature, "CPU Package", cpu, "°C"),
        new SensorReading("g", "gpu", "GPU", "GPU", SensorKind.Temperature, "GPU Core", gpu, "°C"),
    ]);

    /// <summary>Motor de mentira: devolve as notas da lista; com <see cref="Block"/>, a passada espera ser cancelada.</summary>
    private sealed class FakeEngine(params double[] scores) : IBenchmarkEngine
    {
        private int next;
        public string? PrepareError { get; init; }
        public bool Block { get; init; }
        public ManualResetEventSlim PassStarted { get; } = new();
        public bool Disposed { get; private set; }

        public string? Prepare(CancellationToken ct) => PrepareError;

        public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct)
        {
            PassStarted.Set();
            if (Block)
                ct.WaitHandle.WaitOne(TimeSpan.FromSeconds(10));
            return new BenchmarkPass(scores[Math.Min(next++, scores.Length - 1)], new Dictionary<string, double> { ["x"] = next });
        }

        public void Dispose() => Disposed = true;
    }

    [Fact]
    public async Task ThreePasses_MedianScore_VariationAndReliable()
    {
        // Aquecimento (100, não conta) e as passadas 410, 400 e 405: mediana 405, variação 10/405 = 2,5%.
        var engine = new FakeEngine(100, 410, 400, 405);
        var r = await new BenchmarkRunner(new FakeTimeProvider()).RunAsync(Test, engine, Limits, ("Xeon", "RTX"), CancellationToken.None);

        Assert.Equal("Concluido", r.Outcome);
        Assert.Equal([410, 400, 405], r.Passes);
        Assert.Equal(405, r.Score);
        Assert.Equal(2.47, r.VariationPct!.Value, 2);
        Assert.True(r.Reliable);
        Assert.True(engine.Disposed);
        Assert.Equal("Xeon", r.Cpu);
    }

    // Como no estresse: CPU já quente no começo, o benchmark nem começa (e não esquenta mais).
    [Fact]
    public async Task AlreadyHot_DoesNotStart()
    {
        var engine = new FakeEngine(400);
        var r = await new BenchmarkRunner(new FakeTimeProvider(), () => Temps(cpu: 85)).RunAsync(Test, engine, Limits, (null, null), CancellationToken.None);

        Assert.Equal("Abortado", r.Outcome);
        Assert.Contains("85", r.Reason);
        Assert.False(engine.PassStarted.IsSet);
        Assert.Null(r.Score);
    }

    [Fact]
    public async Task NoSensorReading_DoesNotStart()
    {
        var engine = new FakeEngine(400);
        var r = await new BenchmarkRunner(new FakeTimeProvider(), () => null).RunAsync(Test, engine, Limits, (null, null), CancellationToken.None);

        Assert.Equal("Abortado", r.Outcome);
        Assert.False(engine.PassStarted.IsSet);
    }

    [Fact]
    public async Task Cool_Starts()
    {
        var r = await new BenchmarkRunner(new FakeTimeProvider(), () => Temps(cpu: 45)).RunAsync(Test, new FakeEngine(100, 410, 400, 405), Limits, (null, null), CancellationToken.None);
        Assert.Equal("Concluido", r.Outcome);
    }

    [Fact]
    public async Task BigVariation_IsNotReliable()
    {
        var r = await new BenchmarkRunner(new FakeTimeProvider()).RunAsync(Test, new FakeEngine(0, 300, 400, 350), Limits, (null, null), CancellationToken.None);
        Assert.False(r.Reliable);
    }

    [Fact]
    public async Task TooHot_StopsForSafety_WithoutScore()
    {
        var runner = new BenchmarkRunner(new FakeTimeProvider());
        var engine = new FakeEngine(400) { Block = true };
        var run = runner.RunAsync(Test, engine, Limits, (null, null), CancellationToken.None);
        Assert.True(engine.PassStarted.Wait(TimeSpan.FromSeconds(5)));
        runner.Feed(Temps(cpu: 90));
        var r = await run;

        Assert.Equal("Abortado", r.Outcome);
        Assert.Contains("90", r.Reason);
        Assert.Null(r.Score);
        Assert.Equal(90, r.CpuMaxC);
    }

    [Fact]
    public async Task UserCancel_IsInterrupted()
    {
        using var cts = new CancellationTokenSource();
        var engine = new FakeEngine(400) { Block = true };
        var run = new BenchmarkRunner(new FakeTimeProvider()).RunAsync(Test, engine, Limits, (null, null), cts.Token);
        Assert.True(engine.PassStarted.Wait(TimeSpan.FromSeconds(5)));
        cts.Cancel();
        var r = await run;
        Assert.Equal("Interrompido", r.Outcome);
        Assert.Null(r.Score);
    }

    [Fact]
    public async Task NoSensorReadings_StopsTheCpuTest()
    {
        var time = new FakeTimeProvider();
        var engine = new FakeEngine(400) { Block = true };
        var run = new BenchmarkRunner(time).RunAsync(Test, engine, Limits, (null, null), CancellationToken.None);
        Assert.True(engine.PassStarted.Wait(TimeSpan.FromSeconds(5)));
        time.Advance(TimeSpan.FromSeconds(5));
        var r = await run;
        Assert.Equal("Abortado", r.Outcome);
        Assert.Contains("Sem leitura", r.Reason);
    }

    [Fact]
    public async Task EngineCantRun_IsAnErrorWithTheReason()
    {
        var r = await new BenchmarkRunner(new FakeTimeProvider()).RunAsync(Test, new FakeEngine(1) { PrepareError = "Esta placa não tem ray tracing." },
            Limits, (null, null), CancellationToken.None);
        Assert.Equal("Erro", r.Outcome);
        Assert.Equal("Esta placa não tem ray tracing.", r.Reason);
    }

    private static BenchmarkResult Result(string id, DateTimeOffset at, double? score, double variation = 1, string test = "cpu-render-multi-v1") =>
        new(id, test, "x", "y", at, at.AddMinutes(2), "Concluido", null, [], score, variation, null, null, null, null, null);

    [Theory]
    [InlineData(432, BenchmarkChange.Melhor, "+8% melhor que em 12/11")]
    [InlineData(380, BenchmarkChange.Pior, "-5% pior que em 12/11")]
    [InlineData(410, BenchmarkChange.Igual, "Igual a 12/11")]
    public void Comparison_WithThePreviousRun(double now, BenchmarkChange change, string text)
    {
        var t0 = new DateTimeOffset(2026, 11, 12, 20, 0, 0, TimeSpan.FromHours(-3));
        var history = new[] { Result("a", t0.AddDays(-1), 100), Result("b", t0, 400), Result("other", t0.AddHours(1), 999, test: "disco-v1") };
        var c = BenchmarkComparison.Of(Result("c", t0.AddDays(3), now), history)!;
        Assert.Equal(change, c.Change);
        Assert.StartsWith(text, c.Text);
    }

    [Fact]
    public void Comparison_LowerIsBetter_AndOnlySameDrive()
    {
        var t0 = DateTimeOffset.UnixEpoch;
        BenchmarkResult Load(string id, int day, double seconds, string drive) =>
            Result(id, t0.AddDays(day), seconds, test: "carregamento-v1") with { Config = "Mapa · unidade " + drive };
        // SSD: de 8 s para 6 s = melhorou 25%. O HD (20 s) não entra na comparação do SSD.
        var c = BenchmarkComparison.Of(Load("c", 3, 6, "C:"), [Load("a", 0, 8, "C:"), Load("b", 1, 20, "D:")])!;
        Assert.Equal(BenchmarkChange.Melhor, c.Change);
        Assert.Equal(25, c.ChangePct, 1);
        Assert.Null(BenchmarkComparison.Of(Load("d", 4, 21, "E:"), [Load("a", 0, 8, "C:")]));
    }

    [Fact]
    public void Comparison_NoiseFollowsTheMeasuredVariation()
    {
        // As duas execuções variaram 6% entre passadas: 5% de diferença ainda é "igual".
        var t0 = DateTimeOffset.UnixEpoch;
        var c = BenchmarkComparison.Of(Result("b", t0.AddDays(1), 420, 6), [Result("a", t0, 400, 6)])!;
        Assert.Equal(BenchmarkChange.Igual, c.Change);
        Assert.Null(BenchmarkComparison.Of(Result("a", t0, 400), []));
    }

    [Fact]
    public void Store_SavesLoads_EditsNote_Deletes()
    {
        var root = Path.Combine(Path.GetTempPath(), "afsbench-bench", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new BenchmarkStore(new AppPaths(root));
            store.Save(Result("2026-11-15_010000_cpu-render-multi-v1", DateTimeOffset.UnixEpoch, 400));
            Assert.Single(store.LoadAll());
            Assert.Equal("troquei a pasta", store.SetNote("2026-11-15_010000_cpu-render-multi-v1", "  troquei a pasta ")!.Note);
            Assert.Equal("troquei a pasta", store.LoadAll()[0].Note);
            store.Delete("2026-11-15_010000_cpu-render-multi-v1");
            Assert.Empty(store.LoadAll());
            Assert.Null(store.SetNote("..\\..\\nada", "x"));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
