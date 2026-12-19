using System.Text.Json;
using System.Text.RegularExpressions;

namespace AfsBench.Core.Games;

/// <summary>Arquivo de uma pasta (caminho completo e tamanho).</summary>
public sealed record GameFile(string Path, long Length);

/// <summary>Sistema de arquivos da procura de jogos (trocado por um falso nos testes). Nunca lança exceção.</summary>
public interface IGameFiles
{
    bool DirectoryExists(string dir);
    /// <summary>Subpastas diretas (caminhos completos); vazio se não deu para ler.</summary>
    IReadOnlyList<string> Directories(string dir);
    /// <summary>Arquivos diretos da pasta; vazio se não deu para ler.</summary>
    IReadOnlyList<GameFile> Files(string dir);
    /// <summary>Texto de um arquivo pequeno; null se não existe, é grande demais ou não deu para ler.</summary>
    string? ReadText(string path);
}

/// <summary>
/// Acha jogos instalados olhando só os arquivos (sem conta, sem rede): uma pasta é um jogo quando tem um executável e
/// sinais de engine de jogo (Unity, Unreal, Godot, CryEngine, id Tech), da Steam (original ou emulada), ou é uma pasta
/// grande com cara de jogo. Ferramentas, instaladores, redistribuíveis e drivers ficam de fora.
/// </summary>
public sealed partial class GameFolderScanner(IGameFiles fs)
{
    public const string StoreLabel = "Pasta";
    /// <summary>Limite de jogos achados por varredura (proteção contra pasta com milhares de itens).</summary>
    public const int MaxGames = 600;
    /// <summary>Quantos arquivos no máximo são olhados dentro de uma pasta candidata.</summary>
    public const int MaxFilesPerFolder = 4000;
    /// <summary>Pasta com mais que isso (e um .exe com cara de jogo) conta como jogo mesmo sem sinal de engine.</summary>
    public const long BigFolderBytes = 150L * 1024 * 1024;
    private const int MaxDepth = 3;

    // ---- Quais pastas olhar ----

    /// <summary>Nome de pasta de primeiro nível que costuma guardar jogos (Games, Jogos, SteamLibrary, Epic Games...).</summary>
    public static bool IsDefaultRootName(string? name)
    {
        var n = (name ?? "").Trim();
        if (n.Length == 0)
            return false;
        return RootNames().IsMatch(n);
    }

    [GeneratedRegex(@"^(games?|jogos?|meus jogos|my games|steam ?library\w*|steam ?games|epic games|gog games|gog galaxy|xbox ?games|ea games|origin games|ubisoft|battle\.?net games|(games?|jogos?)[ _-].*|.*[ _-](games?|jogos?))$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RootNames();

    /// <summary>
    /// Pastas de jogos padrão: em cada unidade, as pastas de primeiro nível com nome de pasta de jogos, e dentro de
    /// "Program Files" as que têm "Games" no nome.
    /// </summary>
    public IReadOnlyList<string> DefaultRoots(IEnumerable<string> driveRoots)
    {
        var found = new List<string>();
        foreach (var drive in driveRoots)
        {
            if (!fs.DirectoryExists(drive))
                continue;
            foreach (var top in fs.Directories(drive))
            {
                var name = System.IO.Path.GetFileName(top.TrimEnd('\\', '/'));
                if (IsDefaultRootName(name))
                    found.Add(top);
                else if (name.StartsWith("Program Files", StringComparison.OrdinalIgnoreCase))
                    found.AddRange(fs.Directories(top).Where(d => System.IO.Path.GetFileName(d).Contains("games", StringComparison.OrdinalIgnoreCase)));
            }
        }
        return [.. found.Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    // ---- Varredura ----

    /// <summary>
    /// Jogos achados nas pastas. <paramref name="known"/> são os que as lojas já listaram (não repete: mesma pasta,
    /// pasta dentro de uma delas ou mesmo nome). Cada pasta indicada vale como "pasta de jogos" (os jogos são as
    /// subpastas, também uma pasta de editora a mais), ou como o próprio jogo se ela mesma tiver sinais de engine.
    /// </summary>
    public IReadOnlyList<LibraryGame> Scan(IEnumerable<string> roots, IReadOnlyList<LibraryGame> known, CancellationToken ct = default)
    {
        var result = new List<LibraryGame>();
        var seenExe = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenName = new HashSet<string>(known.Select(g => StoreCoverService.NormalizeName(g.Name)).Where(n => n.Length > 0));
        var knownDirs = known.Select(g => Slash(g.InstallDir)).Where(d => d.Length > 3).ToList();

        bool Take(Candidate c)
        {
            if (result.Count >= MaxGames)
                return false;
            var norm = StoreCoverService.NormalizeName(c.Name);
            if (norm.Length == 0 || seenName.Contains(norm) || !seenExe.Add(c.Exe))
                return false;
            var dir = Slash(c.Dir);
            if (knownDirs.Any(k => dir.StartsWith(k, StringComparison.OrdinalIgnoreCase) || k.StartsWith(dir, StringComparison.OrdinalIgnoreCase)))
                return false;
            seenName.Add(norm);
            result.Add(new LibraryGame(c.Dir, c.Name, c.Store, c.Exe));
            return true;
        }

        foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            if (!fs.DirectoryExists(root))
                continue;
            var label = LabelFor(root);
            // A própria pasta indicada é um jogo (sinal forte de engine, sem a regra do tamanho).
            if (Evaluate(root, label, strict: true, ct) is { } self)
            {
                Take(self);
                continue;
            }
            foreach (var child in fs.Directories(root))
            {
                ct.ThrowIfCancellationRequested();
                if (result.Count >= MaxGames)
                    return result;
                if (Evaluate(child, label, strict: false, ct) is { } game)
                {
                    Take(game);
                    continue;
                }
                // Pasta de editora ou de coleção ("Games\Daedalic\Jogo"): um nível a mais.
                foreach (var grand in fs.Directories(child))
                {
                    ct.ThrowIfCancellationRequested();
                    if (Evaluate(grand, label, strict: false, ct) is { } deeper)
                        Take(deeper);
                }
            }
        }
        return result;
    }

    /// <summary>Etiqueta da fonte pela pasta de onde veio ("EA Games" vira EA, "GOG Games" vira GOG...).</summary>
    public static string LabelFor(string root)
    {
        var name = System.IO.Path.GetFileName(root.TrimEnd('\\', '/')).ToLowerInvariant();
        if (name.StartsWith("ea ") || name.StartsWith("origin"))
            return "EA";
        if (name.StartsWith("gog"))
            return "GOG";
        if (name.StartsWith("xbox"))
            return "Xbox";
        if (name.StartsWith("epic"))
            return "Epic Games";
        if (name.StartsWith("steam"))
            return "Steam";
        return StoreLabel;
    }

    private sealed record Candidate(string Dir, string Name, string Exe, string Store);

    private sealed record Folder(List<GameFile> Files, List<string> Dirs, long Bytes);

    private Folder Read(string dir, CancellationToken ct)
    {
        var files = new List<GameFile>();
        var dirs = new List<string>();
        long bytes = 0;
        var queue = new Queue<(string Dir, int Depth)>();
        queue.Enqueue((dir, 0));
        while (queue.Count > 0 && files.Count < MaxFilesPerFolder)
        {
            ct.ThrowIfCancellationRequested();
            var (d, depth) = queue.Dequeue();
            foreach (var f in fs.Files(d))
            {
                files.Add(f);
                bytes += Math.Max(0, f.Length);
            }
            if (depth >= MaxDepth)
                continue;
            foreach (var sub in fs.Directories(d))
            {
                dirs.Add(sub);
                queue.Enqueue((sub, depth + 1));
            }
        }
        return new Folder(files, dirs, bytes);
    }

    /// <summary>Se a pasta é um jogo: o jogo achado (nome, .exe principal) ou null.</summary>
    private Candidate? Evaluate(string dir, string label, bool strict, CancellationToken ct)
    {
        var folder = Read(dir, ct);
        var exes = folder.Files.Where(f => f.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                                           && !IsIgnoredExe(System.IO.Path.GetFileName(f.Path))).ToList();
        if (exes.Count == 0)
            return null;
        var rel = folder.Files.Select(f => Relative(dir, f.Path)).Concat(folder.Dirs.Select(d => Relative(dir, d) + "\\")).ToList();
        var markers = Markers(rel);
        var folderName = System.IO.Path.GetFileName(dir.TrimEnd('\\', '/'));
        var big = !strict && folder.Bytes >= BigFolderBytes && GameLikeName(folderName);
        if (markers.Count == 0 && !big)
            return null;
        var exe = MainExe(dir, exes, folder.Dirs, folderName);
        if (exe is null)
            return null;
        // Sem .exe na raiz só vale quando ele está num lugar típico de jogo (Binaries\Win64, bin64...). Senão a pasta é de
        // uma editora ou coleção e os jogos são as subpastas dela.
        var rootDir = Slash(dir);
        if (Slash(System.IO.Path.GetDirectoryName(exe) ?? "") != rootDir && !TypicalBinFolder().IsMatch(Relative(dir, exe)))
            return null;
        var name = GogName(dir, folder) ?? CleanFolderName(folderName);
        if (name.Length == 0)
            name = CleanFolderName(System.IO.Path.GetFileNameWithoutExtension(exe));
        return new Candidate(dir, name, exe, label);
    }

    private string? GogName(string dir, Folder folder)
    {
        var info = folder.Files.FirstOrDefault(f => Regex.IsMatch(System.IO.Path.GetFileName(f.Path), @"^goggame-\d+\.info$", RegexOptions.IgnoreCase));
        return info is null ? null : GogInfoName(fs.ReadText(info.Path));
    }

    /// <summary>Nome do jogo no goggame-*.info (JSON); null se não tem.</summary>
    public static string? GogInfoName(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("name", out var n)
                   && n.ValueKind == JsonValueKind.String && n.GetString()?.Trim() is { Length: > 0 } s ? s : null;
        }
        catch (JsonException) { return null; }
    }

    // ---- Sinais de que a pasta é de um jogo ----

    private static readonly string[] CrackFiles =
    [
        "steam_emu.ini", "codex.ini", "smartsteamemu.dll", "smartsteamemu.ini", "coldclientloader.ini", "onlinefix.ini",
        "cream_api.ini", "steamclient_loader.exe", "rune.ini", "skidrow.ini", "flt.ini", "3dmgame.ini", "valve.ini", "local_save.txt",
    ];

    /// <summary>Quais sinais de jogo as pastas e arquivos (caminhos relativos; pasta termina em "\") mostram.</summary>
    public static IReadOnlyList<string> Markers(IReadOnlyCollection<string> relative)
    {
        var found = new List<string>();
        bool Any(Func<string, bool> p) => relative.Any(p);
        static string Leaf(string r) => System.IO.Path.GetFileName(r.TrimEnd('\\'));
        if (Any(r => r.EndsWith("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase))
            || Any(r => r.Contains("_Data\\globalgamemanagers", StringComparison.OrdinalIgnoreCase) || r.Contains("_Data\\data.unity3d", StringComparison.OrdinalIgnoreCase)))
            found.Add("Unity");
        if (Any(r => r.StartsWith("Engine\\Binaries\\", StringComparison.OrdinalIgnoreCase)
                     || r.EndsWith("-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase)
                     || r.EndsWith("-WinGDK-Shipping.exe", StringComparison.OrdinalIgnoreCase)
                     || (r.EndsWith(".pak", StringComparison.OrdinalIgnoreCase) && r.Contains("\\Content\\Paks\\", StringComparison.OrdinalIgnoreCase))))
            found.Add("Unreal");
        if (Any(r => r.EndsWith(".pck", StringComparison.OrdinalIgnoreCase)))
            found.Add("Godot");
        if (Any(r => Leaf(r).StartsWith("CryRenderD3D", StringComparison.OrdinalIgnoreCase) || Leaf(r).Equals("CrySystem.dll", StringComparison.OrdinalIgnoreCase)
                     || r.Contains("Bin64\\CryAction", StringComparison.OrdinalIgnoreCase)))
            found.Add("CryEngine");
        if (Any(r => r.EndsWith(".resources", StringComparison.OrdinalIgnoreCase) && r.Contains("base\\", StringComparison.OrdinalIgnoreCase))
            || Any(r => r.EndsWith(".pk4", StringComparison.OrdinalIgnoreCase)))
            found.Add("id Tech");
        if (Any(r => Leaf(r) is "steam_api.dll" or "steam_api64.dll" or "steam_appid.txt"))
            found.Add("Steam API");
        if (Any(r => CrackFiles.Contains(Leaf(r), StringComparer.OrdinalIgnoreCase) || Leaf(r).Equals("steam_settings", StringComparison.OrdinalIgnoreCase)
                     || Leaf(r).StartsWith("goldberg", StringComparison.OrdinalIgnoreCase)))
            found.Add("Steam emulado");
        if (Any(r => Leaf(r).Equals("MicrosoftGame.config", StringComparison.OrdinalIgnoreCase)))
            found.Add("Xbox");
        if (Any(r => Regex.IsMatch(Leaf(r), @"^goggame-\d+\.info$", RegexOptions.IgnoreCase)))
            found.Add("GOG");
        return found;
    }

    private static readonly string[] ToolWords =
    [
        "redist", "redistributable", "directx", "vcredist", "installer", "install", "setup", "driver", "drivers", "tools",
        "utility", "utilities", "runtime", "sdk", "windows", "microsoft", "_commonredist", "support", "__installer", "temp", "backup",
        "crack", "fix", "update", "updates", "dlc", "mods", "mod manager", "launcher",
    ];

    /// <summary>Nome de pasta que pode ser de um jogo (não de ferramenta, instalador ou driver).</summary>
    public static bool GameLikeName(string folderName)
    {
        var n = (folderName ?? "").Trim().ToLowerInvariant();
        if (n.Length < 2)
            return false;
        var words = Regex.Split(n, @"[^a-z0-9]+").Where(w => w.Length > 0).ToList();
        if (words.Count == 0)
            return false;
        // Só rejeita quando o nome INTEIRO é de ferramenta ("Redist", "Tools", "Windows"): "Dead Space Mod Tools" ainda passa pelo sinal de engine.
        return !words.All(w => ToolWords.Contains(w));
    }

    // ---- Executáveis que nunca são o jogo ----

    private static readonly Regex Ignored = new(
        @"^(unins\w*|uninstall\w*|vcredist\w*|vc_redist\w*|dxsetup\w*|dxwebsetup\w*|dotnet\w*|ndp\w*|oalinst\w*|crashpad\w*|crashreport\w*|crashhandler\w*|unitycrashhandler\w*|" +
        @"unrealcefsubprocess|easyanticheat\w*|eac(_\w*|launcher\w*|setup\w*|service\w*)?|beservice\w*|battleye\w*|belauncher\w*|vgc|setup\w*|install\w*|update\w*|updater\w*|upc|physx\w*|ue\w*prereq\w*|" +
        @"notification_helper|createdump|qtwebengineprocess|cefsubprocess|cefprocess|steamerrorreporter\w*|steamservice\w*|lang\w*setup|7z\w*|redist\w*|launcherpatcher|" +
        @"bootstrapper\w*|webhelper\w*|sendcrash\w*|bugreport\w*|reporter\w*|diagnostics\w*|dxdiag\w*|helper|helper_\w*|python[\d.]*|pythonw[\d.]*|java|javaw|javaws|javac|node|cmd|regasm\w*|xnafx\w*|ucrt\w*)\.exe$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Executável de desinstalar, instalador, redistribuível, anti-cheat, relatório de erro ou driver.</summary>
    public static bool IsIgnoredExe(string fileName) => Ignored.IsMatch(fileName);

    /// <summary>
    /// O .exe principal: o "-Win64-Shipping" mais pesado (Unreal); senão, na raiz da pasta, o que tem a pasta "&lt;nome&gt;_Data"
    /// ao lado (Unity) ou o mais pesado; sem .exe na raiz, o mais pesado dos níveis de baixo. Launcher só entra se for o único.
    /// </summary>
    private static string? MainExe(string dir, List<GameFile> exes, List<string> dirs, string folderName)
    {
        var shipping = exes.Where(e => e.Path.EndsWith("-Shipping.exe", StringComparison.OrdinalIgnoreCase)).OrderByDescending(e => e.Length).FirstOrDefault();
        if (shipping is not null)
            return shipping.Path;
        var rootDir = Slash(dir);
        var root = exes.Where(e => Slash(System.IO.Path.GetDirectoryName(e.Path) ?? "") == rootDir).ToList();
        var pool = root.Count > 0 ? root : exes;
        var real = pool.Where(e => !System.IO.Path.GetFileNameWithoutExtension(e.Path).Contains("launcher", StringComparison.OrdinalIgnoreCase)).ToList();
        if (real.Count > 0)
            pool = real;
        var dirSet = new HashSet<string>(dirs.Select(d => System.IO.Path.GetFileName(d)), StringComparer.OrdinalIgnoreCase);
        var withData = pool.Where(e => dirSet.Contains(System.IO.Path.GetFileNameWithoutExtension(e.Path) + "_Data")).OrderByDescending(e => e.Length).FirstOrDefault();
        if (withData is not null)
            return withData.Path;
        // Nome do .exe parecido com o da pasta ganha do maior (jogo com vários .exe de apoio).
        var folderNorm = StoreCoverService.NormalizeName(folderName).Replace(" ", "");
        var like = pool.Where(e => StoreCoverService.NormalizeName(System.IO.Path.GetFileNameWithoutExtension(e.Path)).Replace(" ", "") is { Length: > 2 } n
                                   && (folderNorm.Contains(n) || n.Contains(folderNorm))).OrderByDescending(e => e.Length).FirstOrDefault();
        return (like ?? pool.OrderByDescending(e => e.Length).First()).Path;
    }

    // ---- Nome ----

    /// <summary>
    /// Nome do jogo pelo nome da pasta: tira o que vem de repack e versão ("[FitGirl Repack]", "v1.2.3", "-GOG", "Build 123"),
    /// troca "_" e "." por espaço quando a pasta não tem espaços.
    /// </summary>
    public static string CleanFolderName(string folder)
    {
        var s = (folder ?? "").Trim();
        s = Regex.Replace(s, @"[\[\(][^\]\)]*[\]\)]", " ");
        var spaced = s.Contains(' ');
        s = Regex.Replace(s, @"(?<![A-Za-z])(v|ver|version)\s?\d+([._]\d+)*[a-z]?(?![A-Za-z])", " ", RegexOptions.IgnoreCase);
        if (!spaced)
            s = Regex.Replace(s.Replace('_', ' ').Replace('.', ' '), @"(?<=[a-z0-9])(?=[A-Z][a-z])", " ");
        s = Regex.Replace(s, @"\bbuild\s?\d+\b", " ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"[-_ ]+(gog|codex|skidrow|plaza|fitgirl|dodi|elamigos|repack|portable|multi\d*|crack(ed)?)\b.*$", " ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\s+", " ").Trim(' ', '-', '_', '.');
        return s;
    }

    [GeneratedRegex(@"(^|\\)(binaries\\win(64|gdk)|bin(64|32)?|x64|win64|game\\bin\\win64|game|content)\\[^\\]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TypicalBinFolder();

    private static string Relative(string root, string path)
    {
        var r = Slash(root);
        var p = path.Replace('/', '\\');
        return p.StartsWith(r, StringComparison.OrdinalIgnoreCase) ? p[r.Length..] : p;
    }

    private static string Slash(string dir) => dir.Replace('/', '\\').TrimEnd('\\') + "\\";
}
