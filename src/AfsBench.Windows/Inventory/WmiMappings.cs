using System.Globalization;

namespace AfsBench.Windows.Inventory;

/// <summary>Converte os códigos numéricos e textos crus do WMI em informação legível.</summary>
public static class WmiMappings
{
    // Placas genéricas (comuns em X99 chinesas) preenchem campos com estes textos de fábrica.
    private static readonly HashSet<string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "To Be Filled By O.E.M.", "Default string", "Unknown", "Undefined", "Not Specified", "System Product Name",
        "System manufacturer", "None", "N/A", "0x00000000",
    };

    private const uint WmiVramCap = uint.MaxValue; // Win32_VideoController.AdapterRAM é 32 bits e trava em 4 GB.

    public static string? MemoryType(uint smbiosMemoryType) => smbiosMemoryType switch
    {
        24 => "DDR3",
        26 => "DDR4",
        27 => "LPDDR",
        28 => "LPDDR2",
        29 => "LPDDR3",
        30 => "LPDDR4",
        34 => "DDR5",
        35 => "LPDDR5",
        _ => null,
    };

    public static string? DiskMediaType(ushort mediaType) => mediaType switch
    {
        3 => "HDD",
        4 => "SSD",
        _ => null,
    };

    public static string? DiskBusType(ushort busType) => busType switch
    {
        7 => "USB",
        8 => "RAID",
        11 => "SATA",
        17 => "NVMe",
        _ => null,
    };

    public static string? DiskHealth(ushort healthStatus) => healthStatus switch
    {
        0 => "Saudável",
        1 => "Atenção",
        2 => "Crítico",
        _ => null,
    };

    public static long? GpuVram(uint? wmiAdapterRam, long? registryQwMemorySize)
    {
        if (registryQwMemorySize is > 0)
            return registryQwMemorySize;
        if (wmiAdapterRam is { } ram and > 0 and < WmiVramCap)
            return ram;
        return null;
    }

    public static DateOnly? ParseCimDate(string? cim)
    {
        if (cim is null || cim.Length < 8)
            return null;
        return DateOnly.TryParseExact(cim[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : null;
    }

    public static string? Clean(string? s)
    {
        var trimmed = s?.Trim();
        return string.IsNullOrEmpty(trimmed) || Placeholders.Contains(trimmed) ? null : trimmed;
    }
}
