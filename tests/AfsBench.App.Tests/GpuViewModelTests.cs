using AfsBench.App.ViewModels;
using AfsBench.Core.Hardware;
using AfsBench.Windows.Inventory;
using AfsBench.Windows.Sensors;

namespace AfsBench.App.Tests;

public sealed class GpuViewModelTests
{
    private static readonly GpuInfo Rtx5060 = new("NVIDIA GeForce RTX 5060", @"PCI\VEN_10DE&DEV_2D05&SUBSYS_51761462&REV_A1", 8L << 30, "32.0.16.1088", new DateOnly(2026, 7, 22));

    [Fact]
    public void Rtx5060_GetsBoardDriverAndFactorySheet()
    {
        var sections = GpuViewModel.Build(Rtx5060, new GpuCapabilities("RTX 5060", 8L << 30, "12_2 (DirectX 12 Ultimate)", "DXR 1.1", "Tem"),
            new NvmlDetails(4, 8, 5, 8, 145, 145, "98.06", 3090, 14001));
        var rows = sections.SelectMany(s => s.Cards).SelectMany(c => c.Rows).ToDictionary(r => r.Label, r => r.Value);
        Assert.Equal("MSI", rows["Fabricante da placa"]);
        Assert.Equal("8 GB GDDR7", rows["Memória (VRAM)"]);
        Assert.Equal("4.0 x8 (máximo 5.0 x8)", rows["PCIe agora"]);
        Assert.Equal("GB206 (Blackwell)", rows["Chip"]);
        Assert.Equal("3.840", rows["Núcleos (shaders)"]);
        Assert.Contains(sections, s => s.Title == "Chip (dados de fábrica)");
    }

    [Fact]
    public void NoHotspot_ShowsMemoryTemperatureInstead()
    {
        static AfsBench.Core.Sensors.SensorReading Temp(string name, double v) =>
            new("g/" + name, "g", "RTX 5060", "GPU", AfsBench.Core.Sensors.SensorKind.Temperature, name, v, "°C");
        var vm = new GpuViewModel(() => null, _ => null, () => null, a => a());
        vm.Add(new(DateTimeOffset.Now, [Temp("GPU Core", 49), Temp("GPU Memory Junction", 60)]));
        Assert.Equal("MEMÓRIA (VRAM)", vm.HotspotLabel);
        Assert.StartsWith("60", vm.Hotspot);
        vm.Add(new(DateTimeOffset.Now, [Temp("GPU Core", 49), Temp("GPU Hot Spot", 62)]));
        Assert.Equal("HOTSPOT", vm.HotspotLabel);
    }

    [Fact]
    public void UnknownCard_NoDriverData_StillShowsTheBasics()
    {
        var sections = GpuViewModel.Build(Rtx5060 with { PnpDeviceId = @"PCI\VEN_1234&DEV_0001" }, null, null);
        Assert.Single(sections);
        Assert.Null(GpuViewModel.Build(null, null, null).FirstOrDefault());
    }

    [Fact]
    public void ParsePci_ReadsVendorDeviceAndBoardMaker() =>
        Assert.Equal(("10DE", "2D05", "1462"), GpuSpecDb.ParsePci(Rtx5060.PnpDeviceId));
}
