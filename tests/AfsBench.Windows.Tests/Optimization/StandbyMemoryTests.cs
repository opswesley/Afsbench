using AfsBench.Windows.Optimization;

namespace AfsBench.Windows.Tests.Optimization;

public sealed class StandbyMemoryTests
{
    // Só lê (não libera nada).
    [Fact]
    public void StandbyBytes_ReadsSomething()
    {
        var bytes = StandbyMemory.StandbyBytes();
        Assert.NotNull(bytes);
        Assert.InRange(bytes!.Value, 0, 1L << 42);
    }
}
