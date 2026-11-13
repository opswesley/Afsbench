using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Testing;

public class SessionStatsTests
{
    private static SensorSnapshot Cpu(double? temp, double? load = 100) => ThermalLimitsTests.Snap(
        ThermalLimitsTests.R("t", "CPU", SensorKind.Temperature, "CPU Package", temp),
        ThermalLimitsTests.R("l", "CPU", SensorKind.Load, "CPU Total", load));

    [Fact]
    public void MinAvgMax()
    {
        var s = new SessionStats();
        s.Add(Cpu(60)); s.Add(Cpu(70)); s.Add(Cpu(80));
        var t = s[Metric.CpuTemp];
        Assert.Equal((60, 70, 80), (t.Min, t.Average, t.Max));
    }

    [Fact]
    public void NullReadings_AreSkipped_NotZero()
    {
        var s = new SessionStats();
        s.Add(Cpu(60)); s.Add(Cpu(null));
        Assert.Equal(60, s[Metric.CpuTemp].Min);
        Assert.Equal(1, s[Metric.CpuTemp].Count);
    }

    [Fact] public void NoData_IsNull() => Assert.Null(new SessionStats()[Metric.GpuTemp].Max);

    [Fact]
    public void Fps_MinAvgMax()
    {
        var s = new SessionStats();
        s.AddFps(100); s.AddFps(80); s.AddFps(120);
        Assert.Equal((80, 100, 120), (s.Fps.Min, s.Fps.Average, s.Fps.Max));
    }

    // 1% low: média dos 1% quadros mais lentos convertida em FPS.
    [Fact]
    public void OnePercentLow_FromFrameTimes()
    {
        var s = new SessionStats();
        s.AddFrameTimes(Enumerable.Repeat(10.0, 99).Append(40.0)); // 99 quadros a 100 FPS e 1 travada de 40 ms
        Assert.Equal(25, s.OnePercentLowFps);
    }

    [Fact] public void OnePercentLow_NoFrames_IsNull() => Assert.Null(new SessionStats().OnePercentLowFps);
}

public class TestProfilesTests
{
    [Fact] public void Ids_AreUnique() => Assert.Equal(TestProfiles.All.Count, TestProfiles.All.Select(p => p.Id).Distinct().Count());

    [Fact]
    public void AllProfiles_HaveLoadAndDurations() => Assert.All(TestProfiles.All, p =>
    {
        Assert.True(p.Loads.Cpu || p.Loads.Ram || p.Loads.Gpu);
        Assert.True(p.Run > TimeSpan.Zero);
        Assert.True(p.Cooldown > TimeSpan.Zero);
        Assert.False(string.IsNullOrWhiteSpace(p.Description));
    });

    [Fact] public void TotalDuration() => Assert.Equal(TimeSpan.FromMinutes(6), TestProfiles.Get("rapido-cpu").Total);
}
