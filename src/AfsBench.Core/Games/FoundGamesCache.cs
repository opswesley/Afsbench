namespace AfsBench.Core.Games;

/// <summary>
/// Jogos achados na última procura pelas pastas, guardados num arquivo de texto (pasta, nome, fonte, .exe separados por
/// tabulação) para a Biblioteca já abrir com eles e a procura nova rodar em segundo plano. Nunca lança exceção.
/// </summary>
public static class FoundGamesCache
{
    public static IReadOnlyList<LibraryGame> Load(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 2 * 1024 * 1024)
                return [];
            var list = new List<LibraryGame>();
            foreach (var line in File.ReadLines(path))
            {
                var p = line.Split('\t');
                if (p.Length >= 4 && p[0].Length > 0 && p[1].Length > 0 && p[3].EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(p[3]))
                    list.Add(new LibraryGame(p[0], p[1], p[2].Length > 0 ? p[2] : GameFolderScanner.StoreLabel, p[3]));
            }
            return list;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    public static void Save(string path, IEnumerable<LibraryGame> games)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            static string Clean(string? s) => (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
            var temp = path + ".gravando";
            File.WriteAllLines(temp, games.Where(g => g.LaunchUri is { } u && !u.Contains("://"))
                .Select(g => string.Join('\t', Clean(g.InstallDir), Clean(g.Name), Clean(g.Store), Clean(g.LaunchUri))));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
