using AfsBench.Core.Sharing;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Games;

/// <summary>
/// Banco de FPS: partidas de outros PCs (testes no pendrive) importadas de arquivos .afsbench. Fica separado do
/// histórico de jogos deste PC (pasta banco-fps), para não misturar com a aba Jogos nem com a Biblioteca; só a página
/// de FPS esperado usa, e cada partida vale para o processador e a placa em que foi medida.
/// </summary>
public sealed class FpsDatabase(AppPaths paths)
{
    public string Dir => Path.Combine(paths.Root, "banco-fps");

    public IReadOnlyList<GameSessionRecord> Load()
    {
        if (!Directory.Exists(Dir))
            return [];
        return [.. Directory.GetFiles(Dir, "*.json")
            .Select(f => JsonFileStore.TryLoad(f, GameJsonContext.Default.GameSessionRecord))
            .Where(r => r is not null && r.Game is not null && r.Fps is not null)
            .Select(r => r!)];
    }

    /// <summary>Soma as partidas do pacote ao banco (as que já existem pelo mesmo Id ficam como estão). Devolve quantas entraram.</summary>
    public int Import(ResultBundle bundle, IEnumerable<string> alreadyHere)
    {
        var known = new HashSet<string>(alreadyHere.Select(SafeId), StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.Exists(Dir) ? Directory.GetFiles(Dir, "*.json") : [])
            known.Add(Path.GetFileNameWithoutExtension(f));
        Directory.CreateDirectory(Dir);
        var added = 0;
        foreach (var s in bundle.Sessions)
        {
            if (s?.Game is null || s.Fps is null || s.Fps.Average is not (> 0 and < 5000))
                continue;
            var id = SafeId(s.Id);
            if (!known.Add(id))
                continue;
            // Um arquivo que o Windows recusa não interrompe os outros.
            try { JsonFileStore.Save(Path.Combine(Dir, id + ".json"), s with { Id = id }, GameJsonContext.Default.GameSessionRecord); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { continue; }
            added++;
        }
        return added;
    }

    // Nomes que o Windows reserva (CON, NUL, COM1...): como nome de arquivo eles quebravam a importação no meio.
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>O Id vem de um arquivo de fora e vira nome de arquivo: só letras, números, "-" e "_" (o resto vira "_").</summary>
    public static string SafeId(string? id)
    {
        var s = new string((id ?? "").Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray()).Trim('_');
        if (s.Length == 0)
            s = Guid.NewGuid().ToString("N");
        if (Reserved.Contains(s))
            s = "_" + s;
        return s.Length > 120 ? s[..120] : s;
    }
}
