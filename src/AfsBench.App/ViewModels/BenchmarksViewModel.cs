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
    public string? ChangeText => comparison?.Text;
    public string? ChangeKind => comparison?.Change.ToString();

    [ObservableProperty] public partial string? Note { get; set; } = result.Note;

    partial void OnNoteChanged(string? value) => noteChanged(this, value);
}

/// <summary>
/// Benchmarks (docs/design-salvo/benchmarks/benchmarks-C.html): à esquerda o desenho grande da peça, a ficha e as
/// 4 miniaturas; à direita os testes da peça (nota grande, histórico em linha, variação e Rodar), a Estabilidade com
/// os marcos e o histórico do teste escolhido.
/// </summary>
public sealed partial class BenchmarksViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Pontos do histórico em linha: as últimas vezes.</summary>
    public const int HistoryPointsMax = 12;

    private readonly BenchmarkRunner runner;
    private readonly BenchmarkStore store;
    private readonly Func<BenchmarkDefinition, string?, long, IBenchmarkEngine> engineFor;
    private readonly Func<GuardLimits> limits;
    private readonly Func<(string? Cpu, string? Gpu)> parts;
    private readonly Func<bool> gpuProtected;
    private readonly Func<bool> busyElsewhere;
    private readonly Action<Action> post;
    private CancellationTokenSource? cts;
    private List<BenchmarkResult> history = [];
    private StabilityRunner? stability;
    private Task<BenchmarkResult>? stabilityTask;
    private BenchmarkRow? stabilityRow;
    private string? savedId;
    private DateTimeOffset stabilityStartedAt;
    // O fechamento do programa já gravou esta Estabilidade (inteira ou só o tempo até ali): o fim atrasado não grava de novo.
    private bool stabilityClosed;
    private BenchmarkResult? deleted;
    private ITimer? undoTimer;

    /// <summary>Cada resultado terminado (para o log).</summary>
    public event Action<BenchmarkResult>? Finished;

    public BenchmarksViewModel(BenchmarkRunner runner, BenchmarkStore store, Func<BenchmarkDefinition, string?, long, IBenchmarkEngine> engineFor,
        Func<GuardLimits> limits, Func<(string? Cpu, string? Gpu)> parts, Func<bool> gpuProtected, Func<bool> busyElsewhere, Action<Action> post,
        IReadOnlyList<DriveChoice>? drives = null)
    {
        this.runner = runner;
        this.store = store;
        this.engineFor = engineFor;
        this.limits = limits;
        this.parts = parts;
        this.gpuProtected = gpuProtected;
        this.busyElsewhere = busyElsewhere;
        this.post = post;
        Drives = drives ?? DriveChoice.List();
        Rows = [.. BenchmarkCatalog.All.Select(d => new BenchmarkRow(d))];
        StabilityRows = [.. BenchmarkCatalog.Stability.Select(d => new BenchmarkRow(d))];
        BenchmarkRow[] Of(BenchmarkPart p) => [.. Rows.Where(r => r.Test.Part == p)];
        BenchmarkRow? StabilityOf(BenchmarkPart p) => StabilityRows.FirstOrDefault(r => r.Test.Part == p);
        Parts =
        [
            new(BenchmarkPart.Cpu, "Processador", "Afs.Cpu", Of(BenchmarkPart.Cpu), StabilityOf(BenchmarkPart.Cpu)),
            new(BenchmarkPart.Memoria, "Memória RAM", "Afs.Ram", Of(BenchmarkPart.Memoria), StabilityOf(BenchmarkPart.Memoria)),
            new(BenchmarkPart.Gpu, "Placa de vídeo", "Afs.Gpu", Of(BenchmarkPart.Gpu), StabilityOf(BenchmarkPart.Gpu)),
            new(BenchmarkPart.Disco, "Disco", "Afs.Disk", Of(BenchmarkPart.Disco), null),
        ];
        runner.Progress += p => post(() => OnProgress(p));
        SelectedPart = Parts[0];
        SelectedPart.IsSelected = true;
        Selected = Rows[0];
        // Padrão: a unidade do Windows (onde costumam estar os jogos).
        SelectedDrive = Drives.FirstOrDefault(d => d.Root.Equals(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase))
                        ?? Drives.FirstOrDefault();
        Selected.IsSelected = true;
        Reload();
    }

    public IReadOnlyList<BenchmarkRow> Rows { get; }
    public IReadOnlyList<BenchmarkRow> StabilityRows { get; }
    public IReadOnlyList<BenchmarkPartView> Parts { get; }

    // ---- Estabilidade (ligada pelo App) ----

    /// <summary>O mesmo motor dos Testes ao vivo, sem limite de tempo. Sem ele, a Estabilidade não roda.</summary>
    public StabilityRunner? Stability
    {
        get => stability;
        init
        {
            stability = value;
            if (value is not null)
                value.Progress += p => post(() => OnStabilityProgress(p));
        }
    }

    /// <summary>Opções do estresse (placa protegida, limites): as mesmas dos Testes ao vivo.</summary>
    public Func<RunOptions>? StabilityOptions { get; init; }

    /// <summary>O teste completo da memória (o mesmo de Testes > Memória RAM).</summary>
    public Func<int, IProgress<MemoryCheckProgress>, CancellationToken, Task<MemoryCheckResult>>? MemoryCheck { get; init; }

    /// <summary>Onde salvar o "último teste completo" da tela de memória.</summary>
    public Action<MemoryCheckRecord>? SaveMemoryCheck { get; init; }

    /// <summary>Relógio (o "Desfazer" do apagar e o início da Estabilidade).</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Log do programa: o que deu errado na Estabilidade e no fechamento.</summary>
    public Action<string, Exception?>? Log { get; init; }

    // ---- O que a ficha e os desenhos leem ----
    public Func<HardwareInventory?>? Inventory { get; init; }
    public Func<MachineLayout?>? Layout { get; init; }
    public Func<IReadOnlyList<DriveCard>>? DriveCards { get; init; }

    [ObservableProperty] public partial BenchmarkPartView SelectedPart { get; private set; }
    [ObservableProperty] public partial CpuArtSpec CpuSpec { get; private set; } = PartArtSpec.Cpu(null);
    [ObservableProperty] public partial GpuArtSpec GpuSpec { get; private set; } = PartArtSpec.Gpu(null, null);
    [ObservableProperty] public partial RamArtSpec RamSpec { get; private set; } = new([""], false);
    [ObservableProperty] public partial DiskArtSpec DiskSpec { get; private set; } = new(false, true, false);
    [ObservableProperty] public partial string? CpuDetail { get; private set; }
    [ObservableProperty] public partial string? SsdBrand { get; private set; }
    [ObservableProperty] public partial string? SsdDetail { get; private set; }
    [ObservableProperty] public partial string? SsdCaption { get; private set; }
    [ObservableProperty] public partial string? HddCaption { get; private set; }

    public bool IsCpu => SelectedPart.Part == BenchmarkPart.Cpu;
    public bool IsRam => SelectedPart.Part == BenchmarkPart.Memoria;
    public bool IsGpu => SelectedPart.Part == BenchmarkPart.Gpu;
    public bool IsDiskPart => SelectedPart.Part == BenchmarkPart.Disco;

    partial void OnSelectedPartChanged(BenchmarkPartView value)
    {
        OnPropertyChanged(nameof(IsCpu));
        OnPropertyChanged(nameof(IsRam));
        OnPropertyChanged(nameof(IsGpu));
        OnPropertyChanged(nameof(IsDiskPart));
    }

    [RelayCommand]
    private void SelectPart(BenchmarkPartView part)
    {
        if (ReferenceEquals(part, SelectedPart))
            return;
        SelectedPart.IsSelected = false;
        SelectedPart = part;
        part.IsSelected = true;
        // O histórico mostra o primeiro teste da peça.
        Select(part.Rows[0]);
    }

    /// <summary>Unidades para os testes de disco e de carregamento (HD, SSD, externo).</summary>
    public IReadOnlyList<DriveChoice> Drives { get; }
    [ObservableProperty] public partial DriveChoice? SelectedDrive { get; set; }

    /// <summary>Tamanho do arquivo do teste de disco (do ResetExplode): maior pega o disco depois do cache dele.</summary>
    public IReadOnlyList<DiskSizeChoice> DiskSizes { get; } = [new(512, "512 MB"), new(1024, "1 GB"), new(4096, "4 GB")];
    [ObservableProperty] public partial DiskSizeChoice DiskSize { get; set; } = new(1024, "1 GB"); // igual ao da lista (record)

    partial void OnDiskSizeChanged(DiskSizeChoice value)
    {
        if (Rows is null)
            return;
        Rows.First(r => r.IsDisk).Config = Rows.First(r => r.IsDisk).ConfigFor(DiskConfig(value));
        Reload();
        RefreshParts();
    }

    /// <summary>"Arquivo de 4 GB, sem cache do Windows": cada tamanho tem o seu histórico (a nota muda com o tamanho).</summary>
    public static string DiskConfig(DiskSizeChoice size) => BenchmarkCatalog.Disk.Config.Replace("1 GB", size.Label, StringComparison.Ordinal);

    // Trocar a unidade mostra a nota e o histórico de disco e carregamento daquela unidade.
    partial void OnSelectedDriveChanged(DriveChoice? value)
    {
        if (Rows is null)
            return;
        Reload();
        RefreshParts();
    }

    /// <summary>Testes de disco e carregamento: só os da unidade escolhida (os antigos, sem unidade, eram na do Windows).</summary>
    private bool OnShownDrive(BenchmarkResult r)
    {
        if (BenchmarkCatalog.Find(r.TestId)?.UsesDrive != true || SelectedDrive is not { } d)
            return true;
        if (r.TestId == BenchmarkCatalog.Disk.Id && !r.Config.StartsWith(DiskConfig(DiskSize), StringComparison.Ordinal))
            return false;
        var letter = d.Root.TrimEnd('\\');
        var i = r.Config.LastIndexOf("unidade ", StringComparison.Ordinal);
        return i >= 0
            ? r.Config[(i + 8)..].StartsWith(letter, StringComparison.OrdinalIgnoreCase)
            : d.Root.Equals(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Nota para a tela: testes de tempo e de memória com uma casa (segundos, ns e GB/s), o resto inteiro.
    /// </summary>
    public static string Score(string testId, double score) =>
        BenchmarkCatalog.Find(testId) is { } d && (d.LowerIsBetter || d.Unit == "GB/s") ? score.ToString("N1", PtBr) : score.ToString("N0", PtBr);

    /// <summary>
    /// A variação curta da linha, com o sinal do número de verdade: na latência (menos é melhor) cair 13% sai
    /// "-13% desde a última" e a cor (ChangeKind) é a de melhor.
    /// </summary>
    public static string ShortChange(BenchmarkComparison c, bool lowerIsBetter)
    {
        if (c.Change == BenchmarkChange.Igual)
            return "igual à última";
        var raw = lowerIsBetter ? -c.ChangePct : c.ChangePct;
        return $"{(raw > 0 ? "+" : "-")}{Math.Abs(raw).ToString("0", PtBr)}% desde a última";
    }

    public ObservableCollection<BenchmarkHistoryRow> History { get; } = [];

    [ObservableProperty] public partial BenchmarkRow Selected { get; private set; }
    [ObservableProperty] public partial bool IsRunning { get; private set; }

    /// <summary>A Estabilidade está rodando (o resto da tela fica parado).</summary>
    [ObservableProperty] public partial bool IsStabilityRunning { get; private set; }
    [ObservableProperty] public partial string? RunningName { get; private set; }
    [ObservableProperty] public partial string StageText { get; private set; } = "";
    [ObservableProperty] public partial double ProgressFraction { get; private set; }
    [ObservableProperty] public partial string TempText { get; private set; } = "";
    [ObservableProperty] public partial string? WarningText { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }

    /// <summary>"teste 2 de 3" quando roda mais de um (Rodar os N testes de nota, Rodar todos).</summary>
    [ObservableProperty] public partial string? QueueText { get; private set; }

    /// <summary>Pontos do gráfico do histórico (nota de cada execução concluída, da mais antiga para a mais nova).</summary>
    [ObservableProperty] public partial IReadOnlyList<Point> ChartPoints { get; private set; } = [];
    [ObservableProperty] public partial string ChartRange { get; private set; } = "";

    public const double ChartWidth = 560, ChartHeight = 120;

    /// <summary>As notas do teste escolhido, da mais antiga à mais nova (o gráfico grande do histórico).</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChart))]
    public partial IReadOnlyList<double> ChartValues { get; private set; } = [];

    /// <summary>O teste escolhido é de "menos é melhor": o gráfico sobe quando melhora.</summary>
    [ObservableProperty] public partial bool ChartLowerIsBetter { get; private set; }

    public bool HasChart => ChartValues.Count >= 2;

    /// <summary>Depois de apagar um resultado: o "Desfazer" fica na faixa de cima por <see cref="UndoFor"/>.</summary>
    [ObservableProperty] public partial bool CanUndo { get; private set; }

    public static readonly TimeSpan UndoFor = TimeSpan.FromSeconds(6);

    /// <summary>A faixa de cima mostra o aviso (Message) normal; com o "Desfazer" na tela, mostra ele no lugar.</summary>
    public bool ShowMessage => !string.IsNullOrEmpty(Message) && !CanUndo;

    partial void OnMessageChanged(string? value) => OnPropertyChanged(nameof(ShowMessage));
    partial void OnCanUndoChanged(bool value) => OnPropertyChanged(nameof(ShowMessage));
    public const string DeletedMessage = "Apagado.";

    /// <summary>Motivo gravado quando o programa fecha antes de a Estabilidade terminar de parar.</summary>
    public const string ClosedEarlyReason = "Fechado antes de terminar: o AfsBench fechou com a estabilidade rodando.";

    public const string Subtitle = "Compare o PC com ele mesmo, antes e depois de uma mudança (pasta térmica, driver, XMP, peça nova).";

    partial void OnIsRunningChanged(bool value)
    {
        foreach (var r in Rows.Concat(StabilityRows))
            r.CanPress = !value || r.IsRunningNow;
    }

    [RelayCommand]
    private void Select(BenchmarkRow row)
    {
        Selected.IsSelected = false;
        Selected = row;
        row.IsSelected = true;
        FillHistory();
    }

    /// <summary>Teste de estresse (Testes ao vivo) ou teste/medição da memória (Testes > Memória RAM) rodando.</summary>
    public const string BusyMessage = "Tem um teste de estresse ou de memória rodando. Pare ele antes de rodar um benchmark.";

    public const string GpuProtectedMessage = "A placa de vídeo está marcada como protegida (aba Testes ao vivo): os testes de GPU não rodam nela.";

    /// <summary>
    /// Rodar de uma linha: a Estabilidade começa, um teste de nota roda; a linha que está rodando para (por isso o
    /// comando aceita ser chamado enquanto roda).
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RunAsync(BenchmarkRow row)
    {
        if (IsRunning)
        {
            if (row.IsRunningNow)
                Stop();
            return Task.CompletedTask;
        }
        return row.IsStability ? StartStabilityAsync(row) : RunSequenceAsync([row]);
    }

    /// <summary>Os testes de nota da peça escolhida, um depois do outro (sem a Estabilidade).</summary>
    [RelayCommand]
    private Task RunPartAsync() => RunSequenceAsync(SelectedPart.Tests);

    /// <summary>Todos os testes de nota de todas as peças (sem as Estabilidades).</summary>
    [RelayCommand]
    private Task RunAllAsync() => RunSequenceAsync(Rows);

    private async Task RunSequenceAsync(IReadOnlyList<BenchmarkRow> list)
    {
        if (IsRunning || list.Count == 0)
            return;
        if (list.Count == 1)
            Select(list[0]);
        if (busyElsewhere())
        {
            Message = BusyMessage;
            return;
        }
        var runnable = list.Where(r => !(r.Test.UsesGpu && gpuProtected())).ToList();
        if (runnable.Count == 0)
        {
            Message = GpuProtectedMessage;
            return;
        }
        Message = null;
        IsRunning = true;
        cts = new CancellationTokenSource();
        BenchmarkResult? last = null;
        var done = 0;
        try
        {
            for (var i = 0; i < runnable.Count && !cts.IsCancellationRequested; i++)
            {
                var row = runnable[i];
                // Mostra a peça e a linha que está rodando.
                if (SelectedPart.Part != row.Test.Part && Parts.FirstOrDefault(p => p.Part == row.Test.Part) is { } part)
                    SelectPart(part);
                Select(row);
                QueueText = runnable.Count > 1 ? $"teste {i + 1} de {runnable.Count}" : null;
                last = await RunOneAsync(row, cts.Token);
                if (last.Score is not null)
                    done++;
                // Parado por você ou pela guarda: o resto não roda.
                if (last.Outcome is nameof(TestOutcome.Interrompido) or nameof(TestOutcome.Abortado))
                    break;
            }
            if (Message is null && last is not null)
                Message = runnable.Count == 1 ? Summary(last)
                    : last.Score is null && last.Outcome != nameof(TestOutcome.Erro) ? $"{Summary(last)} Rodaram {done} de {runnable.Count} testes."
                    : $"Rodaram {done} de {runnable.Count} testes. Veja as notas nas linhas e anote o que mudou no histórico.";
            if (runnable.Count < list.Count && Message is not null)
                Message += " Os testes de GPU não rodaram: a placa está protegida.";
        }
        finally
        {
            IsRunning = false;
            RunningName = null;
            QueueText = null;
            cts.Dispose();
            cts = null;
        }
    }

    private async Task<BenchmarkResult> RunOneAsync(BenchmarkRow row, CancellationToken ct)
    {
        RunningName = row.Name;
        StageText = "Preparando";
        ProgressFraction = 0;
        TempText = "";
        WarningText = null;
        row.IsRunningNow = true;
        row.CanPress = true;
        try
        {
            // Disco e carregamento: a unidade entra na configuração (a comparação só junta a mesma unidade).
            var drive = row.Test.UsesDrive ? SelectedDrive ?? Drives.FirstOrDefault() : null;
            var config = row.Test == BenchmarkCatalog.Disk ? DiskConfig(DiskSize) : row.Test.Config;
            var test = drive is null ? row.Test with { Config = config } : row.Test with { Config = $"{config} · unidade {drive.Label}" };
            var result = await runner.RunAsync(test, engineFor(row.Test, drive?.Root, DiskSize.Mb), limits(), parts(), ct);
            SaveResult(result, once: false);
            Reload();
            return result;
        }
        finally
        {
            row.IsRunningNow = false;
            row.CanPress = !IsRunning;
        }
    }

    // ---- Estabilidade ----

    private async Task StartStabilityAsync(BenchmarkRow row)
    {
        Select(row);
        if (stability is null || (row.IsMemoryStability && MemoryCheck is null))
        {
            Message = "A estabilidade não está disponível agora.";
            return;
        }
        if (busyElsewhere())
        {
            Message = BusyMessage;
            return;
        }
        if (row.Test.UsesGpu && gpuProtected())
        {
            Message = GpuProtectedMessage;
            return;
        }
        Message = null;
        IsRunning = true;
        IsStabilityRunning = true;
        stabilityRow = row;
        row.IsRunningNow = true;
        row.CanPress = true;
        RunningName = row.Name;
        StageText = "Preparando";
        ProgressFraction = 0;
        TempText = "";
        WarningText = null;
        row.Minutes = 0;
        row.BadgeText = row.IsOpen ? "0 min sem problema" : "testando";
        row.BadgeOk = true;
        row.BadgeBad = false;
        row.StabilitySub = "começando";
        stabilityStartedAt = Time.GetUtcNow();
        stabilityClosed = false;
        cts = new CancellationTokenSource();
        try
        {
            stabilityTask = row.IsMemoryStability
                ? stability.RunMemoryAsync(MemoryCheck!, new PostProgress<MemoryCheckProgress>(p => post(() => OnMemoryProgress(p))), parts(),
                    cts.Token, SaveMemoryCheck)
                : stability.RunAsync(row.Test, StabilityOptions?.Invoke() ?? new RunOptions(GpuProtected: gpuProtected()), parts(), cts.Token);
            var result = await stabilityTask;
            if (!stabilityClosed)
                SaveResult(result);
            Message ??= StabilityMilestones.Summary(result) + ".";
        }
        catch (InvalidOperationException) when (busyElsewhere())
        {
            // Outro teste começou no mesmo instante (o motor recusa dois).
            Message = BusyMessage;
        }
        catch (Exception ex)
        {
            Log?.Invoke("A estabilidade parou com um erro", ex);
            Message = "A estabilidade parou com um erro: " + ex.Message;
        }
        finally
        {
            stabilityTask = null;
            stabilityRow = null;
            row.IsRunningNow = false;
            IsStabilityRunning = false;
            IsRunning = false;
            RunningName = null;
            cts.Dispose();
            cts = null;
            Reload();
        }
    }

    private void OnStabilityProgress(StabilityProgress p)
    {
        if (stabilityRow is not { } row || row.Test.Id != p.Test.Id)
            return;
        var whole = (int)Math.Floor(p.Elapsed.TotalMinutes);
        row.Minutes = p.Elapsed.TotalMinutes;
        row.BadgeText = $"{whole} min sem problema";
        row.BadgeOk = true;
        var (temp, limit, part) = p.Test.Part == BenchmarkPart.Gpu ? (p.GpuTempC, p.Limits.GpuC, "placa") : (p.CpuTempC, p.Limits.CpuC, "processador");
        TempText = $"{(part == "placa" ? "GPU" : "CPU")} {Units.Format(temp, "°C")} (limite {limit:0} °C)";
        row.StabilitySub = $"rodando agora: {p.Label}, {part} a {Units.Format(temp, "°C")}";
        StageText = $"{whole} min, {p.Label}";
        ProgressFraction = Math.Clamp(p.Elapsed.TotalMinutes / StabilityMilestones.Marks[^1], 0, 1);
        WarningText = p.Warning;
    }

    private void OnMemoryProgress(MemoryCheckProgress p)
    {
        if (stabilityRow is not { IsMemoryStability: true } row)
            return;
        var pct = Math.Clamp(p.Fraction, 0, 1);
        row.BadgeText = p.Errors > 0 ? "Achou erro" : "testando";
        row.BadgeOk = p.Errors == 0;
        row.BadgeBad = p.Errors > 0;
        row.StabilityDetail = $"{p.Errors.ToString("N0", PtBr)} erro{(p.Errors == 1 ? "" : "s")} até agora";
        row.StabilitySub = $"passada {p.Pass} de {p.TotalPasses}, {pct.ToString("0%", PtBr)}";
        StageText = row.StabilitySub;
        ProgressFraction = pct;
    }

    [RelayCommand]
    private void Stop() => cts?.Cancel();

    [RelayCommand]
    private void Delete(BenchmarkHistoryRow row)
    {
        EndUndo();
        try
        {
            store.Delete(row.Result.Id);
            // "Apagado. Desfazer" na faixa de cima por alguns segundos.
            deleted = row.Result with { Note = row.Note };
            Message = DeletedMessage;
            CanUndo = true;
            undoTimer = Time.CreateTimer(_ => post(EndUndo), null, UndoFor, Timeout.InfiniteTimeSpan);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não foi possível apagar: " + ex.Message; }
        Reload();
    }

    /// <summary>Põe de volta o último resultado apagado (enquanto o "Desfazer" está na tela).</summary>
    [RelayCommand]
    private void UndoDelete()
    {
        if (deleted is not { } r)
            return;
        EndUndo();
        try
        {
            store.Save(r);
            Message = "Resultado de volta no histórico.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não foi possível pôr de volta: " + ex.Message; }
        Reload();
    }

    private void EndUndo()
    {
        undoTimer?.Dispose();
        undoTimer = null;
        deleted = null;
        if (!CanUndo)
            return;
        CanUndo = false;
        if (Message == DeletedMessage)
            Message = null;
    }

    private void SaveResult(BenchmarkResult result, bool once = true)
    {
        // A mesma Estabilidade pode chegar aqui duas vezes (fechamento do programa e o fim normal): grava uma.
        if (once && savedId == result.Id)
            return;
        savedId = result.Id;
        Finished?.Invoke(result);
        try { store.Save(result); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não foi possível salvar o resultado: " + ex.Message; }
    }

    private string Summary(BenchmarkResult r)
    {
        if (r.Score is not { } score)
            return r.Outcome switch
            {
                nameof(TestOutcome.Abortado) => $"Parado por segurança: {r.Reason}",
                nameof(TestOutcome.Interrompido) => "Benchmark parado. Nada foi salvo como nota.",
                _ => $"O benchmark não rodou: {r.Reason}",
            };
        var text = $"{r.Name}: {Score(r.TestId, score)} {BenchmarkCatalog.Find(r.TestId)?.Unit}.";
        if (BenchmarkComparison.Of(r, history) is { } c)
            text += " " + c.Text + ".";
        if (!r.Reliable)
            text += " As passadas variaram bastante: feche programas e rode de novo para confirmar.";
        return text + " Anote o que mudou no histórico.";
    }

    private void OnProgress(BenchmarkProgress p)
    {
        StageText = p.Stage switch
        {
            BenchmarkStage.Aquecendo => "Aquecendo (não conta na nota)",
            BenchmarkStage.Medindo => $"Passada {p.Pass} de {p.Passes}",
            BenchmarkStage.Finalizado => "Terminando",
            _ => "Preparando",
        };
        ProgressFraction = p.Fraction;
        TempText = p.Test.Part switch
        {
            BenchmarkPart.Cpu => $"CPU {Units.Format(p.CpuTempC, "°C")} (limite {p.Limits.CpuC:0} °C)",
            BenchmarkPart.Gpu => $"GPU {Units.Format(p.GpuTempC, "°C")} (limite {p.Limits.GpuC:0} °C)",
            _ => "",
        };
        WarningText = p.Warning;
    }

    private void Reload()
    {
        try { history = [.. store.LoadAll()]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { history = []; }
        foreach (var row in Rows)
        {
            var mine = history.Where(h => h.TestId == row.Test.Id && h.Score is not null && OnShownDrive(h)).OrderBy(h => h.StartedAt).ToList();
            var last = mine.LastOrDefault();
            row.ScoreText = last?.Score is { } s ? Score(row.Test.Id, s) : "-";
            row.UnitText = last is null ? (row.Test.UsesDrive ? "ainda não rodou nesta unidade" : "ainda não rodou") : row.Test.Unit;
            row.WhenText = last?.StartedAt.ToLocalTime().ToString("dd/MM 'às' HH:mm", PtBr);
            var c = last is null ? null : BenchmarkComparison.Of(last, history);
            row.ChangeText = c?.Text;
            row.ChangeKind = c?.Change.ToString();
            row.ShortChange = c is not null ? ShortChange(c, row.Test.LowerIsBetter) : mine.Count == 1 ? "primeira vez" : null;
            row.CountText = mine.Count == 0 ? "" : mine.Count == 1 ? "1 vez" : $"{mine.Count} vezes";
            row.HistoryPoints = [.. mine.TakeLast(HistoryPointsMax).Select(h => h.Score!.Value)];
            row.Reliable = last?.Reliable == true;
            row.IsNew = mine.Count == 0 && row.Test.Part == BenchmarkPart.Memoria;
        }
        foreach (var row in StabilityRows)
            if (!row.IsRunningNow)
                FillStability(row);
        FillHistory();
        // A ficha mostra a melhor nota: muda depois de rodar ou apagar.
        RefreshParts();
    }

    /// <summary>O selo e a linha de baixo da Estabilidade pelo último resultado.</summary>
    private void FillStability(BenchmarkRow row)
    {
        var mine = history.Where(h => h.TestId == row.Test.Id).OrderBy(h => h.StartedAt).ToList();
        var last = mine.LastOrDefault();
        row.BadgeOk = last?.Outcome == nameof(TestOutcome.Concluido);
        row.BadgeBad = last?.Outcome == nameof(TestOutcome.Abortado);
        row.CountText = mine.Count == 0 ? "" : mine.Count == 1 ? "1 vez" : $"{mine.Count} vezes";
        double Detail(BenchmarkResult r, string key) => r.Details is { } d && d.TryGetValue(key, out var v) && double.IsFinite(v) ? v : 0;
        if (last is null)
        {
            row.BadgeText = "ainda não rodou";
            row.Minutes = 0;
            row.StabilitySub = row.IsOpen ? "aperte Iniciar e deixe rodar até um dos marcos" : "leva uns 12 minutos, o PC fica lento enquanto roda";
            row.StabilityDetail = "";
            return;
        }
        var minutes = Detail(last, StabilityRunner.MinutesKey);
        var errors = (long)Detail(last, StabilityRunner.ErrorsKey);
        row.Minutes = minutes;
        if (row.IsMemoryStability)
        {
            var totalErrors = (long)mine.Sum(r => Detail(r, StabilityRunner.ErrorsKey));
            row.BadgeText = row.BadgeOk ? "Aguentou" : row.BadgeBad ? "Achou erro" : "Não terminou";
            row.StabilityDetail = $"{totalErrors.ToString("N0", PtBr)} erro{(totalErrors == 1 ? "" : "s")} em {row.CountText}";
            row.StabilitySub = StabilityMilestones.Summary(last);
            return;
        }
        var max = row.Test.Part == BenchmarkPart.Gpu ? last.GpuMaxC : last.CpuMaxC;
        var maxText = max is { } m ? $", máxima {m.ToString("0", PtBr)} °C" : "";
        var whole = (int)Math.Floor(minutes);
        row.BadgeText = row.BadgeOk ? $"{whole} min sem problema"
            : row.BadgeBad ? (whole >= 1 ? $"Parou aos {whole} min" : "Parou")
            : "Não terminou";
        row.StabilitySub = row.BadgeBad ? $"última vez: {last.Reason}"
            : last.Reason == ClosedEarlyReason ? $"última vez: fechado antes de terminar, aos {whole} min"
            : $"última vez: {StabilityMilestones.Level(TimeSpan.FromMinutes(minutes)).Label}{maxText}, {errors.ToString("N0", PtBr)} erro{(errors == 1 ? "" : "s")}";
    }

    private void FillHistory()
    {
        History.Clear();
        var mine = history.Where(h => h.TestId == Selected.Test.Id && OnShownDrive(h)).OrderByDescending(h => h.StartedAt).ToList();
        foreach (var r in mine)
            History.Add(new BenchmarkHistoryRow(r, BenchmarkComparison.Of(r, mine), SaveNote));

        var scored = mine.Where(h => h.Score is not null).OrderBy(h => h.StartedAt).Select(h => h.Score!.Value).ToList();
        ChartLowerIsBetter = Selected.Test.LowerIsBetter;
        ChartValues = scored;
        if (scored.Count < 2)
        {
            ChartPoints = [];
            ChartRange = "";
            return;
        }
        double lo = scored.Min(), hi = scored.Max(), span = Math.Max(hi - lo, hi * 0.05);
        ChartPoints = [.. scored.Select((v, i) => new Point(i * ChartWidth / (scored.Count - 1), ChartHeight - 8 - (v - lo) / span * (ChartHeight - 16)))];
        ChartRange = $"de {Score(Selected.Test.Id, lo)} a {Score(Selected.Test.Id, hi)}";
    }

    private void SaveNote(BenchmarkHistoryRow row, string? note)
    {
        try { store.SetNote(row.Result.Id, note); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não foi possível salvar a anotação: " + ex.Message; }
    }

    // ---- Ficha e desenhos ----

    /// <summary>Relê o inventário, o layout e as unidades para a ficha e os desenhos das 4 peças.</summary>
    public void RefreshParts()
    {
        if (Parts is null)
            return; // página de mentira dos testes do Shell
        HardwareInventory? inv = null;
        MachineLayout? layout = null;
        IReadOnlyList<DriveCard> cards = [];
        try
        {
            inv = Inventory?.Invoke();
            layout = Layout?.Invoke();
            cards = DriveCards?.Invoke() ?? [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { }
        var noReading = Units.NoReading;
        GuardLimits lim;
        try { lim = limits(); }
        catch (InvalidOperationException) { lim = new GuardLimits(ThermalLimits.CpuFallbackC, ThermalLimits.GpuDefaultC); }

        string Best(BenchmarkDefinition d)
        {
            var best = history.Where(h => h.TestId == d.Id && h.Score is not null)
                .Select(h => h.Score!.Value).DefaultIfEmpty(double.NaN);
            var v = d.LowerIsBetter ? best.Min() : best.Max();
            return double.IsFinite(v) ? $"{Score(d.Id, v)} {d.Unit}" : "ainda não rodou";
        }

        // Processador
        var cpu = inv?.Cpus.FirstOrDefault();
        var cpuPart = Parts[0];
        CpuSpec = PartArtSpec.Cpu(cpu?.Name);
        CpuDetail = cpu is null ? null : string.Join(", ", new[] { Ghz(cpu.BaseClockMhz), MachineArtSpec.Socket(cpu) }.Where(s => s is not null));
        cpuPart.Model = cpu is null ? noReading : HomeSummary.CpuTitle(cpu.Name);
        cpuPart.Spec = cpu is null ? [] :
        [
            new("Núcleos", cpu.Cores > 0 ? $"{cpu.Cores} núcleos, {cpu.Threads} threads" : noReading),
            new("Clock", cpu.BaseClockMhz is null ? noReading
                : Ghz(cpu.BaseClockMhz) + (cpu.MaxClockMhz is { } max && max > cpu.BaseClockMhz ? $" (até {Ghz(max)})" : "")),
            new("Soquete", MachineArtSpec.Socket(cpu) ?? noReading),
            new("Limite de temperatura", $"{lim.CpuC.ToString("0", PtBr)} °C"),
            new("Melhor nota", Best(BenchmarkCatalog.CpuMulti)),
        ];

        // Memória
        var mem = inv?.Memory ?? [];
        var ramPart = Parts[1];
        var labels = PartsSheet.RamLabels(inv);
        RamSpec = new(labels.Count > 0 ? labels : [""], layout?.IsLaptop ?? false);
        if (mem.Count == 0)
        {
            ramPart.Model = noReading;
            ramPart.Spec = [];
        }
        else
        {
            var type = mem.Select(m => m.Type).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
            var running = mem.Select(m => m.ConfiguredSpeedMts).Where(s => s is > 0).DefaultIfEmpty(null).Min();
            ramPart.Model = $"{Units.FormatBytes(mem.Sum(m => m.CapacityBytes))} {type}".Trim() + (running is { } rr ? $" a {rr}" : "");
            var slots = mem.Select(m => HomeSummary.ShortSlot(m.Slot)).Where(s => s.Length > 0).ToList();
            var sameSize = mem.Select(m => m.CapacityBytes).Distinct().Count() == 1;
            var sticks = (sameSize ? $"{mem.Count} de {Units.FormatBytes(mem[0].CapacityBytes)}" : $"{mem.Count}")
                         + (slots.Count > 0 ? $" ({string.Join(", ", slots)})" : "");
            var accepts = mem.Select(m => m.SpeedMts).Where(s => s is > 0 && s > running).Distinct().Order().Select(s => s!.Value.ToString(PtBr)).ToList();
            var speed = running is { } r2 ? $"{r2} MT/s" + (accepts.Count > 0 ? $" ({(mem.Count > 1 ? "aceitam" : "aceita")} {Join(accepts)})" : "") : noReading;
            var empty = HomeSummary.Slots(mem, layout?.MemorySlots).Where(s => !s.Used).Select(s => s.Label).ToList();
            var spec = new List<SpecRow> { new("Pentes", sticks), new("Velocidade", speed) };
            if (empty.Count > 0)
                spec.Add(new(empty.Count == 1 ? "Slot vazio" : "Slots vazios", string.Join(", ", empty)));
            spec.Add(new("Melhor banda", Best(BenchmarkCatalog.RamBandwidth)));
            ramPart.Spec = spec;
        }

        // Placa de vídeo
        var gpu = MachineArtSpec.Dedicated(inv) ?? inv?.Gpus.FirstOrDefault();
        var gpuPart = Parts[2];
        GpuSpec = PartArtSpec.Gpu(gpu?.Name, gpu?.VramBytes);
        if (gpu is null)
        {
            gpuPart.Model = noReading;
            gpuPart.Spec = [];
        }
        else
        {
            var integrated = GpuSpec.Integrated;
            gpuPart.Model = FpsEstimator.ShortGpuName(gpu.Name) + (integrated || gpu.VramBytes is null ? "" : $", {Units.FormatBytes(gpu.VramBytes)}");
            gpuPart.Spec =
            [
                new("Memória", integrated ? "da RAM (integrada)" : Units.FormatBytes(gpu.VramBytes)),
                new("Ligação", layout?.Gpu?.Current is { } now ? $"PCIe x{now}" : noReading),
                new("Driver", HomeSummary.DriverText(gpu.Name, gpu.DriverVersion, null)),
                new("Limite de temperatura", $"{lim.GpuC.ToString("0", PtBr)} °C"),
                new("Melhor nota", Best(BenchmarkCatalog.GpuScene)),
            ];
        }

        // Disco
        var diskPart = Parts[3];
        var disks = inv?.Disks ?? [];
        DiskSpec = disks.Count == 0 ? new(false, true, false) : new(
            disks.Any(d => d.MediaType is "HDD" || (d.MediaType is null && d.BusType == "USB")),
            disks.Any(d => d.MediaType == "SSD" && d.BusType != "NVMe"),
            disks.Any(d => d.BusType == "NVMe"));
        DiskInfo? Physical(DriveCard c) => disks.FirstOrDefault(d => d.Model.Equals(c.Disk, StringComparison.OrdinalIgnoreCase));
        string Media(DriveCard c) => Physical(c) switch
        {
            { BusType: "NVMe" } => "NVMe",
            { MediaType: "SSD" } => "SSD",
            { MediaType: "HDD" } => "HD",
            { BusType: "USB" } => "HD",
            _ => c.Kind,
        } + (c.Removable ? " externo" : "");
        diskPart.Model = cards.Count == 0 ? noReading : string.Join(", ", cards.Take(4).Select(c => $"{c.Letter} {Media(c)}"));
        var rows = cards.Take(4).Select(c => new SpecRow(c.Letter,
            string.Join(", ", new[] { $"{Media(c)} {c.Disk}".Trim(), c.Total > 0 ? DriveCard.Fmt(c.Total) : null }.Where(s => !string.IsNullOrWhiteSpace(s))))).ToList();
        rows.Add(new("Testando agora", SelectedDrive is { } sd ? $"{sd.Letter}, arquivo de {DiskSize.Label}" : "nenhuma unidade com espaço"));
        diskPart.Spec = rows;
        var ssd = cards.Select(c => (Card: c, Disk: Physical(c))).FirstOrDefault(x => x.Disk?.MediaType == "SSD");
        SsdBrand = ssd.Disk is { } sdisk ? sdisk.Model.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToUpperInvariant() : null;
        SsdDetail = ssd.Disk is { } sdisk2 ? $"SSD {Units.FormatBytes(sdisk2.SizeBytes)}, {sdisk2.BusType ?? "SATA"}" : null;
        SsdCaption = ssd.Card is { } scard ? $"{scard.Letter} {(scard.Letter.StartsWith('C') ? "sistema" : scard.Label)}".Trim() : null;
        var hd = cards.Select(c => (Card: c, Disk: Physical(c))).LastOrDefault(x => x.Disk?.MediaType == "HDD");
        HddCaption = hd.Card is { } hcard && hd.Disk is { } hdisk
            ? $"{hcard.Letter} HD {Units.FormatBytes(hdisk.SizeBytes)}" : null;
    }

    private static string? Ghz(int? mhz) => mhz is { } m && m > 0 ? $"{(m / 1000.0).ToString("0.0#", PtBr)} GHz" : null;

    private static string Join(IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + " e " + items[^1];

    /// <summary>Para o que estiver rodando (fechamento do programa), sem esperar.</summary>
    public void StopNow() => cts?.Cancel();

    /// <summary>
    /// Fechamento do programa: para o que estiver rodando e, se for a Estabilidade, espera ela terminar (até
    /// <paramref name="wait"/>) e grava o tempo que rodou. O resto do programa fecha logo depois, então a gravação
    /// não pode ficar para depois.
    /// </summary>
    public void StopAndSave(TimeSpan wait)
    {
        cts?.Cancel();
        if (stabilityTask is not { } task || stabilityRow is not { } row)
            return;
        stabilityClosed = true;
        try
        {
            if (task.Wait(wait))
            {
                SaveResult(task.Result);
                return;
            }
        }
        catch (AggregateException ex)
        {
            Log?.Invoke("A estabilidade parou com erro ao fechar o AfsBench", ex.InnerException ?? ex);
        }
        // Não parou a tempo (a placa e o processador levam alguns segundos para desligar): grava o tempo até ali,
        // sem nota de sucesso, para a Estabilidade não sumir do histórico.
        var partial = ClosedEarly(row);
        Log?.Invoke($"A estabilidade não parou em {wait.TotalSeconds:0} s ao fechar o AfsBench: gravado o tempo até ali "
            + $"({partial.Details![StabilityRunner.MinutesKey].ToString("0.#", PtBr)} min)", null);
        SaveResult(partial);
    }

    /// <summary>A Estabilidade que estava rodando, fechada antes de terminar: os minutos do último andamento.</summary>
    private BenchmarkResult ClosedEarly(BenchmarkRow row)
    {
        var now = Time.GetUtcNow();
        var minutes = row.IsOpen ? row.Minutes : (now - stabilityStartedAt).TotalMinutes;
        minutes = Math.Round(Math.Max(0, double.IsFinite(minutes) ? minutes : 0), 1);
        (string? Cpu, string? Gpu) names;
        try { names = parts(); }
        catch (Exception) { names = (null, null); }
        return new BenchmarkResult($"{stabilityStartedAt.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture)}_{row.Test.Id}", row.Test.Id, row.Test.Name,
            row.Test.Config, stabilityStartedAt, now, nameof(TestOutcome.Interrompido), ClosedEarlyReason, [], null, null, null, null,
            new Dictionary<string, double> { [StabilityRunner.MinutesKey] = minutes }, names.Cpu, names.Gpu);
    }

    /// <summary>Andamento que vai direto para a tela (sem depender do contexto de quem criou).</summary>
    private sealed class PostProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
