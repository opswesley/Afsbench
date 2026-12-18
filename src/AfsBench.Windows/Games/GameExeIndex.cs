namespace AfsBench.Windows.Games;

/// <summary>Nomes dos .exe de uma pasta de jogo (até 2 níveis), para ligar o executável do Histórico ao jogo da Biblioteca.</summary>
public static class GameExeIndex
{
    private static readonly Dictionary<string, IReadOnlyCollection<string>> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyCollection<string> Names(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir))
            return [];
        lock (Cache)
            if (Cache.TryGetValue(dir, out var hit))
                return hit;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (Directory.Exists(dir))
                foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2, IgnoreInaccessible = true }).Take(400))
                    names.Add(Path.GetFileNameWithoutExtension(f.Name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        lock (Cache)
            Cache[dir] = names;
        return names;
    }
}
