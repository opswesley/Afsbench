using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Formatting;
using AfsBench.Core.Testing;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Unidade de disco para os testes de disco e de carregamento.</summary>
/// <summary>Tamanho do arquivo do teste de disco.</summary>
public sealed record DiskSizeChoice(long Mb, string Label)
{
    public override string ToString() => Label;
}

public sealed record DriveChoice(string Root, string Label)
{
    public override string ToString() => Label;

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

/// <summary>Um benchmark na lista: a última nota e a comparação com a vez anterior.</summary>
public sealed partial class BenchmarkRow(BenchmarkDefinition test) : ObservableObject
{
    public BenchmarkDefinition Test { get; } = test;
    public string Name => Test.Name;
    public string Description => Test.Description;
    public bool UsesDrive => Test.UsesDrive;
    public bool IsDisk => Test == BenchmarkCatalog.Disk;
    public string Config => $"{Test.Config} · cerca de {Math.Ceiling(Test.Estimated.TotalMinutes):0} min";

    [ObservableProperty] public partial string ScoreText { get; set; } = "-";
    [ObservableProperty] public partial string UnitText { get; set; } = "";
    [ObservableProperty] public partial string? WhenText { get; set; }
    [ObservableProperty] public partial string? ChangeText { get; set; }
    /// <summary>"Melhor", "Pior", "Igual" ou null (sem vez anterior): escolhe a cor na tela.</summary>
    [ObservableProperty] public partial string? ChangeKind { get; set; }
    [ObservableProperty] public partial bool Reliable { get; set; }
    [ObservableProperty] public partial bool IsSelected { get; set; }
    [ObservableProperty] public partial bool Blocked { get; set; }
}

/// <summary>Uma execução no histórico do teste escolhido.</summary>
public sealed partial class BenchmarkHistoryRow(BenchmarkResult result, BenchmarkComparison? comparison, Action<BenchmarkHistoryRow, string?> noteChanged)
    : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public BenchmarkResult Result { get; private set; } = result;
    public string Date => Result.StartedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", PtBr);
    public string ScoreText => Result.Score is { } s ? BenchmarksViewModel.Score(Result.TestId, s) : OutcomeText;
    public string Config => Result.Config;
    public string OutcomeText => Result.Outcome switch
    {
        nameof(TestOutcome.Abortado) => "Parado por segurança",
        nameof(TestOutcome.Interrompido) => "Parado por você",
        nameof(TestOutcome.Erro) => "Não rodou",
        _ => "",
    };
    public string Details => Result.Score is null
        ? Result.Reason ?? ""
        : string.Join("  ·  ", new[]
        {
            Result.Reliable ? "Confiável" : $"Variou {Result.VariationPct?.ToString("0.#", PtBr)}% entre passadas",
            Result.CpuMaxC is { } c ? $"CPU até {Units.Format(c, "°C")}" : null,
            Result.GpuMaxC is { } g && Result.Gpu is not null ? $"GPU até {Units.Format(g, "°C")}" : null,
        }.Where(x => x is not null));
    public string? ChangeText => comparison?.Text;
    public string? ChangeKind => comparison?.Change.ToString();

    [ObservableProperty] public partial string? Note { get; set; } = result.Note;

    partial void OnNoteChanged(string? value) => noteChanged(this, value);
}

public sealed partial class BenchmarksViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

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

    /// <summary>Cada resultado terminado (para o log).</summary>
    public event Action<BenchmarkResult>? Finished;

    public BenchmarksViewModel(BenchmarkRunner runner, BenchmarkStore store, Func<BenchmarkDefinition, string?, long, IBenchmarkEngine> engineFor,
        Func<GuardLimits> limits, Func<(string? Cpu, string? Gpu)> parts, Func<bool> gpuProtected, Func<bool> busyElsewhere, Action<Action> post)
    {
        this.runner = runner;
        this.store = store;
        this.engineFor = engineFor;
        this.limits = limits;
        this.parts = parts;
        this.gpuProtected = gpuProtected;
        this.busyElsewhere = busyElsewhere;
        this.post = post;
        Rows = [.. BenchmarkCatalog.All.Select(d => new BenchmarkRow(d))];
        runner.Progress += p => post(() => OnProgress(p));
        Selected = Rows[0];
        // Padrão: a unidade do Windows (onde costumam estar os jogos).
        SelectedDrive = Drives.FirstOrDefault(d => d.Root.Equals(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase))
                        ?? Drives.FirstOrDefault();
        Selected.IsSelected = true;
        Reload();
    }

    public IReadOnlyList<BenchmarkRow> Rows { get; }

    /// <summary>Unidades para os testes de disco e de carregamento (HD, SSD, externo).</summary>
    public IReadOnlyList<DriveChoice> Drives { get; } = DriveChoice.List();
    [ObservableProperty] public partial DriveChoice? SelectedDrive { get; set; }

    /// <summary>Tamanho do arquivo do teste de disco (do ResetExplode): maior pega o disco depois do cache dele.</summary>
    public IReadOnlyList<DiskSizeChoice> DiskSizes { get; } = [new(512, "512 MB"), new(1024, "1 GB"), new(4096, "4 GB")];
    [ObservableProperty] public partial DiskSizeChoice DiskSize { get; set; } = new(1024, "1 GB"); // igual ao da lista (record)

    partial void OnDiskSizeChanged(DiskSizeChoice value)
    {
        if (Rows is not null)
            Reload();
    }

    /// <summary>"Arquivo de 4 GB, sem cache do Windows": cada tamanho tem o seu histórico (a nota muda com o tamanho).</summary>
    public static string DiskConfig(DiskSizeChoice size) => BenchmarkCatalog.Disk.Config.Replace("1 GB", size.Label, StringComparison.Ordinal);

    // Trocar a unidade mostra a nota e o histórico de disco e carregamento daquela unidade.
    partial void OnSelectedDriveChanged(DriveChoice? value)
    {
        if (Rows is not null)
            Reload();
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

    /// <summary>Nota para a tela: segundos com uma casa (menos é melhor), o resto inteiro.</summary>
    public static string Score(string testId, double score) =>
        BenchmarkCatalog.Find(testId)?.LowerIsBetter == true ? score.ToString("0.0", PtBr) : score.ToString("N0", PtBr);
    public ObservableCollection<BenchmarkHistoryRow> History { get; } = [];

    [ObservableProperty] public partial BenchmarkRow Selected { get; private set; }
    [ObservableProperty] public partial bool IsRunning { get; private set; }
    [ObservableProperty] public partial string? RunningName { get; private set; }
    [ObservableProperty] public partial string StageText { get; private set; } = "";
    [ObservableProperty] public partial double ProgressFraction { get; private set; }
    [ObservableProperty] public partial string TempText { get; private set; } = "";
    [ObservableProperty] public partial string? WarningText { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }
    /// <summary>Pontos do gráfico do histórico (nota de cada execução concluída, da mais antiga para a mais nova).</summary>
    [ObservableProperty] public partial IReadOnlyList<Point> ChartPoints { get; private set; } = [];
    [ObservableProperty] public partial string ChartRange { get; private set; } = "";

    public const double ChartWidth = 560, ChartHeight = 120;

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

    [RelayCommand]
    private async Task RunAsync(BenchmarkRow row)
    {
        if (IsRunning)
            return;
        Select(row);
        if (busyElsewhere())
        {
            Message = BusyMessage;
            return;
        }
        if (row.Test.UsesGpu && gpuProtected())
        {
            Message = "A placa de vídeo está marcada como protegida (aba Testes ao vivo): os benchmarks de GPU não rodam nela.";
            return;
        }
        Message = null;
        IsRunning = true;
        RunningName = row.Name;
        StageText = "Preparando";
        ProgressFraction = 0;
        TempText = "";
        WarningText = null;
        cts = new CancellationTokenSource();
        try
        {
            // Disco e carregamento: a unidade entra na configuração (a comparação só junta a mesma unidade).
            var drive = row.Test.UsesDrive ? SelectedDrive ?? Drives.FirstOrDefault() : null;
            var config = row.Test == BenchmarkCatalog.Disk ? DiskConfig(DiskSize) : row.Test.Config;
            var test = drive is null ? row.Test with { Config = config } : row.Test with { Config = $"{config} · unidade {drive.Label}" };
            var result = await runner.RunAsync(test, engineFor(row.Test, drive?.Root, DiskSize.Mb), limits(), parts(), cts.Token);
            Finished?.Invoke(result);
            try { store.Save(result); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não foi possível salvar o resultado: " + ex.Message; }
            Reload();
            if (Message is null)
                Message = Summary(result);
        }
        finally
        {
            IsRunning = false;
            RunningName = null;
            cts.Dispose();
            cts = null;
        }
    }

    [RelayCommand]
    private void Stop() => cts?.Cancel();

    [RelayCommand]
    private void Delete(BenchmarkHistoryRow row)
    {
        try { store.Delete(row.Result.Id); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não foi possível apagar: " + ex.Message; }
        Reload();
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
        return text + " Anote o que mudou no histórico abaixo.";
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
            var last = history.Where(h => h.TestId == row.Test.Id && h.Score is not null && OnShownDrive(h)).MaxBy(h => h.StartedAt);
            row.ScoreText = last?.Score is { } s ? Score(row.Test.Id, s) : "-";
            row.UnitText = last is null ? (row.Test.UsesDrive ? "ainda não rodou nesta unidade" : "ainda não rodou") : row.Test.Unit;
            row.WhenText = last?.StartedAt.ToLocalTime().ToString("dd/MM 'às' HH:mm", PtBr);
            var c = last is null ? null : BenchmarkComparison.Of(last, history);
            row.ChangeText = c?.Text;
            row.ChangeKind = c?.Change.ToString();
            row.Reliable = last?.Reliable == true;
        }
        FillHistory();
    }

    private void FillHistory()
    {
        History.Clear();
        var mine = history.Where(h => h.TestId == Selected.Test.Id && OnShownDrive(h)).OrderByDescending(h => h.StartedAt).ToList();
        foreach (var r in mine)
            History.Add(new BenchmarkHistoryRow(r, BenchmarkComparison.Of(r, mine), SaveNote));

        var scored = mine.Where(h => h.Score is not null).OrderBy(h => h.StartedAt).Select(h => h.Score!.Value).ToList();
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

    public void StopNow() => cts?.Cancel();
}
