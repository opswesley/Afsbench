using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.App.Presentation;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;
using AfsBench.Core.Testing;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Tamanho do arquivo do teste de disco.</summary>
public sealed record DiskSizeChoice(long Mb, string Label)
{
    public override string ToString() => Label;
}

/// <summary>Unidade de disco para os testes de disco e de carregamento.</summary>
public sealed record DriveChoice(string Root, string Label)
{
    public override string ToString() => Label;

    /// <summary>Só a letra ("C:"), para a pílula. O nome inteiro fica na dica.</summary>
    public string Letter => Root.TrimEnd('\\');

    /// <summary>Unidades fixas e removíveis prontas, com pelo menos 2 GB livres (o teste de carregamento precisa de ~1,1 GB).</summary>
    public static IReadOnlyList<DriveChoice> List()
    {
        var list = new List<DriveChoice>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady || d.DriveType is not (DriveType.Fixed or DriveType.Removable) || d.TotalFreeSpace < (2L << 30))
                    continue;
                var name = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "" : $" {d.VolumeLabel}";
                var kind = d.DriveType == DriveType.Removable ? " (removível)" : "";
                list.Add(new DriveChoice(d.Name, $"{d.Name.TrimEnd('\\')}{name}{kind}"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return list;
    }
}

/// <summary>Uma linha da ficha do herói ("Núcleos", "8 núcleos, 16 threads").</summary>
public sealed record SpecRow(string Key, string Value);

/// <summary>
/// Um teste na lista da peça: a última nota, o histórico em linha e a variação desde a vez anterior. As Estabilidades
/// usam as mesmas linhas, com o tempo sem problema no lugar da nota.
/// </summary>
public sealed partial class BenchmarkRow : ObservableObject
{
    private static readonly Dictionary<string, string> Short = new(StringComparer.Ordinal)
    {
        [BenchmarkCatalog.CpuMulti.Id] = "Todos os núcleos",
        [BenchmarkCatalog.CpuSingle.Id] = "Um núcleo",
        [BenchmarkCatalog.CpuGame.Id] = "Processador em jogo",
        [BenchmarkCatalog.RamBandwidth.Id] = "Banda",
        [BenchmarkCatalog.RamLatency.Id] = "Latência",
        [BenchmarkCatalog.GpuScene.Id] = "Cena de jogo",
        [BenchmarkCatalog.GpuRt.Id] = "Ray tracing",
        [BenchmarkCatalog.Disk.Id] = "Leitura e escrita",
        [BenchmarkCatalog.MapLoad.Id] = "Carregamento de jogo",
    };

    // Linha de baixo das Estabilidades (como no modelo).
    private static readonly Dictionary<string, string> StabilityLine = new(StringComparer.Ordinal)
    {
        [BenchmarkCatalog.CpuStability.Id] = "todos os núcleos no máximo, sem limite de tempo: roda até você parar",
        [BenchmarkCatalog.RamStability.Id] = "procura erros em toda a RAM livre (o mesmo do teste de Memória RAM)",
        [BenchmarkCatalog.GpuStability.Id] = "placa de vídeo no máximo, sem limite de tempo: roda até você parar",
    };

    public BenchmarkRow(BenchmarkDefinition test)
    {
        Test = test;
        Config = IsStability ? StabilityLine.GetValueOrDefault(test.Id, test.Config) : ConfigFor(test.Config);
        RunText = RestText;
    }

    public BenchmarkDefinition Test { get; }
    public string Name => Test.Name;
    public string ShortName => Short.GetValueOrDefault(Test.Id) ?? (IsStability ? "Estabilidade" : Test.Name);
    public string Description => Test.Description;
    public bool UsesDrive => Test.UsesDrive;
    public bool IsDisk => Test == BenchmarkCatalog.Disk;
    public bool IsStability => BenchmarkCatalog.IsStability(Test.Id);

    /// <summary>Menos é melhor (latência, carregamento): no histórico em linha, melhorar sobe.</summary>
    public bool LowerIsBetter => Test.LowerIsBetter;
    public bool IsScored => !IsStability;

    /// <summary>Estabilidade sem limite de tempo (processador e placa): roda até Parar.</summary>
    public bool IsOpen => Test.Open;

    /// <summary>Estabilidade da memória: o teste completo, com duração.</summary>
    public bool IsMemoryStability => IsStability && !Test.Open;

    public static string Note => StabilityMilestones.Note;

    /// <summary>"Render 960x540, todas as threads, cerca de 2 min".</summary>
    [ObservableProperty] public partial string Config { get; set; }

    internal string ConfigFor(string config) => $"{config}, cerca de {Math.Ceiling(Test.Estimated.TotalMinutes):0} min";

    private string RestText => IsOpen ? "Iniciar" : IsMemoryStability ? $"Rodar ({Test.Estimated.TotalMinutes:0} min)" : "Rodar";

    [ObservableProperty] public partial string ScoreText { get; set; } = "-";
    [ObservableProperty] public partial string UnitText { get; set; } = "";
    [ObservableProperty] public partial string? WhenText { get; set; }

    /// <summary>A frase longa da comparação ("+3% melhor que em 12/11"), na dica e no histórico.</summary>
    [ObservableProperty] public partial string? ChangeText { get; set; }

    /// <summary>A variação curta da linha: "+3% desde a última", "igual à última" ou "primeira vez".</summary>
    [ObservableProperty] public partial string? ShortChange { get; set; }

    /// <summary>"Melhor", "Pior", "Igual" ou null (sem vez anterior): escolhe a cor na tela.</summary>
    [ObservableProperty] public partial string? ChangeKind { get; set; }

    /// <summary>"4 vezes".</summary>
    [ObservableProperty] public partial string CountText { get; set; } = "";

    /// <summary>As notas de cada vez, da mais antiga para a mais nova (histórico em linha).</summary>
    [ObservableProperty] public partial IReadOnlyList<double> HistoryPoints { get; set; } = [];

    [ObservableProperty] public partial bool Reliable { get; set; }
    [ObservableProperty] public partial bool IsNew { get; set; }
    [ObservableProperty] public partial bool IsSelected { get; set; }
    [ObservableProperty] public partial bool Blocked { get; set; }

    // Rodando agora: o botão vira Parar e só ele fica ligado.
    [ObservableProperty] public partial bool IsRunningNow { get; set; }
    [ObservableProperty] public partial bool CanPress { get; set; } = true;
    [ObservableProperty] public partial string RunText { get; set; }

    partial void OnIsRunningNowChanged(bool value) => RunText = value ? "Parar" : RestText;

    // Estabilidade: o selo ("42 min sem problema"), a linha de baixo e os minutos da barra dos marcos.
    [ObservableProperty] public partial string BadgeText { get; set; } = "ainda não rodou";
    [ObservableProperty] public partial bool BadgeOk { get; set; }
    [ObservableProperty] public partial bool BadgeBad { get; set; }
    [ObservableProperty] public partial string StabilitySub { get; set; } = "";
    [ObservableProperty] public partial double Minutes { get; set; }

    /// <summary>Memória: "0 erros em 2 vezes".</summary>
    [ObservableProperty] public partial string StabilityDetail { get; set; } = "";
}

/// <summary>Uma peça na tela: o desenho grande, a ficha e os testes dela (os de nota e a Estabilidade).</summary>
public sealed partial class BenchmarkPartView : ObservableObject
{
    public BenchmarkPartView(BenchmarkPart part, string name, string accentKey, IReadOnlyList<BenchmarkRow> tests, BenchmarkRow? stability)
    {
        Part = part;
        Name = name;
        AccentKey = accentKey;
        Tests = tests;
        Stability = stability;
        Rows = stability is null ? tests : [.. tests, stability];
        var minutes = tests.Sum(t => Math.Ceiling(t.Test.Estimated.TotalMinutes))
                      + (stability is { IsOpen: false } s ? Math.Ceiling(s.Test.Estimated.TotalMinutes) : 0);
        SummaryText = $"{Rows.Count} testes, cerca de {minutes:0} min" + (stability?.IsOpen == true ? " + a estabilidade, que roda até você parar" : "");
    }

    public BenchmarkPart Part { get; }
    public string Name { get; }

    /// <summary>A chave da cor da peça (Afs.Cpu, Afs.Ram, Afs.Gpu ou Afs.Disk).</summary>
    public string AccentKey { get; }

    /// <summary>Os testes de nota (o "Rodar os N testes de nota" roda só estes).</summary>
    public IReadOnlyList<BenchmarkRow> Tests { get; }
    public BenchmarkRow? Stability { get; }

    /// <summary>Os testes de nota e, por último, a Estabilidade.</summary>
    public IReadOnlyList<BenchmarkRow> Rows { get; }

    public bool IsDisk => Part == BenchmarkPart.Disco;
    public string RunPartText => $"Rodar só os {Tests.Count} testes de nota desta peça";
    public string SummaryText { get; }

    [ObservableProperty] public partial string Model { get; set; } = Units.NoReading;
    [ObservableProperty] public partial IReadOnlyList<SpecRow> Spec { get; set; } = [];
    [ObservableProperty] public partial bool IsSelected { get; set; }
}

/// <summary>Uma execução no histórico do teste escolhido.</summary>
public sealed partial class BenchmarkHistoryRow(BenchmarkResult result, BenchmarkComparison? comparison, Action<BenchmarkHistoryRow, string?> noteChanged)
    : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public BenchmarkResult Result { get; private set; } = result;
    public string Date => Result.StartedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", PtBr);
    public string ScoreText => BenchmarkCatalog.IsStability(Result.TestId) ? StabilityMilestones.Summary(Result)
        : Result.Score is { } s ? $"{BenchmarksViewModel.Score(Result.TestId, s)} {BenchmarkCatalog.Find(Result.TestId)?.Unit}".Trim() : OutcomeText;
    public string Config => Result.Config;
    public string OutcomeText => Result.Outcome switch
    {
        nameof(TestOutcome.Abortado) => "Parado por segurança",
        nameof(TestOutcome.Interrompido) => "Parado por você",
        nameof(TestOutcome.Erro) => "Não rodou",
        _ => "",
    };
    public string Details => BenchmarkCatalog.IsStability(Result.TestId)
        ? string.Join(", ", new[]
        {
            Result.CpuMaxC is { } c ? $"processador até {Units.Format(c, "°C")}" : null,
            Result.GpuMaxC is { } g ? $"placa até {Units.Format(g, "°C")}" : null,
        }.Where(x => x is not null))
        : Result.Score is null
        ? Result.Reason ?? ""
        : string.Join(", ", new[]
        {
            Result.Reliable ? "Confiável" : $"Variou {Result.VariationPct?.ToString("0.#", PtBr)}% entre passadas",
            Result.CpuMaxC is { } cpu ? $"CPU até {Units.Format(cpu, "°C")}" : null,
            Result.GpuMaxC is { } gpu && Result.Gpu is not null ? $"GPU até {Units.Format(gpu, "°C")}" : null,
        }.Where(x => x is not null));
    /// <summary>Avisos por regra: o que pode ter atrapalhado a nota (calor, variação, parada por segurança).</summary>
    public IReadOnlyList<string> Hints { get; init; } = [];
    public bool HasHints => Hints.Count > 0;
    public string HintsLine => "Atenção: " + string.Join(" ", Hints);
    public string HintsText => string.Join("\n", Hints.Select(h => "• " + h));

    /// <summary>Botão e resposta da IA deste resultado (null = sem IA).</summary>
    public AiExplainState? Ai { get; init; }

    public string? ChangeText => comparison?.Text;
    public string? ChangeKind => comparison?.Change.ToString();

    [ObservableProperty] public partial string? Note { get; set; } = result.Note;

    partial void OnNoteChanged(string? value) => noteChanged(this, value);
}
