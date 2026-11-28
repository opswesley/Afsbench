using System.Diagnostics;
using System.Text.Json;
using AfsBench.Core.Hardware;
using AfsBench.Windows.Inventory;
using Microsoft.Extensions.Logging.Abstractions;

namespace AfsBench.Windows.Tests.Inventory;

// Rodam na máquina real do desenvolvimento (com a RTX 5060 instalada).
[Trait("Category", "Hardware")]
public class InventoryCollectorHardwareTests(ITestOutputHelper output)
{
    private static WmiInventoryCollector Create() =>
        new(new DisplayCollector(), NullLogger<WmiInventoryCollector>.Instance);

    [Fact]
    public async Task Collect_FindsThisMachine()
    {
        var inv = await Create().CollectAsync(TestContext.Current.CancellationToken);
        output.WriteLine(JsonSerializer.Serialize(inv, new JsonSerializerOptions { WriteIndented = true }));

        // A CPU muda entre montagens (Xeon X99 hoje, Ryzen depois): só valida que foi lida.
        Assert.Contains(inv.Cpus, c => c.Name.Length > 0 && c.Cores > 0 && c.Threads >= c.Cores);
        Assert.Contains(inv.Gpus, g => g.Name.Contains("RTX 5060") && g.VramBytes >= 7L << 30);
        Assert.NotEmpty(inv.Memory);
        Assert.All(inv.Memory, m => Assert.True(m.CapacityBytes > 0));
        Assert.NotEmpty(inv.Disks);
        Assert.NotNull(inv.Board.Model);
        Assert.False(string.IsNullOrEmpty(inv.Os.Build));
        Assert.Contains("AVX2", inv.Cpus[0].InstructionSets);
    }

    [Fact]
    public void Displays_HaveRefreshRate()
    {
        var monitors = new DisplayCollector().Collect();
        foreach (var m in monitors) output.WriteLine(m.ToString());
        Assert.NotEmpty(monitors);
        Assert.All(monitors, x =>
        {
            Assert.True(x.CurrentRefreshHz > 0);
            Assert.True(x.MaxRefreshHz >= x.CurrentRefreshHz);
            Assert.True(x.Width > 0 && x.Height > 0);
        });
    }

    [Fact]
    public async Task Collect_IsFast()
    {
        var collector = Create();
        var sw = Stopwatch.StartNew();
        await collector.CollectAsync(TestContext.Current.CancellationToken);
        output.WriteLine($"{sw.ElapsedMilliseconds} ms");
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(20)); // WMI de verdade: folga para PC ocupado
    }
}
