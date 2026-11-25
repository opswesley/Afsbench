using System.Text.RegularExpressions;

namespace AfsBench.Core.Sensors;

/// <summary>As marcas de uma placa de rede que o Windows informa (MSFT_NetAdapter).</summary>
/// <param name="HardwareInterface">É uma placa de verdade, não VPN, túnel ou filtro.</param>
/// <param name="ConnectorPresent">Tem o conector físico (cabo ou antena) presente.</param>
/// <param name="IsUp">Está ligada e funcionando agora.</param>
public sealed record NicInfo(Guid Id, string Description, bool HardwareInterface, bool ConnectorPresent, bool IsUp);

/// <summary>
/// Quais placas de rede entram na aba Sensores. O LHM lista tudo (VPN, filtros do Windows, WAN Miniport, placas
/// desligadas); aqui só fica a placa física e ligada.
/// </summary>
public static partial class NetworkAdapters
{
    /// <summary>As placas que ficam, com o nome curto de cada uma para o cartão ("Realtek PCIe GbE").</summary>
    public static IReadOnlyDictionary<Guid, string> Keep(IEnumerable<NicInfo> adapters) =>
        adapters.Where(a => a.HardwareInterface && a.ConnectorPresent && a.IsUp)
            .GroupBy(a => a.Id)
            .ToDictionary(g => g.Key, g => CleanName(g.First().Description));

    /// <summary>O GUID da placa no identificador do LHM ("/nic/{guid}"). Null se não tiver.</summary>
    public static Guid? GuidOf(string identifier)
    {
        if (string.IsNullOrEmpty(identifier) || !identifier.StartsWith("/nic/", StringComparison.OrdinalIgnoreCase))
            return null;
        var m = GuidRx().Match(identifier);
        return m.Success && Guid.TryParse(m.Value, out var g) ? g : null;
    }

    /// <summary>Tira "Family Controller" e o "(R)" da descrição do Windows.</summary>
    public static string CleanName(string description)
    {
        var name = (description ?? "").Replace("(R)", "", StringComparison.OrdinalIgnoreCase)
            .Replace("(TM)", "", StringComparison.OrdinalIgnoreCase);
        name = FamilyRx().Replace(name, "");
        name = SpacesRx().Replace(name, " ").Trim();
        return name.Length == 0 ? "Placa de rede" : name;
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidRx();
    [GeneratedRegex(@"\s+Family Controller\b", RegexOptions.IgnoreCase)]
    private static partial Regex FamilyRx();
    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex SpacesRx();
}
