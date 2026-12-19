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

    /// <summary>Assistente de IA (opcional); null = sem IA (testes).</summary>
    public AfsBench.Core.Ai.AiService? Ai { get; init; }

    /// <summary>As peças do PC, para ligar a nota ao que pode explicá-la. Montado no App.</summary>
    public Func<AfsBench.Core.Hardware.HardwareInventory?>? PcParts { get; init; }

    /// <summary>Liga ou desliga o botão de IA nos resultados conforme os Ajustes de agora.</summary>
    public void RefreshAi()
    {
        var on = Ai?.Enabled ?? false;
        foreach (var row in History)
            if (row.Ai is { } ai)
                ai.Enabled = on;
    }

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
}
