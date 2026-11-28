using System.Management;

namespace AfsBench.Windows.Inventory;

/// <summary>IDs PCI dos dispositivos de sistema da Intel (a ponte ISA entrega o chipset). Só leitura.</summary>
public static class ChipsetProbe
{
    public static IReadOnlyList<string> PciIds()
    {
        var ids = new List<string>();
        try
        {
            using var s = AfsBench.Windows.Wmi.Searcher("SELECT DeviceID FROM Win32_PnPEntity WHERE PNPClass = 'System'");
            foreach (var mo in s.Get())
                using (mo)
                    if (mo["DeviceID"] is string id && id.StartsWith(@"PCI\VEN_8086&DEV_", StringComparison.OrdinalIgnoreCase))
                        ids.Add(id);
        }
        catch (ManagementException) { }
        return ids;
    }
}
