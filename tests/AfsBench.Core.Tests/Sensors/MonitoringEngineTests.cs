using AfsBench.Core.Sensors;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.Core.Tests.Sensors;

public class RingBufferTests
{
    [Fact]
    public void RingBuffer_OverCapacity_KeepsNewestInOrder()
    {
        var b = new RingBuffer<int>(3);
        foreach (var i in new[] { 1, 2, 3, 4, 5 }) b.Add(i);
        Assert.Equal([3, 4, 5], b.ToList());
        Assert.Equal(3, b.Count);
    }

    [Fact]
    public void RingBuffer_UnderCapacity_KeepsAll()
    {
        var b = new RingBuffer<int>(3);
        b.Add(7);
        Assert.Equal([7], b.ToList());
    }
}

public class MonitoringEngineTests
{
    private sealed class FakeProvider : ISensorProvider
    {
        public Queue<Func<IReadOnlyList<SensorReading>>> Responses { get; } = new();
        public IReadOnlyList<SensorReading> Poll() =>
            Responses.Count > 0 ? Responses.Dequeue()() : [Reading(50)];
        public void Dispose() { }
    }

    private static SensorReading Reading(double? value) =>
        new("cpu/temp", "/amdcpu/0", "AMD Ryzen 5 5500", "CPU", SensorKind.Temperature, "Tctl/Tdie", value, "°C");

    private readonly FakeTimeProvider time = new();
    private readonly FakeProvider provider = new();
    private readonly List<SensorSnapshot> received = [];

    private MonitoringEngine CreateEngine()
    {
        var engine = new MonitoringEngine(provider, NullLogger<MonitoringEngine>.Instance, time);
        engine.SnapshotReady += s => { lock (received) received.Add(s); };
        return engine;
    }

    private int ReceivedCount { get { lock (received) return received.Count; } }

    private async Task AdvanceSecondsAsync(int seconds, Func<int> expectedCountAfterEach)
    {
        for (var i = 0; i < seconds; i++)
        {
            var target = expectedCountAfterEach();
            time.Advance(TimeSpan.FromSeconds(1));
            await WaitUntil(() => ReceivedCount >= target);
        }
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20); // folga para PC ocupado: só espera o necessário
        while (!condition() && DateTime.UtcNow < deadline)
            await Task.Delay(5, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Engine_SetInterval_ChangesPaceWhileRunning()
    {
        await using var engine = CreateEngine();
        engine.SetInterval(TimeSpan.FromSeconds(3)); // antes de começar: sem efeito
        Assert.Equal(TimeSpan.Zero, engine.Interval);
        engine.Start(TimeSpan.FromSeconds(1));
        engine.SetInterval(TimeSpan.FromSeconds(3));
        Assert.Equal(TimeSpan.FromSeconds(3), engine.Interval);
        engine.SetInterval(TimeSpan.Zero); // inválido: ignorado
        Assert.Equal(TimeSpan.FromSeconds(3), engine.Interval);
    }

    [Fact]
    public async Task Engine_PublishesSnapshotEachTick()
    {
        await using var engine = CreateEngine();
        engine.Start(TimeSpan.FromSeconds(1));
        var n = 0;
        await AdvanceSecondsAsync(3, () => ++n);
        Assert.Equal(3, ReceivedCount);
        Assert.NotNull(engine.Latest);
    }

    [Fact]
    public async Task Engine_ProviderThrows_KeepsRunning()
    {
        provider.Responses.Enqueue(() => [Reading(40)]);
        provider.Responses.Enqueue(() => throw new InvalidOperationException("driver reiniciando"));
        provider.Responses.Enqueue(() => [Reading(41)]);
        await using var engine = CreateEngine();
        engine.Start(TimeSpan.FromSeconds(1));

        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => ReceivedCount >= 1);
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => engine.ConsecutiveFailures >= 1);
        Assert.Equal(1, engine.ConsecutiveFailures);
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => ReceivedCount >= 2);

        Assert.Equal(2, ReceivedCount);
        Assert.Equal(0, engine.ConsecutiveFailures);
    }

    [Fact]
    public async Task Engine_ProviderThrows_RaisesPollFailed()
    {
        provider.Responses.Enqueue(() => throw new InvalidOperationException("driver reiniciando"));
        await using var engine = CreateEngine();
        var failures = 0;
        engine.PollFailed += n => Interlocked.Exchange(ref failures, n);
        engine.Start(TimeSpan.FromSeconds(1));
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => Volatile.Read(ref failures) == 1);
        Assert.Equal(1, failures);
    }

    [Fact]
    public async Task Engine_NullValue_IsPublishedAsNull()
    {
        provider.Responses.Enqueue(() => [Reading(null)]);
        await using var engine = CreateEngine();
        engine.Start(TimeSpan.FromSeconds(1));
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => ReceivedCount >= 1);
        Assert.Null(received[0].Readings[0].Value);
    }

    [Fact]
    public async Task Engine_StopAsync_StopsTicking()
    {
        await using var engine = CreateEngine();
        engine.Start(TimeSpan.FromSeconds(1));
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => ReceivedCount >= 1);
        await engine.StopAsync();
        var before = ReceivedCount;

        for (var i = 0; i < 5; i++) time.Advance(TimeSpan.FromSeconds(1));
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(before, ReceivedCount);
    }

    [Fact]
    public async Task Engine_KeepsBoundedHistory()
    {
        await using var engine = CreateEngine();
        engine.Start(TimeSpan.FromSeconds(1));
        var n = 0;
        await AdvanceSecondsAsync(3, () => ++n);
        Assert.Equal(3, engine.History.Count);
        Assert.Equal(MonitoringEngine.HistoryCapacity, 600);
    }

    // A interface chama StopAsync de forma bloqueante ao fechar a janela. Se o motor tentar voltar
    // para a thread da interface (que está bloqueada esperando), o programa nunca fecha.
    [Fact]
    public void Engine_StopAsync_BlockingFromUiThread_DoesNotDeadlock()
    {
        var engine = CreateEngine();
        engine.Start(TimeSpan.FromSeconds(1));
        var stopped = false;

        var ui = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new NeverPumpedContext());
            stopped = engine.StopAsync().Wait(TimeSpan.FromSeconds(3));
        });
        ui.Start();
        ui.Join();

        Assert.True(stopped);
    }

    // Igual a uma thread de interface ocupada: aceita trabalho mas nunca o executa.
    private sealed class NeverPumpedContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) { }
    }
}
