using System.Globalization;
using System.Text.Json.Serialization;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Benchmarks;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(BenchmarkResult))]
internal sealed partial class BenchmarkJsonContext : JsonSerializerContext;

/// <summary>Um JSON por benchmark em %LocalAppData%\AfsBench\benchmarks.</summary>
public sealed class BenchmarkStore(AppPaths paths)
{
    public string Directory => Path.Combine(paths.Root, "benchmarks");

    public string Save(BenchmarkResult result)
    {
        var file = File(result.Id);
        JsonFileStore.Save(file, result, BenchmarkJsonContext.Default.BenchmarkResult);
        return file;
    }

    public IReadOnlyList<BenchmarkResult> LoadAll()
    {
        if (!System.IO.Directory.Exists(Directory))
            return [];
        return System.IO.Directory.GetFiles(Directory, "*.json")
            .Order()
            .Select(f => JsonFileStore.TryLoad(f, BenchmarkJsonContext.Default.BenchmarkResult))
            .OfType<BenchmarkResult>()
            .ToList();
    }

    /// <summary>Troca a anotação ("troquei a pasta térmica"). Vazia apaga.</summary>
    public BenchmarkResult? SetNote(string id, string? note)
    {
        if (JsonFileStore.TryLoad(File(id), BenchmarkJsonContext.Default.BenchmarkResult) is not { } r)
            return null;
        var clean = string.IsNullOrWhiteSpace(note) ? null : note.Trim() is var t && t.Length > AppSettings.MaxNoteLength ? t[..AppSettings.MaxNoteLength] : t;
        var updated = r with { Note = clean };
        Save(updated);
        return updated;
    }

    public void Delete(string id)
    {
        var file = File(id);
        if (System.IO.File.Exists(file))
            System.IO.File.Delete(file);
    }

    // O id vem do próprio programa (data + id do teste), mas o nome do arquivo nunca sai da pasta.
    private string File(string id) => Path.Combine(Directory, Path.GetFileName(id) + ".json");
}

public enum BenchmarkChange { Melhor, Pior, Igual }

/// <summary>Comparação com a vez anterior do mesmo teste: o que o Lucas quer ver ("melhorou ou piorou?").</summary>
public sealed record BenchmarkComparison(BenchmarkResult Previous, double ChangePct, BenchmarkChange Change)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Diferença mínima para dizer que mudou: abaixo disso é a variação normal entre execuções.</summary>
    public const double NoisePct = 3;

    public string Text
    {
        get
        {
            var when = Previous.StartedAt.ToLocalTime().ToString("dd/MM", PtBr);
            var pct = Math.Abs(ChangePct).ToString("0", PtBr);
            return Change switch
            {
                BenchmarkChange.Melhor => $"+{pct}% melhor que em {when}",
                BenchmarkChange.Pior => $"-{pct}% pior que em {when}",
                _ => $"Igual a {when} (diferença de {Math.Abs(ChangePct).ToString("0.#", PtBr)}%, dentro da variação normal)",
            };
        }
    }

    /// <summary>
    /// Resultado anterior com nota do mesmo teste e da mesma configuração (nos testes de disco, a mesma unidade).
    /// Ruído: 3% ou a variação medida, o que for maior. Em testes de tempo (menos é melhor), cair o tempo é melhorar.
    /// Estabilidade não compara: o tempo é o que a pessoa deixou rodar, não a força da peça.
    /// </summary>
    public static BenchmarkComparison? Of(BenchmarkResult current, IEnumerable<BenchmarkResult> history)
    {
        if (current.Score is not { } now || now <= 0 || BenchmarkCatalog.IsStability(current.TestId))
            return null;
        var previous = history
            .Where(h => h.TestId == current.TestId && h.Config == current.Config && h.Id != current.Id && h.Score is > 0
                        && h.StartedAt < current.StartedAt)
            .MaxBy(h => h.StartedAt);
        if (previous?.Score is not { } before)
            return null;
        var pct = (now - before) / before * 100;
        if (BenchmarkCatalog.Find(current.TestId)?.LowerIsBetter == true)
            pct = -pct;
        var noise = Math.Max(NoisePct, Math.Max(current.VariationPct ?? 0, previous.VariationPct ?? 0));
        var change = Math.Abs(pct) < noise ? BenchmarkChange.Igual : pct > 0 ? BenchmarkChange.Melhor : BenchmarkChange.Pior;
        return new BenchmarkComparison(previous, pct, change);
    }
}
