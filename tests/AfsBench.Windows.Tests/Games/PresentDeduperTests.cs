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

    [Fact]
    public void Composed_OnlyBlits_IsTrue_AnyFlip_IsFalse_NoSignal_IsNull()
    {
        var d = new PresentDeduper();
        Assert.Null(d.Composed(10));
        d.KernelPresent(10, 1000);
        Assert.Null(d.Composed(10));
        d.Blit(10, 1000);
        Assert.True(d.Composed(10));
        d.Flip(10, 1500);
        d.KernelPresent(10, 1600);
        Assert.False(d.Composed(10));
        // Saiu da tela cheia: 2 s depois do último Flip, só Blit de novo.
        d.Blit(10, 4000);
        d.KernelPresent(10, 4000);
        Assert.True(d.Composed(10));
    }

    [Fact]
    public void EvictsProcessesNotSeenForAWhile()
    {
        var d = new PresentDeduper();
        d.ApiPresent(1, 0);
        d.KernelPresent(2, 0);
        Assert.Equal(2, d.TrackedCount);
        d.ApiPresent(3, 70_000);
        Assert.Equal(1, d.TrackedCount);
        Assert.False(d.SawApi(1));
    }
}
