using System.Security.Cryptography;
using System.Text;

namespace AfsBench.Core.Hardware;

/// <summary>
/// Identifica "qual máquina é esta" só pelas peças instaladas. Valores que mudam sozinhos
/// (datas, drivers, BIOS, Hz atual, temperatura) ficam de fora, e cada lista é ordenada
/// para a ordem de enumeração do Windows não alterar o resultado.
/// </summary>
public static class HardwareFingerprint
{
    public static string Compute(HardwareInventory inv)
    {
        var parts = new List<string> { $"board:{inv.Board.Manufacturer}|{inv.Board.Model}" };
        parts.AddRange(Sorted(inv.Cpus.Select(c => $"cpu:{c.Name}")));
        parts.AddRange(Sorted(inv.Memory.Select(m => $"ram:{m.CapacityBytes}|{m.PartNumber}|{m.SerialNumber}")));
        parts.AddRange(Sorted(inv.Disks.Select(d => $"disk:{d.Model}|{d.SerialNumber}")));
        parts.AddRange(Sorted(inv.Gpus.Select(g => $"gpu:{g.PnpDeviceId ?? g.Name}")));
        parts.AddRange(Sorted(inv.Monitors.Select(m => $"mon:{m.Manufacturer}|{m.Model}|{m.SerialNumber}")));

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts)));
        return Convert.ToHexString(bytes);
    }

    private static IEnumerable<string> Sorted(IEnumerable<string> items) => items.Order(StringComparer.Ordinal);
}
