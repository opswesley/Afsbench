namespace AfsBench.Core.Hardware;

/// <summary>
/// Deduz a marca de um pente de RAM pelo começo do modelo (part number), para quando a BIOS
/// não informa o fabricante (comum em placas X99). Só entram prefixos conhecidos com certeza;
/// para acrescentar uma marca, basta uma linha nova na tabela.
/// </summary>
public static class MemoryBrands
{
    // Ordem importa: prefixos mais longos/específicos primeiro.
    private static readonly (string Prefix, string Brand)[] Prefixes =
    [
        ("TEAMGROUP", "Team Group"),
        ("TED4", "Team Group"),
        ("TED3", "Team Group"),
        ("RM-", "Rise Mode"),
        ("KHX", "Kingston"),
        ("KVR", "Kingston"),
        ("KF", "Kingston"),
        ("HX4", "Kingston"),
        ("CMK", "Corsair"),
        ("CMW", "Corsair"),
        ("CMH", "Corsair"),
        ("CMT", "Corsair"),
        ("CMSX", "Corsair"),
        ("F3-", "G.Skill"),
        ("F4-", "G.Skill"),
        ("F5-", "G.Skill"),
        ("BLS", "Crucial"),
        ("BL", "Crucial"),
        ("CT", "Crucial"),
        ("MTA", "Micron"),
        ("M378", "Samsung"),
        ("M471", "Samsung"),
        ("M393", "Samsung"),
        ("HMA", "SK Hynix"),
        ("HMT", "SK Hynix"),
        ("AX4U", "ADATA"),
        ("AX5U", "ADATA"),
        ("AD4U", "ADATA"),
        ("PSD4", "Patriot"),
        ("PVE", "Patriot"),
        ("PVS", "Patriot"),
    ];

    public static string? FromPartNumber(string? partNumber)
    {
        var pn = partNumber?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(pn))
            return null;
        foreach (var (prefix, brand) in Prefixes)
            if (pn.StartsWith(prefix, StringComparison.Ordinal))
                return brand;
        return null;
    }
}
