using AfsBench.Windows.Games;

namespace AfsBench.Windows.Tests.Games;

public class PresentDeduperTests
{
    [Fact]
    public void KernelPresent_FromOpenGlGame_Counts()
    {
        var d = new PresentDeduper();
        Assert.True(d.KernelPresent(10, 1000));
    }

    [Fact]
    public void KernelPresent_FromDirectXGame_IsIgnored()
    {
        var d = new PresentDeduper();
        d.ApiPresent(10, 1000);
        Assert.False(d.KernelPresent(10, 1005));
    }

    [Fact]
    public void KernelPresent_CountsAgainTwoSecondsAfterLastApiPresent()
    {
        var d = new PresentDeduper();
        d.ApiPresent(10, 1000);
        Assert.True(d.KernelPresent(10, 3100));
    }

    [Fact]
    public void OtherProcess_IsIndependent()
    {
        var d = new PresentDeduper();
        d.ApiPresent(10, 1000);
        Assert.True(d.KernelPresent(11, 1005));
    }
}

public class PresentDeduperApiTests
{
    [Fact]
    public void SawApi_OnlyForDirectXProcesses()
    {
        var d = new PresentDeduper();
        d.ApiPresent(10, 1000);
        Assert.True(d.SawApi(10));
        Assert.False(d.SawApi(11));
    }
}
