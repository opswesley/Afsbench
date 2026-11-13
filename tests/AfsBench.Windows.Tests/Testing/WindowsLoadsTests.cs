using AfsBench.Windows.Testing;

namespace AfsBench.Windows.Tests.Testing;

public class WindowsLoadsTests
{
    [Fact] public void AvailableMemory_IsPositive() => Assert.True(MemoryStatus.AvailablePhysicalBytes() > 256L << 20);

    // Lê o registro de eventos sem gerar carga nenhuma.
    [Fact] public void HardwareErrors_FromNow_IsZero() => Assert.Equal(0, new HardwareErrorLog().CountSince(DateTimeOffset.Now.AddMinutes(1)));

    // O teste de GPU NÃO roda aqui: só confere que começa parado. A execução real é feita com o Lucas no PC.
    [Fact]
    public void GpuBurn_StartsIdle()
    {
        var g = new GpuBurn();
        Assert.False(g.Running);
        Assert.Empty(g.DrainFrameTimes());
    }
}
