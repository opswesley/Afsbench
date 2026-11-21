using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Sharing;

/// <summary>
/// Tudo que o AfsBench mediu num PC, num arquivo só (.afsbench), para guardar e comparar depois: o mesmo hardware com
/// HD e com SSD, antes e depois de trocar uma peça, outro PC. Sem números de série nem IDs de dispositivo.
/// </summary>
public sealed record ResultBundle(
    int Format, string Name, DateTimeOffset ExportedAt, HardwareInventory? Inventory,
    IReadOnlyList<BenchmarkResult> Benchmarks, IReadOnlyList<TestRecord> Tests,
    IReadOnlyList<GameSessionRecord> Sessions, IReadOnlyList<CaptureRecord> Captures)
{
    public const int CurrentFormat = 1;
    public const string Extension = ".afsbench";

    /// <summary>Monta o pacote, tirando números de série e IDs de dispositivo do inventário.</summary>
    public static ResultBundle Create(string name, DateTimeOffset now, HardwareInventory? inv, IReadOnlyList<BenchmarkResult> benchmarks,
        IReadOnlyList<TestRecord> tests, IReadOnlyList<GameSessionRecord> sessions, IReadOnlyList<CaptureRecord> captures) =>
        new(CurrentFormat, name.Trim(), now, inv is null ? null : inv with
        {
            Memory = [.. inv.Memory.Select(m => m with { SerialNumber = null })],
            Disks = [.. inv.Disks.Select(d => d with { SerialNumber = null })],
            Monitors = [.. inv.Monitors.Select(m => m with { SerialNumber = null })],
            Gpus = [.. inv.Gpus.Select(g => g with { PnpDeviceId = null })],
        }, benchmarks, tests, sessions, captures);
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(ResultBundle))]
internal sealed partial class BundleJsonContext : JsonSerializerContext;

/// <summary>
/// Exporta e importa pacotes. Os importados ficam guardados em %LocalAppData%\AfsBench\importados (uma cópia), então
/// o arquivo original pode ser apagado ou ficar num pendrive.
/// </summary>
public sealed class BundleStore(AppPaths paths)
{
    /// <summary>Arquivos maiores que isso não são pacotes do AfsBench (protege contra abrir algo errado).</summary>
    public const long MaxBytes = 50L << 20;

    public string ImportedDir => Path.Combine(paths.Root, "importados");

    public static string Write(ResultBundle bundle, string folder)
    {
        Directory.CreateDirectory(folder);
        var safe = string.Concat(bundle.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        var file = Path.Combine(folder, $"{(safe.Length == 0 ? "AfsBench" : safe)}_{bundle.ExportedAt.ToLocalTime():yyyy-MM-dd_HHmm}{ResultBundle.Extension}");
        File.WriteAllText(file, JsonSerializer.Serialize(bundle, BundleJsonContext.Default.ResultBundle));
        return file;
    }

    /// <summary>Lê um pacote; null se não for um pacote do AfsBench (ou de uma versão que esta não entende).</summary>
    public static ResultBundle? Read(string file)
    {
        try
        {
            if (new FileInfo(file).Length > MaxBytes)
                return null;
            var b = JsonSerializer.Deserialize(File.ReadAllText(file), BundleJsonContext.Default.ResultBundle);
            return b is { Format: > 0 and <= ResultBundle.CurrentFormat } && b.Name is not null
                ? b with { Benchmarks = b.Benchmarks ?? [], Tests = b.Tests ?? [], Sessions = b.Sessions ?? [], Captures = b.Captures ?? [] }
                : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Guarda uma cópia do pacote entre os importados; devolve o pacote ou null se o arquivo não servir.</summary>
    public ResultBundle? Import(string file)
    {
        if (Read(file) is not { } b)
            return null;
        Write(b, ImportedDir);
        return b;
    }

    public IReadOnlyList<(string File, ResultBundle Bundle)> Imported()
    {
        if (!Directory.Exists(ImportedDir))
            return [];
        return [.. Directory.GetFiles(ImportedDir, "*" + ResultBundle.Extension)
            .Select(f => (File: f, Bundle: Read(f)))
            .Where(x => x.Bundle is not null)
            .Select(x => (x.File, x.Bundle!))
            .OrderByDescending(x => x.Item2.ExportedAt)];
    }

    public void Delete(string file)
    {
        // Só apaga dentro da pasta dos importados.
        if (Path.GetDirectoryName(Path.GetFullPath(file))!.Equals(Path.GetFullPath(ImportedDir), StringComparison.OrdinalIgnoreCase))
            File.Delete(file);
    }
}

/// <summary>Uma linha da comparação: o mesmo teste ou jogo nas duas configurações.</summary>
public sealed record CompareRow(string Group, string Item, string Left, string Right, double? DiffPct, bool LowerIsBetter);

/// <summary>Compara duas configurações: última nota de cada benchmark (mesma unidade de disco) e FPS médio de cada jogo.</summary>
public static class BundleComparison
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static IReadOnlyList<CompareRow> Compare(ResultBundle left, ResultBundle right)
    {
        var rows = new List<CompareRow>();
        foreach (var def in BenchmarkCatalog.All)
        {
            var l = Last(left, def.Id);
            var r = Last(right, def.Id);
            if (l is null && r is null)
                continue;
            rows.Add(new CompareRow("Benchmarks", def.Name, Score(def, l), Score(def, r), Diff(l?.Score, r?.Score, def.LowerIsBetter), def.LowerIsBetter));
        }
        var games = left.Sessions.Concat(right.Sessions).Select(s => s.Game.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order();
        foreach (var game in games)
        {
            var l = AvgFps(left, game);
            var r = AvgFps(right, game);
            rows.Add(new CompareRow("Jogos (FPS médio)", game, Fps(l), Fps(r), Diff(l, r, false), false));
        }
        return rows;
    }

    private static BenchmarkResult? Last(ResultBundle b, string testId) =>
        b.Benchmarks.Where(x => x.TestId == testId && x.Score is not null).MaxBy(x => x.StartedAt);

    private static double? AvgFps(ResultBundle b, string game)
    {
        var mine = b.Sessions.Where(s => s.Game.Name.Equals(game, StringComparison.OrdinalIgnoreCase)).ToList();
        if (mine.Count == 0)
            return null;
        var secs = mine.Sum(s => s.Fps.Measured.TotalSeconds);
        return secs > 0 ? mine.Sum(s => s.Fps.Average * s.Fps.Measured.TotalSeconds) / secs : mine.Average(s => s.Fps.Average);
    }

    /// <summary>Quanto a direita é melhor que a esquerda, em %, já virado nos testes em que menos é melhor.</summary>
    private static double? Diff(double? left, double? right, bool lowerIsBetter)
    {
        if (left is not > 0 || right is not { } r)
            return null;
        var pct = (r - left.Value) / left.Value * 100;
        return lowerIsBetter ? -pct : pct;
    }

    private static string Score(BenchmarkDefinition def, BenchmarkResult? r) =>
        r?.Score is { } s ? (def.LowerIsBetter ? s.ToString("0.0", PtBr) : s.ToString("N0", PtBr)) + " " + def.Unit + (def.UsesDrive ? $" ({Drive(r.Config)})" : "") : "-";

    private static string Drive(string config) => config.LastIndexOf("unidade ", StringComparison.Ordinal) is var i and >= 0 ? config[(i + 8)..] : "unidade?";

    private static string Fps(double? v) => v is { } x ? Math.Round(x).ToString("0", PtBr) + " FPS" : "-";
}
