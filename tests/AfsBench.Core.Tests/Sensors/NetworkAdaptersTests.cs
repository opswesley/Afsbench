using AfsBench.Core.Sensors;

namespace AfsBench.Core.Tests.Sensors;

/// <summary>Só a placa de rede física e ligada entra na aba Sensores (o PC do Lucas tem 20 que o LHM mostraria).</summary>
public class NetworkAdaptersTests
{
    private static readonly Guid Realtek = Guid.Parse("6b1f6f2a-6a0e-4f43-9d0b-1a2b3c4d5e6f");

    private static List<NicInfo> PcDoLucas() =>
    [
        new(Realtek, "Realtek PCIe GbE Family Controller", HardwareInterface: true, ConnectorPresent: true, IsUp: true),
        new(Guid.NewGuid(), "Famatech Radmin VPN Ethernet Adapter", false, false, true),
        new(Guid.NewGuid(), "Cloudflare WARP Interface Tunnel", false, false, true),
        new(Guid.NewGuid(), "Realtek PCIe GbE Family Controller-WFP Native MAC Layer LightWeight Filter-0000", false, false, true),
        new(Guid.NewGuid(), "Realtek PCIe GbE Family Controller-QoS Packet Scheduler-0000", false, false, true),
        new(Guid.NewGuid(), "WAN Miniport (IP)", false, false, false),
        new(Guid.NewGuid(), "Bluetooth Device (Personal Area Network)", true, true, false),
        new(Guid.NewGuid(), "Microsoft Wi-Fi Direct Virtual Adapter", false, true, false),
    ];

    [Fact]
    public void Keep_SoARealtekFisicaELigada()
    {
        var keep = NetworkAdapters.Keep(PcDoLucas());
        Assert.Equal([Realtek], keep.Keys);
        Assert.Equal("Realtek PCIe GbE", keep[Realtek]);
    }

    [Fact]
    public void Keep_CaboDesligado_Sai() =>
        Assert.Empty(NetworkAdapters.Keep([new(Realtek, "Realtek PCIe GbE Family Controller", true, true, IsUp: false)]));

    [Theory]
    [InlineData("/nic/{6B1F6F2A-6A0E-4F43-9D0B-1A2B3C4D5E6F}")]
    [InlineData("/nic/%7B6B1F6F2A-6A0E-4F43-9D0B-1A2B3C4D5E6F%7D")]
    [InlineData("/nic/6b1f6f2a-6a0e-4f43-9d0b-1a2b3c4d5e6f")]
    public void GuidOf_LeOIdentificadorDoLhm(string id) => Assert.Equal(Realtek, NetworkAdapters.GuidOf(id));

    [Theory]
    [InlineData("/nic/")]
    [InlineData("/intelcpu/0")]
    [InlineData("")]
    public void GuidOf_SemGuid_Null(string id) => Assert.Null(NetworkAdapters.GuidOf(id));

    [Theory]
    [InlineData("Realtek PCIe GbE Family Controller", "Realtek PCIe GbE")]
    [InlineData("Intel(R) Ethernet Connection (7) I219-V", "Intel Ethernet Connection (7) I219-V")]
    [InlineData("  ", "Placa de rede")]
    public void CleanName(string descricao, string esperado) => Assert.Equal(esperado, NetworkAdapters.CleanName(descricao));
}
