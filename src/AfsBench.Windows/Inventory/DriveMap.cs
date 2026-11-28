// Adaptado de ResetExplode (MIT): DriveMap.cs
// Mudanças: cartão sem geometria de tela (o anel é desenhado na interface), registro de exceções específico.
using System.Management;
using System.Text.RegularExpressions;
using AfsBench.Core.Hardware;

namespace AfsBench.Windows.Inventory;

/// <summary>Lê as unidades montadas (letras) e o disco físico de cada uma. Só leitura.</summary>
public static partial class DriveMap
{
    public static IReadOnlyList<DriveCard> Read()
    {
        var disks = PhysicalDiskByLetter();
        var list = new List<DriveCard>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady)
                    continue;
                var letter = d.Name.TrimEnd('\\');
                disks.TryGetValue(letter, out var disk);
                var usb = disk.Bus?.Equals("USB", StringComparison.OrdinalIgnoreCase) == true;
                var kind = d.DriveType switch
                {
                    DriveType.Removable => "Removível",
                    DriveType.Fixed when usb => "Externo (USB)",
                    DriveType.Fixed => "Interno",
                    DriveType.Network => "Rede",
                    DriveType.CDRom => "Óptico",
                    _ => d.DriveType.ToString(),
                };
                list.Add(new DriveCard(letter, d.VolumeLabel, kind, d.DriveFormat, disk.Model ?? "", d.TotalSize, d.TotalFreeSpace,
                    d.DriveType == DriveType.Removable || usb));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // unidade sumiu no meio da leitura
        }
        return [.. list.OrderBy(c => c.Letter, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// "C:" vira modelo e barramento do disco físico. Lê as tabelas de associação do WMI (disco para partição e partição
    /// para letra) direto, porque consultas "ASSOCIATORS OF" falham em algumas máquinas.
    /// </summary>
    private static Dictionary<string, (string? Model, string? Bus)> PhysicalDiskByLetter()
    {
        var map = new Dictionary<string, (string?, string?)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var disks = new Dictionary<string, (string?, string?)>(StringComparer.OrdinalIgnoreCase);
            var usbDisks = UsbDiskNumbers();
            using (var s = AfsBench.Windows.Wmi.Searcher("SELECT DeviceID, Index, Model, InterfaceType, PNPDeviceID FROM Win32_DiskDrive"))
                foreach (var d in s.Get().Cast<ManagementObject>())
                {
                    using (d)
                    {
                        var bus = d["InterfaceType"]?.ToString();
                        if (d["PNPDeviceID"]?.ToString() is { } pnp && (pnp.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase)
                                || pnp.Contains("UASPSTOR", StringComparison.OrdinalIgnoreCase)))
                            bus = "USB";
                        // UASP aparece como SCSI no Win32_DiskDrive: o armazenamento do Windows sabe que o barramento é USB.
                        else if (d["Index"] is uint idx && usbDisks.Contains(idx))
                            bus = "USB";
                        if (d["DeviceID"]?.ToString() is { } id)
                            disks[id] = (d["Model"]?.ToString()?.Trim(), bus);
                    }
                }

            var diskOfPartition = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (var s = AfsBench.Windows.Wmi.Searcher("SELECT Antecedent, Dependent FROM Win32_DiskDriveToDiskPartition"))
                foreach (var a in s.Get().Cast<ManagementObject>())
                    using (a)
                        if (RefId(a["Antecedent"]) is { } disk && RefId(a["Dependent"]) is { } part)
                            diskOfPartition[part] = disk;

            using (var s = AfsBench.Windows.Wmi.Searcher("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition"))
                foreach (var a in s.Get().Cast<ManagementObject>())
                    using (a)
                        if (RefId(a["Antecedent"]) is { } part && RefId(a["Dependent"]) is { } letter &&
                            diskOfPartition.TryGetValue(part, out var disk) && disks.TryGetValue(disk, out var info))
                            map[letter] = info;
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { }
        return map;
    }

    /// <summary>Números dos discos no barramento USB (BusType 7) segundo o armazenamento do Windows; vazio se não der para ler.</summary>
    private static HashSet<uint> UsbDiskNumbers()
    {
        var set = new HashSet<uint>();
        try
        {
            using var s = AfsBench.Windows.Wmi.Searcher(@"root\Microsoft\Windows\Storage","SELECT Number, BusType FROM MSFT_Disk");
            foreach (var d in s.Get().Cast<ManagementObject>())
                using (d)
                    if (d["BusType"] is ushort bt && WmiMappings.DiskBusType(bt) == "USB" && d["Number"] is uint n)
                        set.Add(n);
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { }
        return set;
    }

    /// <summary>Referência WMI para o DeviceID, com as barras dobradas desfeitas (o WMI escapa cada barra).</summary>
    public static string? RefId(object? reference)
    {
        var m = DeviceIdPattern().Match(reference?.ToString() ?? "");
        return m.Success ? m.Groups[1].Value.Replace(@"\\", @"\") : null;
    }

    [GeneratedRegex("DeviceID=\"(.*)\"")]
    private static partial Regex DeviceIdPattern();
}
