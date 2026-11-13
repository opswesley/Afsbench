using System.Security.Cryptography;
using System.Text;

namespace AfsBench.Core.Hardware;

/// <summary>
/// Identifica "qual máquina é esta" só pelas peças instaladas. Valores que mudam sozinhos
/// (datas, drivers, BIOS, Hz atual, temperatura) ficam de fora, e cada lista é ordenada
/// para a ordem de enumeração do Windows não alterar o resultado. Discos USB (pendrives) não contam.
/// </summary>
public static class HardwareFingerprint
{
    /// <param name="excludeSections">Seções a ignorar (ex.: as que falharam na coleta mais recente).</param>
    public static string Compute(HardwareInventory inv, IReadOnlyCollection<string>? excludeSections = null)
    {
        var skip = excludeSections ?? [];
        var parts = new List<string>();
        if (!skip.Contains(InventorySections.Board))
            parts.Add($"board:{inv.Board.Manufacturer}|{inv.Board.Model}");
        if (!skip.Contains(InventorySections.Cpus))
            parts.AddRange(Sorted(inv.Cpus.Select(c => $"cpu:{c.Name}")));
        if (!skip.Contains(InventorySections.Memory))
            parts.AddRange(Sorted(inv.Memory.Select(m => $"ram:{m.CapacityBytes}|{m.PartNumber}|{m.SerialNumber}")));
        if (!skip.Contains(InventorySections.Disks))
            parts.AddRange(Sorted(inv.Disks.Where(d => d.BusType != "USB").Select(d => $"disk:{d.Model}|{d.SerialNumber}")));
        if (!skip.Contains(InventorySections.Gpus))
            parts.AddRange(Sorted(inv.Gpus.Select(g => $"gpu:{g.PnpDeviceId ?? g.Name}")));
        if (!skip.Contains(InventorySections.Monitors))
            parts.AddRange(Sorted(inv.Monitors.Select(m => $"mon:{m.Manufacturer}|{m.Model}|{m.SerialNumber}")));

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts)));
        return Convert.ToHexString(bytes);
    }

    private static IEnumerable<string> Sorted(IEnumerable<string> items) => items.Order(StringComparer.Ordinal);
}
