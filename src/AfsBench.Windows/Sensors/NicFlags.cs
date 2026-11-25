using System.Management;
using AfsBench.Core.Sensors;

namespace AfsBench.Windows.Sensors;

/// <summary>
/// Lê as marcas das placas de rede no WMI (root\StandardCimv2, MSFT_NetAdapter): se é placa de verdade, se o
/// conector está presente e se está ligada. Só leitura; a decisão de quem fica é de <see cref="NetworkAdapters.Keep"/>.
/// </summary>
public static class NicFlags
{
    private const ushort OperStatusUp = 1;

    public static IReadOnlyList<NicInfo> Read()
    {
        var list = new List<NicInfo>();
        var options = new System.Management.EnumerationOptions { Timeout = TimeSpan.FromSeconds(5), ReturnImmediately = false };
        // Tempo limite também na conexão (o da enumeração não vale para ela). O NicFilter ainda corta em 8 s.
        var scope = new ManagementScope(@"root\StandardCimv2", new ConnectionOptions { Timeout = TimeSpan.FromSeconds(5) });
        using var searcher = new ManagementObjectSearcher(scope,
            new ObjectQuery("SELECT InterfaceGuid, InterfaceDescription, HardwareInterface, ConnectorPresent, InterfaceOperationalStatus FROM MSFT_NetAdapter"),
            options);
        foreach (var a in searcher.Get().Cast<ManagementBaseObject>())
        {
            using (a)
            {
                if (a["InterfaceGuid"] is not string text || !Guid.TryParse(text.Trim('{', '}'), out var id))
                    continue;
                list.Add(new NicInfo(id, a["InterfaceDescription"] as string ?? "",
                    a["HardwareInterface"] is true, a["ConnectorPresent"] is true,
                    a["InterfaceOperationalStatus"] is { } status && Convert.ToUInt32(status) == OperStatusUp));
            }
        }
        return list;
    }
}
