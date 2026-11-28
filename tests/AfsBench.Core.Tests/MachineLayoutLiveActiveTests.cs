using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests;

public class MachineLayoutLiveActiveTests
{
    [Fact]
    public async Task LiveActive_Desligado_NaoConsultaUsbERede_ELigarReleNaHora()
    {
        var live = 0;
        using var service = new MachineLayoutService(
            _ => Task.FromResult(new MachineLayout { MemorySlots = 4 }),
            (prev, _) => { Interlocked.Increment(ref live); return Task.FromResult(prev); },
            TimeSpan.FromMilliseconds(20))
        { LiveActive = false };
        service.Start();
        await service.FirstRead.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.Equal(0, Volatile.Read(ref live));

        service.LiveActive = true;
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (Volatile.Read(ref live) < 1 && DateTime.UtcNow < deadline)
            await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.True(Volatile.Read(ref live) >= 1);
    }
}
