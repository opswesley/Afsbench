using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Testing;

// Rodam a carga de verdade, mas mínima: 1 thread e 64 MB por menos de 1 segundo.
public class CpuRamStressTests
{
    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 2000 && !condition(); i++) // até 20 s com o PC ocupado; só espera o necessário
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

    // A carga extrema antiga convergia para um valor fixo (mesmos bits sempre) e esquentava menos que a normal.
    [Fact]
    public void Burn_KeepsChangingValues_AndStaysFinite()
    {
        var data = CpuRamStress.BurnData(0, out var offset);
        var address = (long)System.Runtime.InteropServices.Marshal.UnsafeAddrOfPinnedArrayElement(data, offset);
        Assert.Equal(0, address % 32);

        var acc = new System.Runtime.Intrinsics.Vector256<double>[CpuRamStress.BurnChains];
        var w = System.Runtime.Intrinsics.Vector256.Create(0.73, -1.21, 1.07, -0.89);
        for (var round = 0; round < 50; round++)
        {
            var before = acc.ToArray();
            w = CpuRamStress.Burn(data, offset, acc, w, 37);
            Assert.NotEqual(before, acc);
            Assert.All(acc, v => Assert.True(double.IsFinite(System.Runtime.Intrinsics.Vector256.Sum(v))));
        }
    }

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
