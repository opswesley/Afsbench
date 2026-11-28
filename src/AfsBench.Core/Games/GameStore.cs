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
        return file;
    }

    public string Save(CaptureRecord r)
    {
        var file = File(CapturesDir, r.Id);
        JsonFileStore.Save(file, r, GameJsonContext.Default.CaptureRecord);
        return file;
    }

    public IReadOnlyList<GameSessionRecord> LoadSessions() =>
        Load(SessionsDir, f => JsonFileStore.TryLoad(f, GameJsonContext.Default.GameSessionRecord))
            .OrderByDescending(r => r.StartedAt).ToList();

    public IReadOnlyList<CaptureRecord> LoadCaptures() =>
        Load(CapturesDir, f => JsonFileStore.TryLoad(f, GameJsonContext.Default.CaptureRecord))
            .OrderByDescending(r => r.StartedAt).ToList();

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
    }

    private static string File(string dir, string id) => Path.Combine(dir, Path.GetFileName(id) + ".json");

    private static IEnumerable<T> Load<T>(string dir, Func<string, T?> load) where T : class =>
        Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json").Select(load).OfType<T>() : [];
}
