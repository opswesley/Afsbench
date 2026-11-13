using AfsBench.Core.Games;
using AfsBench.Core.Settings;

namespace AfsBench.Core.Tests.Games;

public sealed class FanAnimatorTests
{
    private const double Frame = 1.0 / 30;

    [Fact]
    public void StopsCompletelyWithinFourSeconds()
    {
        var fan = new FanAnimator();
        for (var i = 0; i < 60; i++) fan.Step(Frame, 1450);
        for (var i = 0; i < 120; i++) fan.Step(Frame, 0);
        Assert.Equal(0, fan.Rpm);
        Assert.True(fan.Stopped);
        var angle = fan.Angle;
        fan.Step(Frame, 0);
        Assert.Equal(angle, fan.Angle);
    }

    [Fact]
    public void SpeedsUpGradually()
    {
        var fan = new FanAnimator();
        for (var i = 0; i < 15; i++) fan.Step(Frame, 1450);
        Assert.InRange(fan.Rpm, 1, 999);
        Assert.False(fan.Stopped);
    }

    [Fact]
    public void Target_AutoWithoutSensor_FallsBackToManual() =>
        Assert.Equal(1500, FanAnimator.Target(FanMode.Automatico, null, null, 50));

    [Fact]
    public void Target_AutoPercentOnly_UsesPercent() =>
        Assert.Equal(1350, FanAnimator.Target(FanMode.Automatico, null, 45, 50));

    [Fact]
    public void Target_AutoRpm_WinsOverPercent() =>
        Assert.Equal(1450, FanAnimator.Target(FanMode.Automatico, 1450, 45, 50));

    [Fact]
    public void Target_Off_IsZero() => Assert.Equal(0, FanAnimator.Target(FanMode.Desligado, 1450, 45, 50));

    [Fact]
    public void HasSensor()
    {
        Assert.False(FanAnimator.HasSensor(null, null));
        Assert.True(FanAnimator.HasSensor(0, null));
    }
}
