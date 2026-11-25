using System.Text.Json.Serialization;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Testing;

/// <summary>O último teste completo de memória (que rodou todas as passadas), para a tela mostrar depois.</summary>
public sealed record MemoryCheckRecord(DateTimeOffset EndedAt, int Passes, long Errors, long TestedBytes, TimeSpan Duration);

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(MemoryCheckRecord))]
internal sealed partial class MemoryCheckJsonContext : JsonSerializerContext;

/// <summary>Guarda só o último teste completo, num arquivo em %LocalAppData%\AfsBench.</summary>
public sealed class MemoryCheckStore(AppPaths paths)
{
    public string File => Path.Combine(paths.Root, "memoria-ultimo-teste.json");

    /// <summary>O último teste salvo, ou null sem arquivo ou com valores impossíveis (arquivo mexido ou de outra versão).</summary>
    public MemoryCheckRecord? Load() =>
        JsonFileStore.TryLoad(File, MemoryCheckJsonContext.Default.MemoryCheckRecord) is { Passes: >= 1 and <= 5, Errors: >= 0 } r
        && r.Duration >= TimeSpan.Zero && r.TestedBytes >= 0 ? r : null;

    public void Save(MemoryCheckRecord record) => JsonFileStore.Save(File, record, MemoryCheckJsonContext.Default.MemoryCheckRecord);
}
