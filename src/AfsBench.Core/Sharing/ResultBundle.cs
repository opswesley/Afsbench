using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;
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

    /// <summary>Nome mais comprido que isso é cortado (vem de fora e vira nome de arquivo e título na tela).</summary>
    public const int MaxNameLength = 60;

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
/// Exporta e importa pacotes. As situações guardadas neste PC ficam em %LocalAppData%\AfsBench\guardados e os
/// importados em %LocalAppData%\AfsBench\importados (uma cópia), então o arquivo original pode ser apagado ou ficar
/// num pendrive.
/// </summary>
public sealed class BundleStore(AppPaths paths)
{
    /// <summary>Arquivos maiores que isso não são pacotes do AfsBench (protege contra abrir algo errado).</summary>
    public const long MaxBytes = 50L << 20;

    public string ImportedDir => Path.Combine(paths.Root, "importados");

    /// <summary>Situações guardadas neste PC pelo botão "Guardar situação de agora".</summary>
    public string SavedDir => Path.Combine(paths.Root, "guardados");

    /// <summary>Grava o pacote na pasta. O nome do arquivo sai do nome do pacote só com letras seguras, sempre dentro da pasta.</summary>
    public static string Write(ResultBundle bundle, string folder)
    {
        Directory.CreateDirectory(folder);
        var invalid = Path.GetInvalidFileNameChars();
        var safe = string.Concat(bundle.Name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c)).Trim().TrimStart('.');
        if (safe.Length > ResultBundle.MaxNameLength)
            safe = safe[..ResultBundle.MaxNameLength];
        var stem = $"{(safe.Length == 0 ? "AfsBench" : safe)}_{bundle.ExportedAt.ToLocalTime().ToString("yyyy-MM-dd_HHmm", System.Globalization.CultureInfo.InvariantCulture)}";
        var json = JsonSerializer.Serialize(bundle, BundleJsonContext.Default.ResultBundle);
        // Grava à parte e só então põe o nome final: se faltar energia, não sobra um pacote pela metade.
        var temp = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");
        // Dois pacotes com o mesmo nome no mesmo minuto: o segundo ganha " (2)" em vez de apagar o primeiro.
        try
        {
            File.WriteAllText(temp, json);
            for (var n = 1; ; n++)
            {
                var file = Path.Combine(folder, (n == 1 ? stem : $"{stem} ({n})") + ResultBundle.Extension);
                try
                {
                    File.Move(temp, file);
                    return file;
                }
                catch (IOException) when (File.Exists(file) && n < 1000) { }
            }
        }
        finally
        {
            try { File.Delete(temp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// Lê um pacote; null se não for um pacote do AfsBench (ou de uma versão que esta não entende). O arquivo vem de
    /// fora: listas com buracos, textos enormes e números absurdos são limpos aqui, antes de chegar na tela.
    /// </summary>
    public static ResultBundle? Read(string file)
    {
        try
        {
            if (new FileInfo(file).Length > MaxBytes)
                return null;
            return Clean(JsonSerializer.Deserialize(File.ReadAllText(file), BundleJsonContext.Default.ResultBundle));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException
                                       or ArgumentException or FormatException or InvalidOperationException or OverflowException)
        {
            return null;
        }
    }

    /// <summary>Guarda uma cópia do pacote entre os importados; devolve o pacote ou null se o arquivo não servir.</summary>
    public ResultBundle? Import(string file)
    {
        if (Read(file) is not { } b)
            return null;
        // O mesmo pacote (mesmo nome e mesma hora) já está na lista: não duplica.
        if (!Saved().Concat(Imported()).Any(x => Same(x.Bundle, b)))
            Write(b, ImportedDir);
        return b;
    }

    /// <summary>Guarda a situação deste PC na lista; devolve o arquivo.</summary>
    public string Save(ResultBundle bundle) => Write(bundle, SavedDir);

    public IReadOnlyList<(string File, ResultBundle Bundle)> Imported() => List(ImportedDir);

    public IReadOnlyList<(string File, ResultBundle Bundle)> Saved() => List(SavedDir);

    public static bool Same(ResultBundle a, ResultBundle b) => a.Name == b.Name && a.ExportedAt == b.ExportedAt;

    private static IReadOnlyList<(string File, ResultBundle Bundle)> List(string dir)
    {
        if (!Directory.Exists(dir))
            return [];
        return [.. Directory.GetFiles(dir, "*" + ResultBundle.Extension)
            .Select(f => (File: f, Bundle: Read(f)))
            .Where(x => x.Bundle is not null)
            .Select(x => (x.File, x.Bundle!))
            .OrderByDescending(x => x.Item2.ExportedAt)];
    }

    public void Delete(string file)
    {
        // Só apaga dentro das pastas dos guardados e dos importados.
        var dir = Path.GetDirectoryName(Path.GetFullPath(file))!;
        if (dir.Equals(Path.GetFullPath(ImportedDir), StringComparison.OrdinalIgnoreCase) || dir.Equals(Path.GetFullPath(SavedDir), StringComparison.OrdinalIgnoreCase))
            File.Delete(file);
    }

    // Limites do que é de verdade: notas e FPS fora disso são lixo do arquivo.
    private const double MaxScore = 1e9;
    private const double MaxFps = 5000;
    private const long MaxBytesPart = 1L << 50;

    private static ResultBundle? Clean(ResultBundle? b)
    {
        if (b is not { Format: > 0 and <= ResultBundle.CurrentFormat } || string.IsNullOrWhiteSpace(b.Name) || b.ExportedAt.Year is < 2000 or > 2200)
            return null;
        var name = Text(b.Name, ResultBundle.MaxNameLength);
        if (name.Length == 0)
            return null;
        return b with
        {
            Name = name,
            Inventory = CleanInventory(b.Inventory),
            Benchmarks = [.. (b.Benchmarks ?? []).Where(x => x?.TestId is not null).Select(x => x with
            {
                Id = Text(x.Id, 80),
                TestId = Text(x.TestId, 60),
                Name = Text(x.Name, 120),
                Config = Text(x.Config, 200),
                Outcome = Text(x.Outcome, 40),
                Reason = Opt(x.Reason, 300),
                Note = Opt(x.Note, 300),
                Cpu = Opt(x.Cpu, 100),
                Gpu = Opt(x.Gpu, 100),
                EndedAt = NotBefore(x.EndedAt, x.StartedAt),
                VariationPct = Finite(x.VariationPct),
                CpuMaxC = Finite(x.CpuMaxC),
                GpuMaxC = Finite(x.GpuMaxC),
                Passes = [.. (x.Passes ?? []).Where(double.IsFinite)],
                Score = x.Score is { } s && double.IsFinite(s) && s >= 0 && s <= MaxScore ? s : null,
                Details = x.Details?.Where(d => d.Key is not null && double.IsFinite(d.Value)).Take(50)
                    .GroupBy(d => Text(d.Key, 60)).ToDictionary(g => g.Key, g => g.First().Value),
            })],
            Tests = [.. (b.Tests ?? []).Where(x => x is not null).Select(x => x with
            {
                ProfileId = Text(x.ProfileId, 60),
                Profile = Text(x.Profile, 100),
                Outcome = Text(x.Outcome, 40),
                Reason = Opt(x.Reason, 300),
                EndedAt = NotBefore(x.EndedAt, x.StartedAt),
                CpuLimitC = Finite(x.CpuLimitC) ?? 0,
                GpuLimitC = Finite(x.GpuLimitC) ?? 0,
                CpuTjMax = Finite(x.CpuTjMax),
                CpuErrors = Math.Clamp(x.CpuErrors, 0, int.MaxValue),
                MemoryErrors = Math.Clamp(x.MemoryErrors, 0, int.MaxValue),
                HardwareErrors = Math.Clamp(x.HardwareErrors, 0, 1_000_000),
                FpsMin = Finite(x.FpsMin),
                FpsAverage = Finite(x.FpsAverage),
                FpsMax = Finite(x.FpsMax),
                OnePercentLow = Finite(x.OnePercentLow),
                PointOnePercentLow = Finite(x.PointOnePercentLow),
                Metrics = Metrics(x.Metrics),
            })],
            Sessions = [.. (b.Sessions ?? []).Where(x => x is not null && Game(x.Game) && Fps(x.Fps)).Select(x => x with
            {
                Id = Text(x.Id, 80),
                Game = CleanGame(x.Game),
                Cpu = Opt(x.Cpu, 100),
                Gpu = Opt(x.Gpu, 100),
                Fps = CleanFps(x.Fps),
                EndedAt = NotBefore(x.EndedAt, x.StartedAt),
                RamHogs = x.RamHogs is null ? null : [.. x.RamHogs.Where(h => h is not null)
                    .Select(h => new ProcessMemory(Text(h.Name, 60), Math.Clamp(h.Mb, 0, 1 << 24), Math.Clamp(h.Count, 0, 10_000)))
                    .Where(h => h.Name.Length > 0).Take(20)],
                Metrics = Metrics(x.Metrics),
                Bottlenecks = x.Bottlenecks is null ? null : [.. x.Bottlenecks.Select(t => Text(t, 200)).Where(t => t.Length > 0).Take(20)],
            })],
            Captures = [.. (b.Captures ?? []).Where(x => x is not null && Game(x.Game) && Fps(x.Fps)).Select(x => x with
            {
                Id = Text(x.Id, 80),
                Game = CleanGame(x.Game),
                Note = Opt(x.Note, 300),
                Cpu = Opt(x.Cpu, 100),
                Gpu = Opt(x.Gpu, 100),
                EndedAt = NotBefore(x.EndedAt, x.StartedAt),
                Fps = CleanFps(x.Fps),
            })],
        };
    }

    private static GameInfo CleanGame(GameInfo g) => g with
    {
        Name = Text(g.Name, 100), ExeName = Text(g.ExeName, 100),
        Width = Range(g.Width, 100_000), Height = Range(g.Height, 100_000), RefreshHz = Range(g.RefreshHz, 2000),
        MaxRefreshHz = Range(g.MaxRefreshHz, 2000), DesktopRefreshHz = Range(g.DesktopRefreshHz, 2000),
    };

    private static int? Range(int? v, int max) => v is { } x && x > 0 && x <= max ? x : null;

    private static double? Finite(double? v) => v is { } x && double.IsFinite(x) && Math.Abs(x) <= MaxScore ? x : null;

    private static DateTimeOffset NotBefore(DateTimeOffset end, DateTimeOffset start) => end < start ? start : end;

    private static IReadOnlyList<MetricRecord> Metrics(IReadOnlyList<MetricRecord>? list) =>
        [.. (list ?? []).Where(m => m is not null)
            .Select(m => m with { Metric = Text(m.Metric, 40), Min = Finite(m.Min), Average = Finite(m.Average), Max = Finite(m.Max) })
            .Where(m => m.Metric.Length > 0).Take(100)];

    /// <summary>Texto opcional de fora: limpo como <see cref="Text"/>; vazio vira null.</summary>
    private static string? Opt(string? s, int max) => Text(s, max) is { Length: > 0 } t ? t : null;

    private static bool Game(GameInfo? g) => !string.IsNullOrWhiteSpace(g?.Name) && Text(g.Name, 100).Length > 0;

    private static bool Fps(FpsSummary? f) => f is not null && double.IsFinite(f.Average) && f.Average is > 0 and < MaxFps;

    private static FpsSummary CleanFps(FpsSummary f) => f with
    {
        OnePercentLow = double.IsFinite(f.OnePercentLow) && f.OnePercentLow is > 0 and < MaxFps ? f.OnePercentLow : 0,
        PointOnePercentLow = double.IsFinite(f.PointOnePercentLow) && f.PointOnePercentLow is > 0 and < MaxFps ? f.PointOnePercentLow : 0,
        Min = double.IsFinite(f.Min) && f.Min is >= 0 and < MaxFps ? f.Min : 0,
        Max = double.IsFinite(f.Max) && f.Max is >= 0 and < MaxFps ? f.Max : 0,
        Measured = f.Measured > TimeSpan.Zero && f.Measured < TimeSpan.FromDays(7) ? f.Measured : TimeSpan.Zero,
    };

    private static HardwareInventory? CleanInventory(HardwareInventory? inv)
    {
        if (inv is null)
            return null;
        static long? Bytes(long? v) => v is > 0 and <= MaxBytesPart ? v : null;
        static int? Mts(int? v) => v is > 0 and <= 20000 ? v : null;
        var os = inv.Os;
        var board = inv.Board;
        // Números de série e IDs de dispositivo saem também aqui: um pacote feito à mão (ou por outro programa) pode trazê-los.
        return inv with
        {
            Os = new OsInfo(Text(os?.Name, 100), Text(os?.Version, 40), Text(os?.Build, 40), Text(os?.Architecture, 20)),
            Board = new MotherboardInfo(Opt(board?.Manufacturer, 100), Opt(board?.Model, 100), Opt(board?.BiosVendor, 100),
                Opt(board?.BiosVersion, 60), board?.BiosDate),
            Cpus = [.. (inv.Cpus ?? []).Where(c => !string.IsNullOrWhiteSpace(c?.Name)).Select(c => c with
            {
                Name = Text(c.Name, 100), Manufacturer = Opt(c.Manufacturer, 60), Socket = Opt(c.Socket, 40),
                Cores = Math.Clamp(c.Cores, 0, 4096), Threads = Math.Clamp(c.Threads, 0, 8192),
                BaseClockMhz = Range(c.BaseClockMhz, 100_000), MaxClockMhz = Range(c.MaxClockMhz, 100_000),
                L2CacheKb = Range(c.L2CacheKb, 1 << 24), L3CacheKb = Range(c.L3CacheKb, 1 << 24),
                InstructionSets = [.. (c.InstructionSets ?? []).Select(s => Text(s, 20)).Where(s => s.Length > 0).Take(100)],
            })],
            Memory = [.. (inv.Memory ?? []).Where(m => m is not null).Select(m => m with
            {
                CapacityBytes = Bytes(m.CapacityBytes) ?? 0, SpeedMts = Mts(m.SpeedMts), ConfiguredSpeedMts = Mts(m.ConfiguredSpeedMts),
                Type = Opt(m.Type, 20), Slot = Opt(m.Slot, 40), Manufacturer = Opt(m.Manufacturer, 60), PartNumber = Opt(m.PartNumber, 60),
                SerialNumber = null,
            })],
            Disks = [.. (inv.Disks ?? []).Where(d => !string.IsNullOrWhiteSpace(d?.Model)).Select(d => d with
            {
                Model = Text(d.Model, 100), SizeBytes = Bytes(d.SizeBytes) ?? 0, SerialNumber = null,
                MediaType = Opt(d.MediaType, 20), BusType = Opt(d.BusType, 20), HealthStatus = Opt(d.HealthStatus, 40),
            })],
            Gpus = [.. (inv.Gpus ?? []).Where(g => !string.IsNullOrWhiteSpace(g?.Name)).Select(g => g with
            {
                Name = Text(g.Name, 100), VramBytes = Bytes(g.VramBytes), PnpDeviceId = null, DriverVersion = Opt(g.DriverVersion, 40),
            })],
            Monitors = [.. (inv.Monitors ?? []).Where(m => m is not null).Select(m => m with
            {
                Manufacturer = Opt(m.Manufacturer, 60), Model = Opt(m.Model, 100), AdapterName = Opt(m.AdapterName, 100), SerialNumber = null,
                Width = Math.Clamp(m.Width, 0, 100_000), Height = Math.Clamp(m.Height, 0, 100_000),
                CurrentRefreshHz = Math.Clamp(m.CurrentRefreshHz, 0, 2000), MaxRefreshHz = Math.Clamp(m.MaxRefreshHz, 0, 2000),
            })],
            FailedSections = [.. (inv.FailedSections ?? []).Select(s => Text(s, 60)).Where(s => s.Length > 0)],
        };
    }

    /// <summary>Texto de fora: sem caracteres de controle, sem espaço sobrando, no máximo <paramref name="max"/> letras.</summary>
    private static string Text(string? s, int max)
    {
        var clean = string.Join(' ', new string((s ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > max ? clean[..max].TrimEnd() : clean;
    }
}

/// <summary>
/// Uma linha da comparação: o mesmo teste ou jogo nas duas configurações. <see cref="Part"/> diz a peça (cpu, ram,
/// gpu, disk ou game), <see cref="Label"/> o nome curto da tela e os números vêm separados da unidade.
/// </summary>
public sealed record CompareRow(string Group, string Item, string Left, string Right, double? DiffPct, bool LowerIsBetter)
{
    public string Part { get; init; } = "";
    public string Label { get; init; } = "";
    public double? LeftValue { get; init; }
    public double? RightValue { get; init; }
    public string LeftNumber { get; init; } = "-";
    public string RightNumber { get; init; } = "-";
    public string Unit { get; init; } = "";

    /// <summary>Unidade de disco onde o teste rodou (C:, Z:), nos testes de disco.</summary>
    public string? LeftNote { get; init; }
    public string? RightNote { get; init; }
}

/// <summary>
/// Compara duas configurações: última nota de cada benchmark (com a unidade de disco) e, de cada jogo, o FPS médio e o
/// 1% mais baixo (média pelo tempo de cada partida).
/// </summary>
public static class BundleComparison
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Nome da peça na tela, na ordem dela.</summary>
    public static readonly IReadOnlyDictionary<string, string> PartNames = new Dictionary<string, string>
    {
        ["cpu"] = "Processador", ["ram"] = "Memória RAM", ["gpu"] = "Placa de vídeo", ["disk"] = "Disco", ["game"] = "Jogos",
    };

    private static readonly Dictionary<string, string> Short = new(StringComparer.Ordinal)
    {
        [BenchmarkCatalog.CpuMulti.Id] = "Vários núcleos",
        [BenchmarkCatalog.CpuSingle.Id] = "Um núcleo",
        [BenchmarkCatalog.CpuGame.Id] = "Jogo (física e IA)",
        [BenchmarkCatalog.RamBandwidth.Id] = "Banda",
        [BenchmarkCatalog.RamLatency.Id] = "Latência",
        [BenchmarkCatalog.GpuScene.Id] = "Cena de jogo",
        [BenchmarkCatalog.GpuRt.Id] = "Ray tracing",
        [BenchmarkCatalog.Disk.Id] = "Leitura e escrita",
        [BenchmarkCatalog.MapLoad.Id] = "Carregamento de jogo",
    };

    private static string PartOf(BenchmarkPart p) => p switch
    {
        BenchmarkPart.Cpu => "cpu",
        BenchmarkPart.Memoria => "ram",
        BenchmarkPart.Gpu => "gpu",
        _ => "disk",
    };

    public static IReadOnlyList<CompareRow> Compare(ResultBundle left, ResultBundle right)
    {
        var rows = new List<CompareRow>();
        foreach (var def in BenchmarkCatalog.All)
        {
            var l = Last(left, def.Id);
            var r = Last(right, def.Id);
            if (l is null && r is null)
                continue;
            var part = PartOf(def.Part);
            rows.Add(new CompareRow(PartNames[part], def.Name, Score(def, l), Score(def, r), Diff(l?.Score, r?.Score, def.LowerIsBetter), def.LowerIsBetter)
            {
                Part = part,
                Label = Short.GetValueOrDefault(def.Id) ?? def.Name,
                LeftValue = l?.Score,
                RightValue = r?.Score,
                LeftNumber = Number(def, l?.Score),
                RightNumber = Number(def, r?.Score),
                Unit = def.Unit,
                LeftNote = def.UsesDrive && l is not null ? Drive(l.Config) : null,
                RightNote = def.UsesDrive && r is not null ? Drive(r.Config) : null,
            });
        }
        var games = left.Sessions.Concat(right.Sessions).Select(s => s.Game.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);
        foreach (var game in games)
        {
            foreach (var (what, pick) in new (string, Func<FpsSummary, double>)[] { ("FPS médio", f => f.Average), ("1% mais baixo", f => f.OnePercentLow) })
            {
                var l = Fps(left, game, pick);
                var r = Fps(right, game, pick);
                var item = $"{game}, {what}";
                rows.Add(new CompareRow(PartNames["game"], item, FpsText(l), FpsText(r), Diff(l, r, false), false)
                {
                    Part = "game",
                    Label = item,
                    LeftValue = l,
                    RightValue = r,
                    LeftNumber = FpsNumber(l),
                    RightNumber = FpsNumber(r),
                    Unit = "FPS",
                });
            }
        }
        return rows;
    }

    private static BenchmarkResult? Last(ResultBundle b, string testId) =>
        b.Benchmarks.Where(x => x.TestId == testId && x.Score is not null).MaxBy(x => x.StartedAt);

    /// <summary>Média do número escolhido pelo tempo de cada partida; partidas sem esse número (0) ficam de fora.</summary>
    private static double? Fps(ResultBundle b, string game, Func<FpsSummary, double> pick)
    {
        var mine = b.Sessions.Where(s => s.Game.Name.Equals(game, StringComparison.OrdinalIgnoreCase) && pick(s.Fps) > 0).ToList();
        if (mine.Count == 0)
            return null;
        var secs = mine.Sum(s => s.Fps.Measured.TotalSeconds);
        return secs > 0 ? mine.Sum(s => pick(s.Fps) * s.Fps.Measured.TotalSeconds) / secs : mine.Average(s => pick(s.Fps));
    }

    /// <summary>Quanto a direita é melhor que a esquerda, em %, já virado nos testes em que menos é melhor.</summary>
    private static double? Diff(double? left, double? right, bool lowerIsBetter)
    {
        if (left is not > 0 || right is not { } r)
            return null;
        var pct = (r - left.Value) / left.Value * 100;
        return lowerIsBetter ? -pct : pct;
    }

    // Uma casa onde o número é pequeno (segundos, ns, GB/s); inteiro com ponto de milhar nos pontos.
    private static string Number(BenchmarkDefinition def, double? v) =>
        v is not { } s ? "-" : s.ToString(def.LowerIsBetter || def.Unit == "GB/s" ? "N1" : "N0", PtBr);

    private static string Score(BenchmarkDefinition def, BenchmarkResult? r) =>
        r?.Score is { } s ? Number(def, s) + " " + def.Unit + (def.UsesDrive ? $" ({Drive(r.Config)})" : "") : "-";

    private static string Drive(string? config) => (config ?? "").LastIndexOf("unidade ", StringComparison.Ordinal) is var i and >= 0
        ? config![(i + 8)..] : "unidade?";

    private static string FpsNumber(double? v) => v is { } x ? Math.Round(x).ToString("0", PtBr) : "-";

    private static string FpsText(double? v) => v is { } x ? FpsNumber(x) + " FPS" : "-";
}

/// <summary>
/// As 4 peças de uma situação, do jeito curto do topo de Resultados ("Xeon E5-2667 v4", "24 GB DDR4 2400",
/// "RTX 5060 8 GB", "SSD Gigabyte 480 GB +2"), e qual mudou de uma para a outra.
/// </summary>
public sealed record SituationParts(string Cpu, string Ram, string Gpu, string Disk, string DiskAll)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static SituationParts From(HardwareInventory? inv)
    {
        var none = Units.NoReading;
        var cpu = inv?.Cpus.FirstOrDefault() is { } c ? HomeSummary.CpuTitle(c.Name) : none;

        var mem = inv?.Memory.Where(m => m.CapacityBytes > 0).ToList() ?? [];
        var ram = none;
        if (mem.Count > 0)
        {
            var type = mem.Select(m => m.Type).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
            var speed = mem.Select(m => m.ConfiguredSpeedMts).Where(s => s is > 0).DefaultIfEmpty(null).Min();
            ram = string.Join(' ', new[] { Units.FormatBytes(mem.Sum(m => m.CapacityBytes)), type, speed?.ToString(PtBr) }.Where(s => !string.IsNullOrWhiteSpace(s)));
        }

        var gpuInfo = MachineArtSpec.Dedicated(inv) ?? inv?.Gpus.FirstOrDefault();
        var gpu = gpuInfo is null ? none
            : FpsEstimator.ShortGpuName(gpuInfo.Name) + (gpuInfo.VramBytes is > 0 && !PartArtSpec.Gpu(gpuInfo.Name, gpuInfo.VramBytes).Integrated
                ? " " + Units.FormatBytes(gpuInfo.VramBytes) : "");

        var disks = inv?.Disks ?? [];
        var main = disks.Where(d => d.BusType != "USB").OrderBy(Rank).FirstOrDefault() ?? disks.FirstOrDefault();
        var disk = main is null ? none : DiskName(main) + (disks.Count > 1 ? $" +{disks.Count - 1}" : "");
        var all = disks.Count == 0 ? none : string.Join(", ", disks.Select(DiskName));
        return new(cpu, ram, gpu, disk, all);
    }

    /// <summary>Processador, memória, placa de vídeo e disco: true no que é diferente da outra situação (as duas com leitura).</summary>
    public bool[] Changed(SituationParts other)
    {
        static bool Diff(string a, string b) => a != Units.NoReading && b != Units.NoReading && a != b;
        return [Diff(Cpu, other.Cpu), Diff(Ram, other.Ram), Diff(Gpu, other.Gpu), Diff(DiskAll, other.DiskAll)];
    }

    // NVMe, depois SSD, depois HD.
    private static int Rank(DiskInfo d) => d.BusType == "NVMe" ? 0 : d.MediaType == "SSD" ? 1 : d.MediaType == "HDD" ? 2 : 3;

    private static string DiskName(DiskInfo d)
    {
        var media = d.BusType switch
        {
            "NVMe" => "SSD NVMe",
            "USB" => d.MediaType == "SSD" ? "SSD externo" : "HD externo",
            _ => d.MediaType switch { "SSD" => "SSD", "HDD" => "HD", _ => "Disco" },
        };
        return string.Join(' ', new[] { media, Brand(d.Model), Size(d.SizeBytes) }.Where(s => s.Length > 0));
    }

    private static readonly (string Prefix, string Brand)[] Brands =
    [
        ("WDC", "WD"), ("WD", "WD"), ("GIGABYTE", "Gigabyte"), ("SAMSUNG", "Samsung"), ("KINGSTON", "Kingston"), ("CRUCIAL", "Crucial"),
        ("TOSHIBA", "Toshiba"), ("HGST", "HGST"), ("SANDISK", "SanDisk"), ("ADATA", "ADATA"), ("SEAGATE", "Seagate"), ("HITACHI", "Hitachi"),
        ("INTEL", "Intel"), ("LEXAR", "Lexar"), ("KINGSPEC", "KingSpec"), ("NETAC", "Netac"), ("HIKSEMI", "Hiksemi"), ("MSI", "MSI"),
    ];

    /// <summary>Marca pelo começo do modelo ("ST2000DM008" é Seagate, "CT500" é Crucial); sem marca conhecida, nada.</summary>
    private static string Brand(string model)
    {
        var first = model.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToUpperInvariant() ?? "";
        if (first.Length > 2 && first.StartsWith("ST", StringComparison.Ordinal) && char.IsAsciiDigit(first[2]))
            return "Seagate";
        if (first.Length > 2 && first.StartsWith("CT", StringComparison.Ordinal) && char.IsAsciiDigit(first[2]))
            return "Crucial";
        return Brands.FirstOrDefault(b => first == b.Prefix || (b.Prefix.Length > 2 && first.StartsWith(b.Prefix, StringComparison.Ordinal))).Brand ?? "";
    }

    /// <summary>Tamanho como vem na caixa (480 GB, 2 TB), em mil e não em 1024.</summary>
    private static string Size(long bytes) => bytes <= 0 ? ""
        : bytes >= 1_000_000_000_000 ? (bytes / 1e12).ToString("0.#", PtBr) + " TB"
        : (bytes / 1e9).ToString("0", PtBr) + " GB";
}
