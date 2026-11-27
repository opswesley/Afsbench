using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;

namespace AfsBench.Core.Tests;

public sealed class MachineArtSpecTests
{
    private static CpuInfo Cpu(string name, string? socket = "SOCKET 0") => new(name, null, 8, 16, null, null, null, null, socket, []);

    private static HardwareInventory Inv(params GpuInfo[] gpus) => new(DateTimeOffset.UnixEpoch,
        new OsInfo("Windows 11", "10", "26200", "x64"), new MotherboardInfo(null, "X99-H9S", null, null, null),
        [Cpu("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz")], [], [], gpus,
        [new MonitorInfo("AOC", "24G2", null, 1920, 1080, 60, 75, null)]);

    [Theory]
    [InlineData("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "LGA 2011-3")]
    [InlineData("AMD Ryzen 7 5800X3D 8-Core Processor", "AM4")]
    [InlineData("AMD Ryzen 5 7600X 6-Core Processor", "AM5")]
    [InlineData("AMD Ryzen 5 5600H with Radeon Graphics", null)]
    [InlineData("AMD Ryzen 9 7945HX3D 16-Core Processor", null)]
    [InlineData("AMD Ryzen 9 9955HX3D 16-Core Processor", null)]
    [InlineData("12th Gen Intel(R) Core(TM) i5-1235U", null)]
    [InlineData("Intel(R) Xeon(R) CPU E5-2670 0 @ 2.60GHz", null)]
    [InlineData("Intel(R) Xeon(R) CPU E5-2680 v2 @ 2.80GHz", null)]
    [InlineData("AMD Ryzen Threadripper 3960X 24-Core Processor", null)]
    [InlineData("AMD Ryzen Threadripper 1950X 16-Core Processor", null)]
    public void Socket_PeloNomeQuandoOWindowsNaoDiz(string name, string? socket) =>
        Assert.Equal(socket, MachineArtSpec.Socket(Cpu(name)));

    [Fact]
    public void Socket_DoWindowsQuandoServe() => Assert.Equal("AM4", MachineArtSpec.Socket(Cpu("x", "AM4")));

    [Fact]
    public void Board_ComDedicada_LarguraEUsb()
    {
        var layout = new MachineLayout
        {
            Gpu = new PcieLink("RTX 5060", 8, 16), UsbSpeedKnown = true, Usb3InUse = 2, Usb2InUse = 3, SataUsed = 2,
            Network = new NetLink("Realtek", true, 1_000_000_000), ExtraCards = [new PcieLink("Elgato Game Capture HD60 X (R)", 1, 1)],
        };
        var s = MachineArtSpec.Board(layout, Inv(new GpuInfo("NVIDIA GeForce RTX 5060", null, 8L << 30, null, null)), [], "X99");
        Assert.Equal("GEFORCE RTX 5060", s.GpuLabel);
        Assert.Equal("x8", s.GpuWidth);
        Assert.True(s.GpuNarrow);
        Assert.Equal((2, 3), (s.Usb3InUse, s.Usb2InUse));
        Assert.True(s.Wired);
        Assert.Equal("#3d7bff", s.CpuColor);
        Assert.Equal(new BoardCard("Elgato Game Capture", 1), Assert.Single(s.Extras));
    }

    [Fact]
    public void Board_SemDedicadaESemLayout_NadaInventado()
    {
        var s = MachineArtSpec.Board(null, Inv(new GpuInfo("Intel(R) UHD Graphics 630", null, null, null, null)), [], null);
        Assert.Null(s.GpuLabel);
        Assert.Null(s.GpuWidth);
        Assert.Null(s.Usb3InUse);
        Assert.Null(s.Wired);
        var vazio = MachineArtSpec.Board(null, null, [], null);
        Assert.Equal("CPU", vazio.Cpu.Brand);
    }

    [Fact]
    public void Laptop_AdesivoSoComDedicada()
    {
        var com = MachineArtSpec.Laptop(null, Inv(new GpuInfo("NVIDIA GeForce RTX 3050 Laptop GPU", null, 4L << 30, null, null)), 78, true);
        Assert.Equal("RTX 3050", com.DedicatedLabel);
        Assert.Equal("1920 × 1080", com.Resolution);
        Assert.Equal(60, com.Hz);
        Assert.Equal(78, com.Battery);
        var sem = MachineArtSpec.Laptop(null, Inv(new GpuInfo("Intel(R) Iris(R) Xe Graphics", null, null, null, null)), 150, false);
        Assert.Null(sem.DedicatedLabel);
        Assert.Null(sem.Battery);
    }
}
