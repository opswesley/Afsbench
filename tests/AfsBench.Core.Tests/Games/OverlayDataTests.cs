using AfsBench.Core.Games;
using AfsBench.Core.Sensors;
using static AfsBench.Core.Tests.Testing.ThermalLimitsTests;

namespace AfsBench.Core.Tests.Games;

public sealed class OverlayDataTests
{
    private static readonly GameInfo Game = new("FC27", "EA SPORTS FC 27", 1920, 1080, 60);
    private static readonly FpsSummary Session = new(20, 100, 200, 30, 10, TimeSpan.FromMinutes(5));
    private static readonly FpsSummary Capture = new(97, 131, 168, 88, 70, TimeSpan.FromSeconds(42));

    [Theory]
    [InlineData("NVIDIA GeForce RTX 5060", "RTX 5060")]
    [InlineData("AMD Radeon RX 580 Series", "RX 580")]
    [InlineData("NVIDIA GeForce GTX 1050 Ti", "GTX 1050 TI")]
    [InlineData(null, "GPU")]
    public void ShortGpu(string? name, string expected) => Assert.Equal(expected, OverlayDataBuilder.ShortGpu(name));

    [Theory]
    [InlineData("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "XEON E5-2667 V4")]
    [InlineData("AMD Ryzen 5 5500", "RYZEN 5 5500")]
    [InlineData("Intel(R) Core(TM) i5-10400F CPU @ 2.90GHz", "CORE I5-10400F")]
    [InlineData(null, "CPU")]
    public void ShortCpu(string? name, string expected) => Assert.Equal(expected, OverlayDataBuilder.ShortCpu(name));

    [Fact]
    public void Build_PicksSensorsAndCaptureFirst()
    {
        var s = Snap(
            R("g", "GPU", SensorKind.Temperature, "GPU Core", 74), R("g", "GPU", SensorKind.Load, "GPU Core", 98),
            R("g", "GPU", SensorKind.Fan, "GPU Fan 1", 1450, "RPM"), R("g", "GPU", SensorKind.SmallData, "GPU Memory Used", 5222),
            R("c", "CPU", SensorKind.Temperature, "CPU Package", 58), R("c", "CPU", SensorKind.Clock, "CPU Core #1", 3600),
            new SensorReading("ram", "/ram", "RAM", "Memória", SensorKind.Data, "Memory Used", 9.8, "GB"));
        var d = OverlayDataBuilder.Build(s, new LiveGameState(Game, 142, 7, Session, Capture, TimeSpan.FromSeconds(42)),
            "NVIDIA GeForce RTX 5060", "AMD Ryzen 5 5500");

        Assert.Equal(Capture, d.Stats);
        Assert.Equal(142, d.Fps);
        Assert.Equal(74, d.GpuTemp);
        Assert.Equal(1450, d.FanRpm);
        Assert.Equal(3.6, d.CpuClockGhz!.Value, 2);
        Assert.Equal(9.8, d.RamUsedGb);
        Assert.Equal(5.1, d.VramUsedGb!.Value, 1);
        Assert.Equal("RTX 5060", d.GpuName);
        Assert.Equal(TimeSpan.FromSeconds(42), d.Recording);
    }

    [Fact]
    public void Build_MissingSensors_AreNull()
    {
        var d = OverlayDataBuilder.Build(Snap(), new LiveGameState(Game, 60, 16.7, Session, null, null), null, null);
        Assert.Null(d.GpuTemp);
        Assert.Null(d.CpuTemp);
        Assert.Null(d.FanRpm);
        Assert.Null(d.FanPercent);
        Assert.Equal(Session, d.Stats);
    }

    [Fact]
    public void Build_FanPercentOnly()
    {
        var s = Snap(new SensorReading("g/fan", "/gpu", "GPU", "GPU", SensorKind.Other, "GPU Fan", 45, "%"));
        var d = OverlayDataBuilder.Build(s, LiveGameState.Idle, null, null);
        Assert.Null(d.FanRpm);
        Assert.Equal(45, d.FanPercent);
    }

    [Fact]
    public void Sample_LooksLikeTheMockup()
    {
        var d = OverlayDataBuilder.Sample;
        Assert.Equal(142, d.Fps);
        Assert.Equal(97, d.Stats!.Min);
        Assert.Equal(1450, d.FanRpm);
    }
}

public sealed class CorePickerTests
{
    [Fact]
    public void CoreLoads_PrefersCoresOverThreads_AndMaxIsTheBusiest()
    {
        var s = AfsBench.Core.Tests.Testing.ThermalLimitsTests.Snap(
            AfsBench.Core.Tests.Testing.ThermalLimitsTests.R("c1", "CPU", AfsBench.Core.Sensors.SensorKind.Load, "CPU Core #1", 40),
            AfsBench.Core.Tests.Testing.ThermalLimitsTests.R("c2", "CPU", AfsBench.Core.Sensors.SensorKind.Load, "CPU Core #2", 97),
            AfsBench.Core.Tests.Testing.ThermalLimitsTests.R("t1", "CPU", AfsBench.Core.Sensors.SensorKind.Load, "CPU Core #1 Thread #1", 10),
            AfsBench.Core.Tests.Testing.ThermalLimitsTests.R("tot", "CPU", AfsBench.Core.Sensors.SensorKind.Load, "CPU Total", 60),
            AfsBench.Core.Tests.Testing.ThermalLimitsTests.R("v", "GPU", AfsBench.Core.Sensors.SensorKind.SmallData, "GPU Memory Total", 8192));
        Assert.Equal([40, 97], AfsBench.Core.Testing.SensorPicker.CpuCoreLoads(s));
        Assert.Equal(97, AfsBench.Core.Testing.SensorPicker.CpuMaxCoreLoad(s));
        Assert.Equal(8192, AfsBench.Core.Testing.SensorPicker.VramTotalMb(s));
    }
}

public sealed class MainGpuTests
{
    [Fact]
    public void MainGpu_IsTheBusiestOne()
    {
        var s = new AfsBench.Core.Sensors.SensorSnapshot(DateTimeOffset.Now,
        [
            new("i/load", "/igpu", "Intel UHD Graphics 770", "GPU", AfsBench.Core.Sensors.SensorKind.Load, "GPU Core", 5, "%"),
            new("n/load", "/gpu-nvidia/0", "NVIDIA GeForce RTX 5060", "GPU", AfsBench.Core.Sensors.SensorKind.Load, "GPU Core", 97, "%"),
        ]);
        Assert.Equal("NVIDIA GeForce RTX 5060", AfsBench.Core.Testing.SensorPicker.MainGpuName(s));
    }

    [Fact]
    public void MainGpu_NoGpu_IsNull() =>
        Assert.Null(AfsBench.Core.Testing.SensorPicker.MainGpuName(new AfsBench.Core.Sensors.SensorSnapshot(DateTimeOffset.Now, [])));
}
