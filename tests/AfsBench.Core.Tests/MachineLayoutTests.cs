using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests;

public class MachineLayoutTests
{
    [Fact]
    public void ConnectionName_DviNaRtx5060_ViraDisplayPort() =>
        Assert.Equal("DisplayPort", MachineLayout.ConnectionName(4, ["HDMI", "DisplayPort"]));

    [Fact]
    public void ConnectionName_TipoOutro_NaoViraTelaDoNotebook() =>
        Assert.Equal("Outra", MachineLayout.ConnectionName(-1, ["HDMI", "DisplayPort"]));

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

public class MachineLayoutGpuOutputsTests
{
    private static string Connection(string? gpu, int tech) => MachineLayout.ConnectionName(tech, MachineLayout.KnownGpuOutputs(gpu));

    [Fact]
    public void Rtx5060_DviViraDisplayPort() => Assert.Equal("DisplayPort", Connection("NVIDIA GeForce RTX 5060", 4));

    [Fact]
    public void NomeDesconhecido_FicaDvi() => Assert.Equal("DVI", Connection("Placa qualquer", 4));

    [Fact]
    public void SemNome_FicaDvi() => Assert.Equal("DVI", Connection(null, 4));

    [Fact]
    public void Gtx1060_FicaDvi() => Assert.Equal("DVI", Connection("NVIDIA GeForce GTX 1060", 4));

    [Fact]
    public void Rx7600_DviViraDisplayPort() => Assert.Equal("DisplayPort", Connection("AMD Radeon RX 7600", 4));

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4090")]
    [InlineData("NVIDIA GeForce RTX 4060 Laptop GPU")]
    [InlineData("NVIDIA GeForce RTX 5070 Ti")]
    [InlineData("AMD Radeon RX 9070 XT")]
    [InlineData("Intel(R) Arc(TM) A770 Graphics")]
    [InlineData("Intel(R) Arc(TM) B580 Graphics")]
    public void FamiliasConhecidas_TemDisplayPortEHdmi(string gpu) =>
        Assert.Equal(["DisplayPort", "HDMI"], MachineLayout.KnownGpuOutputs(gpu));

    [Theory]
    [InlineData("NVIDIA GeForce RTX 3080")]
    [InlineData("NVIDIA GeForce RTX 2060")]
    [InlineData("AMD Radeon RX 6600")]
    [InlineData("AMD Radeon RX 580")]
    [InlineData("AMD Radeon 780M Graphics")]
    [InlineData("Intel(R) UHD Graphics 770")]
    [InlineData("Microsoft Basic Display Adapter")]
    public void OutrasPlacas_ListaVazia(string gpu) => Assert.Empty(MachineLayout.KnownGpuOutputs(gpu));
}
