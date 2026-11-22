using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests;

public class MachineLayoutServiceTests
{
    [Fact]
    public async Task Start_LeTudoEDepoisSoUsbERede()
    {
        var live = 0;
        using var service = new MachineLayoutService(
            _ => Task.FromResult(new MachineLayout { MemorySlots = 4 }),
            (prev, _) => Task.FromResult(prev with { Usb2InUse = Interlocked.Increment(ref live) }),
            TimeSpan.FromMilliseconds(20));
        var changed = 0;
        service.Changed += _ => Interlocked.Increment(ref changed);

        Assert.Null(service.Current);
        service.Start();
        await service.FirstRead.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(4, service.Current?.MemorySlots);

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (Volatile.Read(ref live) < 2 && DateTime.UtcNow < deadline)
            await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.True(live >= 2);
        Assert.Equal(4, service.Current?.MemorySlots);
        Assert.True(changed >= 2);
    }

    [Fact]
    public async Task Start_LeituraQueFalha_NaoDerruba()
    {
        using var service = new MachineLayoutService(
            _ => Task.FromException<MachineLayout>(new InvalidOperationException("falhou")),
            (prev, _) => Task.FromResult(prev),
            TimeSpan.FromMilliseconds(20));
        Exception? seen = null;
        service.Error += ex => seen = ex;
        service.Start();
        await service.FirstRead.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Null(service.Current);
        Assert.IsType<InvalidOperationException>(seen);
    }

    [Fact]
    public async Task Live_SemMudanca_NaoAvisa()
    {
        var live = 0;
        using var service = new MachineLayoutService(
            _ => Task.FromResult(new MachineLayout { Usb2InUse = 1 }),
            (prev, _) => { Interlocked.Increment(ref live); return Task.FromResult(prev with { }); },
            TimeSpan.FromMilliseconds(20));
        var changed = 0;
        service.Changed += _ => Interlocked.Increment(ref changed);
        service.Start();
        await service.FirstRead.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (Volatile.Read(ref live) < 3 && DateTime.UtcNow < deadline)
            await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.Equal(1, changed);
    }
}

public class MachineLayoutServiceErrorTests
{
    [Fact]
    public async Task PartesSemResposta_VaoParaError()
    {
        using var service = new MachineLayoutService(
            _ => Task.FromResult(new MachineLayout { FailedParts = ["usb"] }),
            (prev, _) => Task.FromResult(prev),
            TimeSpan.FromMilliseconds(20));
        var errors = new List<Exception>();
        service.Error += ex => { lock (errors) errors.Add(ex); };
        service.Start();
        await service.FirstRead.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await Task.Delay(120, TestContext.Current.CancellationToken);
        lock (errors)
        {
            // Mesmo conjunto de partes: avisa uma vez só.
            var e = Assert.Single(errors);
            Assert.Contains("usb", e.Message);
        }
    }

    [Fact]
    public async Task DepoisDoDispose_NaoAvisaChanged()
    {
        var gate = new TaskCompletionSource<MachineLayout>();
        var service = new MachineLayoutService(_ => gate.Task, (prev, _) => Task.FromResult(prev), TimeSpan.FromMilliseconds(20));
        var changed = 0;
        service.Changed += _ => changed++;
        service.Start();
        service.Dispose();
        gate.SetResult(new MachineLayout());
        await service.FirstRead.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(0, changed);
    }
}
