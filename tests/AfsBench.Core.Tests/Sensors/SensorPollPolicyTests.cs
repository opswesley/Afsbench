using AfsBench.Core.Sensors;

namespace AfsBench.Core.Tests.Sensors;

public sealed class SensorPollPolicyTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    [Fact]
    public void HiddenAndIdle_PollsEvery3Seconds() =>
        Assert.Equal(TimeSpan.FromSeconds(3), SensorPollPolicy.Decide(windowHidden: true, busy: false, OneSecond));

    [Fact]
    public void Visible_KeepsConfiguredInterval() =>
        Assert.Equal(OneSecond, SensorPollPolicy.Decide(windowHidden: false, busy: false, OneSecond));

    [Fact]
    public void HiddenButBusy_KeepsConfiguredInterval() =>
        Assert.Equal(OneSecond, SensorPollPolicy.Decide(windowHidden: true, busy: true, OneSecond));

    [Fact]
    public void HiddenAndIdle_NeverSpeedsUpASlowerConfiguredInterval() =>
        Assert.Equal(TimeSpan.FromSeconds(5), SensorPollPolicy.Decide(windowHidden: true, busy: false, TimeSpan.FromSeconds(5)));
}
