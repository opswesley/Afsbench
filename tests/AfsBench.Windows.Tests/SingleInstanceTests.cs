using AfsBench.Windows;

namespace AfsBench.Windows.Tests;

public class SingleInstanceTests
{
    private static string Name() => "AfsBench-Teste-" + Guid.NewGuid().ToString("N");

    [Fact]
    public void SecondInstance_IsRefused()
    {
        var name = Name();
        using var first = SingleInstance.TryAcquire(name);
        Assert.NotNull(first);
        Assert.Null(SingleInstance.TryAcquire(name));
    }

    [Fact]
    public void AfterTheFirstCloses_ANewOneCanStart()
    {
        var name = Name();
        SingleInstance.TryAcquire(name)!.Dispose();
        using var again = SingleInstance.TryAcquire(name);
        Assert.NotNull(again);
    }

    [Fact]
    public void SecondInstance_AsksTheFirstToShowItself()
    {
        var name = Name();
        using var first = SingleInstance.TryAcquire(name)!;
        using var asked = new ManualResetEventSlim();
        first.ActivationRequested += asked.Set;
        first.Listen();
        SingleInstance.SignalExisting(name);
        Assert.True(asked.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }
}
