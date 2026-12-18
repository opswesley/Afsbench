using AfsBench.Core.Games;

namespace AfsBench.Windows.Games;

/// <summary>Sistema de arquivos de verdade da procura de jogos: só leitura, nunca lança exceção, não segue links.</summary>
public sealed class DiskGameFiles : IGameFiles
{
    private const long MaxTextBytes = 256 * 1024;
    private static readonly EnumerationOptions Flat = new() { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System };

    public bool DirectoryExists(string dir)
    {
        try { return Directory.Exists(dir); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    public IReadOnlyList<string> Directories(string dir)
    {
        try { return [.. Directory.EnumerateDirectories(dir, "*", Flat)]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return []; }
    }

    public IReadOnlyList<GameFile> Files(string dir)
    {
        try { return [.. new DirectoryInfo(dir).EnumerateFiles("*", Flat).Select(f => new GameFile(f.FullName, f.Length))]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return []; }
    }

    public string? ReadText(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length <= MaxTextBytes ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Unidades fixas (HDs e SSDs; sem pendrive, rede e CD).</summary>
    public static IReadOnlyList<string> FixedDrives()
    {
        try { return [.. DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.RootDirectory.FullName)]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }
}

/// <summary>Procura de jogos pelas pastas (as padrão de cada unidade mais as que o usuário indicou), em segundo plano.</summary>
public static class GameFolders
{
    /// <summary>Pastas padrão achadas agora nas unidades fixas.</summary>
    public static IReadOnlyList<string> Defaults() => new GameFolderScanner(new DiskGameFiles()).DefaultRoots(DiskGameFiles.FixedDrives());

    /// <summary>As pastas que valem: as padrão (menos as que o usuário tirou) e as que ele pôs.</summary>
    public static IReadOnlyList<string> Effective(IEnumerable<string> user, IEnumerable<string> ignored)
    {
        var skip = new HashSet<string>(ignored, StringComparer.OrdinalIgnoreCase);
        return [.. Defaults().Where(d => !skip.Contains(d)).Concat(user).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    public static IReadOnlyList<LibraryGame> Scan(IEnumerable<string> roots, IReadOnlyList<LibraryGame> known, CancellationToken ct) =>
        new GameFolderScanner(new DiskGameFiles()).Scan(roots, known, ct);
}
