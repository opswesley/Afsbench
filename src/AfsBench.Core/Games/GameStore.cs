using System.Text.Json.Serialization;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Games;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(GameSessionRecord))]
[JsonSerializable(typeof(CaptureRecord))]
internal sealed partial class GameJsonContext : JsonSerializerContext;

/// <summary>Partidas e capturas em %LocalAppData%\AfsBench\jogos, um JSON por registro (o id é o nome do arquivo).</summary>
public sealed class GameStore(AppPaths paths)
{
    private readonly HistoryCache<GameSessionRecord> sessionsCache = new();
    private readonly HistoryCache<CaptureRecord> capturesCache = new();

    public string SessionsDir => Path.Combine(paths.Root, "jogos", "sessoes");
    public string CapturesDir => Path.Combine(paths.Root, "jogos", "capturas");

    public static string NewId(DateTimeOffset at, string exeName)
    {
        var safe = string.Concat(exeName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        return $"{at.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture)}_{safe}";
    }

    public string Save(GameSessionRecord r)
    {
        var file = File(SessionsDir, r.Id);
        JsonFileStore.Save(file, r, GameJsonContext.Default.GameSessionRecord);
        sessionsCache.Invalidate();
        return file;
    }

    public string Save(CaptureRecord r)
    {
        var file = File(CapturesDir, r.Id);
        JsonFileStore.Save(file, r, GameJsonContext.Default.CaptureRecord);
        capturesCache.Invalidate();
        return file;
    }

    /// <summary>Lida uma vez e guardada: salvar ou apagar invalida, e mudança de arquivo na pasta (importação) também.</summary>
    public IReadOnlyList<GameSessionRecord> LoadSessions() =>
        sessionsCache.Get(() => Stamp(SessionsDir), () => Load(SessionsDir, f => JsonFileStore.TryLoad(f, GameJsonContext.Default.GameSessionRecord))
            .Where(r => Usable(r.Game, r.Fps))
            .Select(r => r.Metrics is null ? r with { Metrics = [] } : r)
            .OrderByDescending(r => r.StartedAt).ToList());

    // Arquivo com "Game" ou "Fps" nulos fica no disco, mas não entra no histórico (senão a tela quebra ao mostrar).
    private static bool Usable(GameInfo? game, FpsSummary? fps) => game is { Name: not null, ExeName: not null } && fps is not null;

    public IReadOnlyList<CaptureRecord> LoadCaptures() =>
        capturesCache.Get(() => Stamp(CapturesDir), () => Load(CapturesDir, f => JsonFileStore.TryLoad(f, GameJsonContext.Default.CaptureRecord))
            .Where(r => Usable(r.Game, r.Fps))
            .OrderByDescending(r => r.StartedAt).ToList());

    public void UpdateNote(string captureId, string? note)
    {
        var file = File(CapturesDir, captureId);
        if (JsonFileStore.TryLoad(file, GameJsonContext.Default.CaptureRecord) is { } r)
            Save(r with { Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim() });
    }

    public void DeleteCapture(string captureId)
    {
        var file = File(CapturesDir, captureId);
        if (System.IO.File.Exists(file))
            System.IO.File.Delete(file);
        capturesCache.Invalidate();
    }

    /// <summary>Apaga todas as gravações (só quando o usuário confirma na tela); devolve quantas foram.</summary>
    public int ClearCaptures()
    {
        var n = DeleteAll(CapturesDir);
        capturesCache.Invalidate();
        return n;
    }

    /// <summary>Apaga todas as partidas (só quando o usuário confirma na tela); devolve quantas foram.</summary>
    public int ClearSessions()
    {
        var n = DeleteAll(SessionsDir);
        sessionsCache.Invalidate();
        return n;
    }

    private static int DeleteAll(string dir)
    {
        if (!Directory.Exists(dir))
            return 0;
        var n = 0;
        foreach (var f in Directory.GetFiles(dir, "*.json"))
        {
            // Um arquivo preso por outro programa não impede de apagar os outros.
            try
            {
                System.IO.File.Delete(f);
                n++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return n;
    }

    /// <summary>Hora de alteração da pasta: muda quando um arquivo entra, sai ou é trocado.</summary>
    private static string? Stamp(string dir) =>
        Directory.Exists(dir) ? Directory.GetLastWriteTimeUtc(dir).Ticks.ToString() : null;

    private static string File(string dir, string id) => Path.Combine(dir, Path.GetFileName(id) + ".json");

    private static IEnumerable<T> Load<T>(string dir, Func<string, T?> load) where T : class =>
        Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json").Select(load).OfType<T>() : [];
}
