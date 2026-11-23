using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests.Hardware;

public class PartWarningsTests
{
    // Tudo certo: pentes na velocidade nominal, monitores no máximo, placa de vídeo em x16 de x16, discos com espaço.
    private static HardwareInventory Ok() => SampleInventory.Create() with
    {
        Monitors = [new MonitorInfo("AOC", "24G2", null, 1920, 1080, 75, 75, null)],
    };

    private static MachineLayout Layout() => new()
    {
        Gpu = new PcieLink("NVIDIA GeForce RTX 5060", 16, 16),
        Monitors = [new MonitorLink("AOC 24G2", "DisplayPort", 75, 75, false)],
    };

    private static IReadOnlyList<DriveCard> Drives() =>
    [
        new("C:", "Sistema", "SSD", "NTFS", "SSD Gigabyte", 447L << 30, 197L << 30, false),
        new("Z:", "Jogos", "HD", "NTFS", "HD Seagate", 1800L << 30, 612L << 30, false),
    ];

    [Fact]
    public void HotValues_TudoOk_Vazio() =>
        Assert.Empty(PartWarnings.HotValues(Ok(), Layout(), Drives()));

    [Fact]
    public void HotValues_SemLayout_SoOInventario() =>
        Assert.Empty(PartWarnings.HotValues(Ok(), null));

    [Fact]
    public void HotValues_Ram2400de3200_Avisa()
    {
        var inv = Ok() with { Memory = [new MemoryModule("DIMM_B1", 8L << 30, "DDR4", 3200, 2400, null, "TEAMGROUP-UD4-3200", null)] };
        Assert.Equal(["ram.speed"], PartWarnings.HotValues(inv, Layout(), Drives()));
    }

    [Fact]
    public void HotValues_Pcie8de16_Avisa()
    {
        var layout = Layout() with { Gpu = new PcieLink("NVIDIA GeForce RTX 5060", 8, 16) };
        Assert.Equal(["gpu.pcie"], PartWarnings.HotValues(Ok(), layout, Drives()));
    }

    [Fact]
    public void HotValues_DiscoCom31de465_Avisa()
    {
        IReadOnlyList<DriveCard> drives = [.. Drives(), new("D:", "HD externo", "HD", "NTFS", "HD externo", 465L << 30, 31L << 30, true)];
        Assert.Equal(["disk.free:D"], PartWarnings.HotValues(Ok(), Layout(), drives));
    }

    [Fact]
    public void HotValues_Monitor60de75_AvisaPeloNome()
    {
        var layout = Layout() with { Monitors = [new MonitorLink("AOC 24G2", "DisplayPort", 60, 75, false)] };
        Assert.Equal(["monitor.hz:AOC 24G2"], PartWarnings.HotValues(Ok(), layout, Drives()));
        // Sem layout, os Hz vêm do inventário.
        var inv = Ok() with { Monitors = [new MonitorInfo("AOC", "24G2", null, 1920, 1080, 60, 75, null)] };
        Assert.Equal(["monitor.hz:AOC 24G2"], PartWarnings.HotValues(inv, null));
    }

    [Fact]
    public void HotValues_SemLeitura_NaoAvisa()
    {
        var inv = Ok() with { Memory = [new MemoryModule("DIMM 1", 8L << 30, "DDR4", null, 2400, null, null, null)] };
        var layout = Layout() with { Gpu = new PcieLink("GPU", 8, null) };
        Assert.Empty(PartWarnings.HotValues(inv, layout, [new("E:", "", "HD", "NTFS", "", 0, 0, true)]));
    }
}
