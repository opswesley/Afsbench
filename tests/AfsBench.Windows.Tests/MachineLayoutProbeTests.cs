using System.Diagnostics;
using System.Text.Json;
using AfsBench.Windows.Inventory;

namespace AfsBench.Windows.Tests;

public class MachineLayoutProbeTests(ITestOutputHelper output)
{
    // Em CI pode vir tudo nulo: o que importa é não lançar e terminar num tempo limitado.
    [Fact]
    public void Read_NaoLanca()
    {
        var watch = Stopwatch.StartNew();
        var layout = MachineLayoutProbe.Read();
        watch.Stop();

        output.WriteLine($"{watch.ElapsedMilliseconds} ms");
        output.WriteLine(JsonSerializer.Serialize(layout, new JsonSerializerOptions { WriteIndented = true }));
        Assert.NotNull(layout);
        Assert.NotNull(layout.ExtraCards);
        Assert.NotNull(layout.Monitors);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60));
    }

    [Fact]
    public async Task ReadLiveAsync_SoTrocaUsbERede()
    {
        var before = new AfsBench.Core.Hardware.MachineLayout { MemorySlots = 99, Tpm = "teste" };
        var after = await MachineLayoutProbe.ReadLiveAsync(before, TestContext.Current.CancellationToken);
        Assert.Equal(99, after.MemorySlots);
        Assert.Equal("teste", after.Tpm);
    }
}
