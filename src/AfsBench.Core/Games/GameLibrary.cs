// Adaptado de ResetExplode (MIT): Vdf.cs e GameLibrary.cs (só a leitura; nada é escrito na Steam).
using System.Text;

namespace AfsBench.Core.Games;

/// <summary>Jogo instalado por uma loja: pasta de instalação e o nome que a loja mostra.</summary>
/// <param name="LaunchUri">Como a loja abre o jogo (steam://..., com.epicgames.launcher://..., uplay://...); null = abrir o .exe.</param>
/// <param name="Manual">Adicionado à mão pelo usuário (pode sair da lista).</param>
public sealed record LibraryGame(string InstallDir, string Name, string Store, string? LaunchUri = null, bool Manual = false);

/// <summary>Acha o nome do jogo pela pasta do executável (a pasta de instalação mais funda que contém o .exe).</summary>
public sealed class GameLibraryIndex(IReadOnlyList<LibraryGame> games)
{
    private readonly List<(string Dir, string Name)> dirs = games
        .Where(g => !string.IsNullOrWhiteSpace(g.InstallDir) && !string.IsNullOrWhiteSpace(g.Name))
        .Select(g => (Normalize(g.InstallDir), g.Name.Trim()))
        .OrderByDescending(d => d.Item1.Length)
        .ToList();

    public int Count => dirs.Count;

    public string? NameFor(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
            return null;
        var path = exePath.Replace('/', '\\');
        foreach (var (dir, name) in dirs)
            if (path.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
                return name;
        return null;
    }

    // Termina com a barra: "D:\Games\Doom\" não pode casar com "D:\Games\DoomEternal\...".
    private static string Normalize(string dir) => dir.Replace('/', '\\').TrimEnd('\\') + "\\";
}

/// <summary>Lê o appmanifest_*.acf da Steam: (nome, pasta dentro de steamapps\common) se o jogo estiver instalado.</summary>
public static class SteamManifest
{
    public static (string Name, string InstallDir)? Read(string text)
    {
        var st = VdfReader.Parse(text).Child("AppState");
        if (st?.Get("name") is not { } name || st.Get("installdir") is not { } dir)
            return null;
        if (long.TryParse(st.Get("StateFlags"), out var flags) && (flags & 4) == 0)
            return null; // 4 = instalado por completo
        if (st.Get("appid") == "228980" || name.StartsWith("Steamworks Common", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("Proton", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Steam Linux Runtime", StringComparison.OrdinalIgnoreCase))
            return null;
        return (name, dir);
    }
}

/// <summary>Lê o product_settings.yaml do Riot Client (ProgramData\Riot Games\Metadata\produto.live).</summary>
public static class RiotManifest
{
    /// <summary>Pasta do jogo (linha "product_install_full_path"), com barras do Windows; null se não tiver.</summary>
    public static string? InstallPath(string yaml)
    {
        foreach (var raw in yaml.Split('\n'))
        {
            var line = raw.Trim();
            if (!line.StartsWith("product_install_full_path:", StringComparison.Ordinal))
                continue;
            var value = line["product_install_full_path:".Length..].Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
            return value.Length > 2 ? value : null;
        }
        return null;
    }
}

/// <summary>Nó de um arquivo VDF/ACF da Valve (texto da Steam), só para leitura.</summary>
public sealed class VdfNode
{
    internal List<KeyValuePair<string, object>> Items { get; } = [];

    public string? Get(string key) =>
        Items.FirstOrDefault(i => i.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && i.Value is string).Value as string;

    public VdfNode? Child(string key) =>
        Items.FirstOrDefault(i => i.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && i.Value is VdfNode).Value as VdfNode;

    /// <summary>Pares chave e valor de texto deste nó (sem os blocos).</summary>
    public IEnumerable<KeyValuePair<string, string>> Strings =>
        Items.Where(i => i.Value is string).Select(i => new KeyValuePair<string, string>(i.Key, (string)i.Value));

    public IEnumerable<VdfNode> Children => Items.Select(i => i.Value).OfType<VdfNode>();
}

/// <summary>Leitor de VDF tolerante. O arquivo vem de fora do programa: profundidade limitada e nunca lança.</summary>
public static class VdfReader
{
    public const int MaxDepth = 32;

    public static VdfNode Parse(string text)
    {
        var i = 0;
        return Block(text, ref i, 0);
    }

    private static VdfNode Block(string s, ref int i, int depth)
    {
        var node = new VdfNode();
        while (true)
        {
            var key = Token(s, ref i, out var close);
            if (close || key is null)
                return node;
            SkipSpace(s, ref i);
            if (i < s.Length && s[i] == '{')
            {
                i++;
                if (depth >= MaxDepth)
                {
                    SkipBlock(s, ref i);
                    continue;
                }
                node.Items.Add(new(key, Block(s, ref i, depth + 1)));
            }
            else
            {
                node.Items.Add(new(key, Token(s, ref i, out _) ?? ""));
            }
        }
    }

    private static void SkipBlock(string s, ref int i)
    {
        var open = 1;
        while (i < s.Length && open > 0)
        {
            if (s[i] == '{') open++;
            else if (s[i] == '}') open--;
            i++;
        }
    }

    private static void SkipSpace(string s, ref int i)
    {
        while (i < s.Length)
        {
            if (char.IsWhiteSpace(s[i]))
                i++;
            else if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '/')
                while (i < s.Length && s[i] != '\n') i++;
            else
                break;
        }
    }

    private static string? Token(string s, ref int i, out bool close)
    {
        close = false;
        SkipSpace(s, ref i);
        if (i >= s.Length)
            return null;
        if (s[i] == '}')
        {
            i++;
            close = true;
            return null;
        }
        if (s[i] == '"')
        {
            i++;
            var sb = new StringBuilder();
            while (i < s.Length && s[i] != '"')
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    i++;
                    sb.Append(s[i] switch { 'n' => '\n', 't' => '\t', var c => c });
                }
                else
                    sb.Append(s[i]);
                i++;
            }
            i++;
            return sb.ToString();
        }
        var start = i;
        while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] is not ('{' or '}' or '"'))
            i++;
        return i == start ? null : s[start..i];
    }
}
