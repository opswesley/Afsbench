using AfsBench.Core.Sensors;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.Core.Tests.Sensors;

public class MonitoringEngineHandlerTests
{
    private sealed class OneReading : ISensorProvider
    {
        public IReadOnlyList<SensorReading> Poll() =>
            [new("cpu/temp", "/amdcpu/0", "CPU teste", "CPU", SensorKind.Temperature, "Tctl/Tdie", 50, "°C")];
        public void Dispose() { }
    }

    // Uma tela com erro ao receber a leitura não pode matar o laço dos sensores (o resto congelaria).
    [Fact]
    public async Task HandlerThrows_LoopKeepsRunning_AndOtherHandlersStillReceive()
    {
        var time = new FakeTimeProvider();
        await using var engine = new MonitoringEngine(new OneReading(), NullLogger<MonitoringEngine>.Instance, time);
        var count = 0;
        engine.SnapshotReady += _ => throw new InvalidOperationException("tela quebrada");
        engine.SnapshotReady += _ => Interlocked.Increment(ref count);
        engine.Start(TimeSpan.FromSeconds(1));

        for (var i = 1; i <= 3; i++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (Volatile.Read(ref count) < i && DateTime.UtcNow < deadline)
                await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        Assert.Equal(3, Volatile.Read(ref count));
    }
}
