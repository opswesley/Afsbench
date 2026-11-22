using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests;

public class MachineLayoutTests
{
    [Fact]
    public void ConnectionName_DviNaRtx5060_ViraDisplayPort() =>
        Assert.Equal("DisplayPort", MachineLayout.ConnectionName(4, ["HDMI", "DisplayPort"]));

    [Fact]
    public void ConnectionName_Hdmi() =>
        Assert.Equal("HDMI", MachineLayout.ConnectionName(5, ["HDMI", "DisplayPort"]));

    [Fact]
    public void ConnectionName_Interna() =>
        Assert.Equal("Interna", MachineLayout.ConnectionName(unchecked((int)0x80000000), ["HDMI", "DisplayPort"]));

    [Fact]
    public void ConnectionName_SemSaidasDaGpu_UsaOTipoCru()
    {
        Assert.Equal("DVI", MachineLayout.ConnectionName(4, []));
        Assert.Equal("DisplayPort", MachineLayout.ConnectionName(10, []));
    }

    [Fact]
    public void ConnectionName_SoHdmiNaGpu_DviViraHdmi() =>
        Assert.Equal("HDMI", MachineLayout.ConnectionName(4, ["HDMI"]));

    [Fact]
    public void IsLaptopChassis_Desktop3_Falso() => Assert.False(MachineLayout.IsLaptopChassis([3]));

    [Fact]
    public void IsLaptopChassis_Notebook10_Verdadeiro() => Assert.True(MachineLayout.IsLaptopChassis([10]));

    [Fact]
    public void IsLaptopChassis_TodosOsPortateis()
    {
        foreach (var t in new[] { 8, 9, 10, 14, 30, 31, 32 })
            Assert.True(MachineLayout.IsLaptopChassis([t]));
        Assert.False(MachineLayout.IsLaptopChassis([]));
    }
}
