using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Testing;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.Core.Tests.Testing;

public class TjMaxBoundsTests
{
    private static SensorSnapshot CoreAndDistance(double core, double distance) => ThermalLimitsTests.Snap(
        ThermalLimitsTests.R("t0", "CPU", SensorKind.Temperature, "CPU Core #1", core),
        ThermalLimitsTests.R("t9", "CPU", SensorKind.Temperature, "CPU Core #1 Distance to TjMax", distance));

    // Sensor maluco (TjMax 255) desligaria a proteção: limite viraria 240 °C.
    [Fact] public void AbsurdTjMax_IsIgnored() => Assert.Null(ThermalLimits.DetectCpuTjMax(CoreAndDistance(40, 215)));
    [Fact] public void TooLowTjMax_IsIgnored() => Assert.Null(ThermalLimits.DetectCpuTjMax(CoreAndDistance(20, 10)));
    [Fact] public void RealTjMax_IsKept() => Assert.Equal(100, ThermalLimits.DetectCpuTjMax(CoreAndDistance(45, 55)));
}

public class GpuTempByNameTests
{
    private static SensorReading Gpu(string card, string name, double? v) =>
        new(card + name, "/gpu/" + card, card, "GPU", SensorKind.Temperature, name, v, "°C");

    [Fact]
    public void TwoCards_ReadsOnlyTheTestedOne()
    {
        var s = new SensorSnapshot(DateTimeOffset.Now, [Gpu("Intel(R) UHD Graphics", "GPU Core", 90), Gpu("NVIDIA GeForce RTX 3060", "GPU Core", 60)]);
        Assert.Equal(60, SensorPicker.GpuTemp(s, "NVIDIA GeForce RTX 3060"));
    }

    // Se a leitura da placa testada some, a da outra não pode esconder isso.
    [Fact]
    public void TestedCardMissing_IsNull_EvenIfOtherCardReads()
    {
        var s = new SensorSnapshot(DateTimeOffset.Now, [Gpu("Intel(R) UHD Graphics", "GPU Core", 50), Gpu("NVIDIA GeForce RTX 3060", "GPU Core", null)]);
        Assert.Null(SensorPicker.GpuTemp(s, "NVIDIA GeForce RTX 3060"));
    }

    // Nome que não bate com nenhum sensor: continua como antes (todas as placas), para não bloquear o teste.
    [Fact]
    public void UnknownName_FallsBackToAllCards()
    {
        var s = new SensorSnapshot(DateTimeOffset.Now, [Gpu("NVIDIA GeForce RTX 3060", "GPU Core", 61)]);
        Assert.Equal(61, SensorPicker.GpuTemp(s, "Placa Desconhecida"));
    }
}

public class GpuTargetTests
{
    [Fact]
    public void IntegratedListedFirst_PicksDedicated()
    {
        var inv = new HardwareInventory(DateTimeOffset.Now, null!, null!, [], [], [], [new GpuInfo("Intel(R) UHD Graphics 630", "PCI-IGPU", 1L << 30, null, null), new GpuInfo("NVIDIA GeForce RTX 3060 Laptop GPU", "PCI-RTX", 6L << 30, null, null)], []);
        Assert.Equal("PCI-RTX", GpuTarget.Pick(inv)?.PnpDeviceId);
    }
}

public class IntervalCapTests
{
    // Leitura mais lenta que 1 s deixava a proteção lenta (e com 5 s todo teste abortava no começo).
    [Fact] public void Interval_IsCappedAtOneSecond() => Assert.Equal(1000, new AppSettings { MonitoringIntervalMs = 5000 }.Normalize().MonitoringIntervalMs);
}

public class MemoryGuardTests
{
    private readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);
    private SensorSnapshot? latest;

    private SensorSnapshot Cpu(double? t) => new(time.GetUtcNow(),
        [new("c", "/cpu", "CPU teste", "CPU", SensorKind.Temperature, "CPU Package", t, "°C")]);

    private MemoryGuard Guard() => new(() => latest, time);

    [Fact]
    public void NoReadingYet_Refuses()
    {
        Assert.NotNull(Guard().Begin(CancellationToken.None, out _));
    }

    [Fact]
    public void AlreadyHot_Refuses()
    {
        latest = Cpu(80); // limite padrão 85, precisa de 10 °C de folga
        Assert.Contains("quente", Guard().Begin(CancellationToken.None, out _));
    }

    [Fact]
    public void OverLimit_Cancels_WithReason()
    {
        latest = Cpu(50);
        var g = Guard();
        Assert.Null(g.Begin(CancellationToken.None, out var token));
        g.Feed(Cpu(70));
        Assert.False(token.IsCancellationRequested);
        g.Feed(Cpu(90));
        Assert.True(SpinWait.SpinUntil(() => token.IsCancellationRequested, 2000));
        Assert.Contains("90", g.StopReason);
        g.End();
    }

    [Fact]
    public void CpuReadingDisappears_Cancels()
    {
        latest = Cpu(50);
        var g = Guard();
        g.Begin(CancellationToken.None, out var token);
        g.Feed(Cpu(null));
        g.Feed(Cpu(null));
        Assert.True(SpinWait.SpinUntil(() => token.IsCancellationRequested, 2000));
        Assert.Contains("Sem leitura", g.StopReason);
        g.End();
    }

    [Fact]
    public void ReadingsStop_Cancels()
    {
        latest = Cpu(50);
        var g = Guard();
        g.Begin(CancellationToken.None, out var token);
        for (var i = 0; i < 6; i++)
            time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(SpinWait.SpinUntil(() => token.IsCancellationRequested, 2000));
        Assert.Equal(MemoryGuard.SensorsStoppedMessage, g.StopReason);
        g.End();
    }

    [Fact]
    public void UserStop_IsNotAGuardStop()
    {
        latest = Cpu(50);
        using var user = new CancellationTokenSource();
        var g = Guard();
        g.Begin(user.Token, out var token);
        user.Cancel();
        Assert.True(token.IsCancellationRequested);
        Assert.Null(g.StopReason);
        g.End();
    }

    [Fact]
    public void SecondBegin_WhileRunning_Refuses()
    {
        latest = Cpu(50);
        var g = Guard();
        Assert.Null(g.Begin(CancellationToken.None, out _));
        Assert.NotNull(g.Begin(CancellationToken.None, out _));
        g.End();
        Assert.Null(g.Begin(CancellationToken.None, out _));
        g.End();
    }
}

public class MemoryStabilityGuardResultTests
{
    // Parado pela proteção (temperatura ou falta de leitura) não é "parado por você": vai como abortado, com o motivo.
    [Fact]
    public void GuardStop_IsAbortedWithReason()
    {
        var now = DateTimeOffset.Now;
        var r = AfsBench.Core.Benchmarks.StabilityRunner.FromMemory(
            new MemoryCheckResult(1L << 30, 1, 3, 0, [], true, TimeSpan.FromMinutes(4)), now, now, (null, null), "CPU chegou a 90 °C (limite 85 °C).");
        Assert.Equal(nameof(TestOutcome.Abortado), r.Outcome);
        Assert.Equal("CPU chegou a 90 °C (limite 85 °C).", r.Reason);
        Assert.Null(r.Score);
    }
}
