using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Testing;

// Rodam a carga de verdade, mas mínima: 1 thread e 64 MB por menos de 1 segundo.
public class CpuRamStressTests
{
    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 300 && !condition(); i++)
            await Task.Delay(10, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Cpu_StartAndStop()
    {
        var s = new CpuRamStress(() => 0, cpuThreads: 1);
        s.Start(cpu: true, ram: false);
        Assert.True(s.Running);
        s.Stop();
        Assert.False(s.Running);
    }

    // Modo extremo por menos de 1 segundo, 1 thread: confere que as contas batem (0 erros) e que para.
    [Fact]
    public async Task CpuExtreme_RunsWithoutCalculationErrors()
    {
        var s = new CpuRamStress(() => 0, cpuThreads: 1);
        s.Start(cpu: true, ram: false, CpuMode.Extremo);
        await WaitUntil(() => s.CpuChecks >= 1);
        s.Stop();
        Assert.True(s.CpuChecks >= 1);
        Assert.Equal(0, s.CpuErrors);
    }

    [Fact]
    public void CheckBlock_IsDeterministic() => Assert.Equal(CpuRamStress.CheckBlock(), CpuRamStress.CheckBlock());

    [Fact]
    public async Task Ram_VerifiesWithoutErrors()
    {
        // 3 GB de folga + 64 MB usáveis.
        var s = new CpuRamStress(() => (3L << 30) + (128L << 20), cpuThreads: 1) { ChunkSizeLongs = 8 * 1024 * 1024 / 8 };
        s.Start(cpu: false, ram: true);
        await WaitUntil(() => s.MemoryPasses >= 2);
        s.Stop();
        Assert.True(s.MemoryPasses >= 2);
        Assert.Equal(0, s.MemoryErrors);
        Assert.True(s.MemoryAllocatedBytes > 0);
    }

    [Fact]
    public async Task Ram_NoBudget_AllocatesNothing()
    {
        var s = new CpuRamStress(() => 2L << 30, cpuThreads: 1);
        s.Start(cpu: false, ram: true);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        s.Stop();
        Assert.Equal(0, s.MemoryAllocatedBytes);
    }
}
