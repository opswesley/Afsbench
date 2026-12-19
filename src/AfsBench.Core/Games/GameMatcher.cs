using System.Text.RegularExpressions;

namespace AfsBench.Core.Games;

/// <summary>Jogo da Biblioteca para a procura: nome, pasta de instalação e os nomes dos .exe que a pasta tem (sem ".exe").</summary>
public sealed record GameMatchEntry(string Name, string InstallDir, IReadOnlyCollection<string> Exes);

/// <summary>
/// Liga uma linha do Histórico (ou o jogo de Agora) ao jogo da Biblioteca, para usar a capa dele. Ordem: nome do
/// executável; caminho do executável; nome parecido (sem acento, caixa, ™, "Client" e afins).
/// </summary>
public static partial class GameMatcher
{
    private static readonly HashSet<string> Noise = new(StringComparer.Ordinal)
    {
        "client", "launcher", "game", "the", "of", "edition", "tm", "r", "c", "windows", "win64", "win32", "x64", "x86", "64bit", "32bit",
        "shipping", "dx11", "dx12", "vulkan", "exe", "a", "an", "and", "de", "da", "do", "online", "pc", "beta", "demo",
    };

    /// <summary>Posição do jogo na lista (-1 = nenhum).</summary>
    public static int Find(IReadOnlyList<GameMatchEntry> entries, string? exeName, string? exePath, params string[] names)
    {
        var exe = Path.GetFileNameWithoutExtension((exeName ?? "").Trim());
        // 1) Nome do executável. Vários jogos com o mesmo .exe (launcher): vence a pasta que contém o caminho.
        if (exe.Length > 0)
        {
            var hits = Enumerable.Range(0, entries.Count).Where(i => entries[i].Exes.Contains(exe, StringComparer.OrdinalIgnoreCase)).ToList();
            if (hits.Count > 0)
                return hits.FirstOrDefault(i => Inside(exePath, entries[i].InstallDir), hits[0]);
        }
        // 2) Caminho do executável dentro da pasta de instalação (a mais funda ganha).
        if (!string.IsNullOrWhiteSpace(exePath))
        {
            var best = -1;
            var bestLen = 0;
            for (var i = 0; i < entries.Count; i++)
                if (Inside(exePath, entries[i].InstallDir) && entries[i].InstallDir.Length > bestLen)
                    (best, bestLen) = (i, entries[i].InstallDir.Length);
            if (best >= 0)
                return best;
        }
        // 3) Nome parecido.
        var history = new HashSet<string>(StringComparer.Ordinal);
        foreach (var n in names.Append(exe))
            foreach (var t in Tokens(n))
                history.Add(t);
        if (history.Count == 0)
            return -1;
        var found = -1;
        var score = 0.0;
        for (var i = 0; i < entries.Count; i++)
        {
            var lib = Tokens(entries[i].Name).ToHashSet(StringComparer.Ordinal);
            if (lib.Count == 0)
                continue;
            var common = lib.Count(history.Contains);
            if (common == 0)
                continue;
            var union = lib.Count + history.Count - common;
            var jaccard = (double)common / union;
            var subset = common == lib.Count || common == history.Count;
            // Um conjunto dentro do outro: precisa de 2 palavras (ou 1 palavra comprida e igual nos dois).
            var ok = (subset && (Math.Min(lib.Count, history.Count) >= 2 || (lib.Count == history.Count && lib.First().Length >= 5))) || jaccard >= 0.75;
            if (ok && jaccard > score)
                (found, score) = (i, jaccard);
        }
        return found;
    }

    /// <summary>Palavras que contam do nome: sem acento, caixa, ™®, camelCase separado ("LeagueClient" vira league client), sem palavras de enfeite.</summary>
    public static IEnumerable<string> Tokens(string? name)
    {
        var s = CamelBoundary().Replace(name ?? "", " $1");
        foreach (var w in StoreCoverService.NormalizeName(s).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (!Noise.Contains(w) && w.Length > 0)
                yield return w;
    }

    [GeneratedRegex(@"(?<=[a-z0-9])([A-Z])")]
    private static partial Regex CamelBoundary();

    private static bool Inside(string? exePath, string dir) =>
        !string.IsNullOrWhiteSpace(exePath) && !string.IsNullOrWhiteSpace(dir)
        && exePath.Replace('/', '\\').StartsWith(dir.Replace('/', '\\').TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Programa da lista "Programas e recursos" do Windows (só o que a procura de jogos precisa).</summary>
public sealed record UninstallEntry(string DisplayName, string? Publisher, string? InstallLocation);

/// <summary>Jogos de lojas sem arquivo próprio fácil de ler (Battle.net, EA app, GOG) que aparecem na lista de programas instalados.</summary>
public static class UninstallGames
{
    private static readonly (string Publisher, string Store)[] Publishers =
    [
        ("Blizzard Entertainment", "Battle.net"),
        ("Activision", "Battle.net"),
        ("Electronic Arts", "EA"),
        ("EA Swiss Sarl", "EA"),
        ("GOG.com", "GOG"),
        ("GOG sp. z o.o.", "GOG"),
    ];

    private static readonly string[] NotGames =
    [
        "battle.net", "ea app", "ea desktop", "gog galaxy", "ea anticheat", "visual c++", "redistributable", "microsoft", "directx",
        ".net", "launcher", "updater", "update agent", "ea help", "ea link",
    ];

    public static IEnumerable<(string Name, string Dir, string Store)> Pick(IEnumerable<UninstallEntry> entries)
    {
        foreach (var e in entries)
        {
            if (string.IsNullOrWhiteSpace(e.DisplayName) || string.IsNullOrWhiteSpace(e.InstallLocation) || string.IsNullOrWhiteSpace(e.Publisher))
                continue;
            var store = Publishers.FirstOrDefault(p => e.Publisher.Contains(p.Publisher, StringComparison.OrdinalIgnoreCase)).Store;
            // "Origin" só conta com o nome exato (é o programa da EA): "Dragon Age: Origins" é jogo.
            if (store is null || e.DisplayName.Trim().Equals("Origin", StringComparison.OrdinalIgnoreCase) || NotGames.Any(n => e.DisplayName.Contains(n, StringComparison.OrdinalIgnoreCase)))
                continue;
            yield return (e.DisplayName.Trim(), e.InstallLocation.Trim().Trim('"').TrimEnd('\\'), store);
        }
    }
}
