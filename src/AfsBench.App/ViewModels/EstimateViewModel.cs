using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

/// <summary>Um jogo na tabela de FPS esperado.</summary>
/// <param name="Source">"medido (3 partidas, 1920x1080)", "simulado pelos seus jogos" ou "tabela".</param>
public sealed record EstimateRow(string Name, string Genre, string Fps, string Low, string Limiter, string Source, FpsSource Kind)
{
    public bool IsMeasured => Kind == FpsSource.Medido;
    public bool IsSimulated => Kind == FpsSource.Simulado;
}

/// <summary>
/// FPS esperado e gargalo teórico: quanto 32 jogos populares devem rodar com este processador e esta placa (ou com
/// outra combinação escolhida, para montar PC de teste), sem precisar jogar. É uma estimativa por tabela, não medição.
/// </summary>
public sealed partial class EstimateViewModel : ObservableObject
{
    public const string ThisPc = "Este PC";
    public const double BarWidth = 560;
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly Func<HardwareInventory?> inventory;
    private readonly Func<IReadOnlyList<BenchmarkResult>> benchmarks;
    private readonly Func<IReadOnlyList<GameSessionRecord>> sessions;

    /// <summary>Partidas importadas de outros PCs (banco de FPS); montado no App.</summary>
    public Func<IReadOnlyList<GameSessionRecord>>? Database { get; init; }
    /// <summary>Exporta o banco (este PC + importados) e devolve o arquivo; montado no App.</summary>
    public Func<string?>? ExportDatabase { get; init; }
    /// <summary>Escolhe um .afsbench e soma ao banco; devolve quantas partidas entraram (null = cancelou ou arquivo ruim).</summary>
    public Func<Task<(int Added, string Name)?>>? ImportDatabase { get; init; }

    [ObservableProperty] public partial string? DbMessage { get; private set; }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Export()
    {
        try { DbMessage = ExportDatabase?.Invoke() is { } file ? $"Banco salvo em {file}. Leve para o HD externo ou para o PC principal." : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { DbMessage = "Não deu para salvar: " + ex.Message; }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task ImportAsync()
    {
        if (ImportDatabase is null)
            return;
        try
        {
            var r = await ImportDatabase();
            if (r is not { } ok)
                return;
            DbMessage = ok.Added == 0 ? $"{ok.Name}: nenhuma partida nova (já estavam no banco)." : $"{ok.Name}: {ok.Added} partida(s) somada(s) ao banco.";
            Refresh();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { DbMessage = "Não deu para importar: " + ex.Message; }
    }

    public EstimateViewModel(Func<HardwareInventory?> inventory, Func<IReadOnlyList<BenchmarkResult>> benchmarks,
        Func<IReadOnlyList<GameSessionRecord>> sessions)
    {
        this.inventory = inventory;
        this.benchmarks = benchmarks;
        this.sessions = sessions;
        CpuChoices = [ThisPc, .. FpsEstimator.CpuTable.Select(c => c.Key)];
        GpuChoices = [ThisPc, .. FpsEstimator.GpuTable.Select(g => g.Key)];
    }

    public IReadOnlyList<string> CpuChoices { get; }
    public IReadOnlyList<string> GpuChoices { get; }
    public IReadOnlyList<string> Resolutions => FpsEstimator.Resolutions;
    public IReadOnlyList<string> Presets => FpsEstimator.Presets;
    public IReadOnlyList<string> Upscalings => FpsEstimator.Upscalings;
    public IReadOnlyList<string> Caps { get; } = [.. FpsEstimator.Caps.Select(c => c == 0 ? "Sem limite" : $"{c} FPS")];
    public ObservableCollection<EstimateRow> Rows { get; } = [];

    [ObservableProperty] public partial string SelectedCpu { get; set; } = ThisPc;
    [ObservableProperty] public partial string SelectedGpu { get; set; } = ThisPc;
    [ObservableProperty] public partial string Resolution { get; set; } = "1920x1080";
    [ObservableProperty] public partial string Preset { get; set; } = "Alto";
    [ObservableProperty] public partial string Upscaling { get; set; } = "Desligado";
    [ObservableProperty] public partial string Cap { get; set; } = "Sem limite";

    [ObservableProperty] public partial string CpuText { get; private set; } = "";
    [ObservableProperty] public partial string GpuText { get; private set; } = "";
    [ObservableProperty] public partial string BalanceText { get; private set; } = "";
    [ObservableProperty] public partial Avalonia.Thickness BalanceDot { get; private set; }

    partial void OnSelectedCpuChanged(string value) => Refresh();
    partial void OnSelectedGpuChanged(string value) => Refresh();
    partial void OnResolutionChanged(string value) => Refresh();
    partial void OnPresetChanged(string value) => Refresh();
    partial void OnUpscalingChanged(string value) => Refresh();
    partial void OnCapChanged(string value) => Refresh();

    public void Refresh()
    {
        var inv = inventory();
        var benches = benchmarks();
        double? Last(string id) => benches.Where(b => b.TestId == id && b.Score is not null).MaxBy(b => b.StartedAt)?.Score;

        var thisCpu = SelectedCpu == ThisPc;
        var thisGpu = SelectedGpu == ThisPc;
        var cpuName = thisCpu ? inv?.Cpus.FirstOrDefault()?.Name : SelectedCpu;
        var gpuName = thisGpu ? inv?.Gpus.OrderByDescending(g => g.VramBytes ?? 0).FirstOrDefault()?.Name : SelectedGpu;
        var cpu = FpsEstimator.CpuIndex(cpuName, thisCpu ? Last(BenchmarkCatalog.CpuGame.Id) : null);
        var gpu = FpsEstimator.GpuIndex(gpuName, thisGpu ? Last(BenchmarkCatalog.GpuScene.Id) : null);
        CpuText = $"{cpuName ?? "processador ainda não lido"} · índice {cpu.Value.ToString("0", PtBr)} ({cpu.Source})";
        GpuText = $"{(gpuName is null ? "placa ainda não lida" : FpsEstimator.ShortGpuName(gpuName))} · índice {gpu.Value.ToString("0", PtBr)} ({gpu.Source})";

        var (ratio, text) = FpsEstimator.Balance(gpu.Value, cpu.Value);
        BalanceText = text;
        BalanceDot = new Avalonia.Thickness(FpsEstimator.BalancePosition(ratio) * (BarWidth - 16), 0, 0, 0);

        // Banco local: as partidas medidas neste PC. Os jogados mostram o medido; os outros, a tabela corrigida pelo
        // fator do PC (medido ÷ previsto nos jogos sem trava).
        // Deste PC: as partidas daqui (quando as peças são as deste PC) e as do banco com o mesmo processador e placa.
        var fromDb = (Database?.Invoke() ?? []).Where(s => FpsEstimator.SamePart(s.Cpu, cpuName, FpsEstimator.CpuKey)
                                                          && FpsEstimator.SamePart(s.Gpu, gpuName, FpsEstimator.GpuKey));
        var pool = (thisCpu && thisGpu ? sessions() : []).Concat(fromDb).DistinctBy(s => s.Id).ToList();
        var measured = FpsCalibration.Measure(pool);
        var factor = FpsCalibration.Factor(measured, gpu.Value, cpu.Value);
        FactorText = factor is { } f
            ? $"Fator do seu PC: {f.Value.ToString("0.00", PtBr)}x (a partir de {f.Games} jogo(s) que você jogou sem trava de FPS). Os jogos que você ainda não jogou usam a tabela corrigida por esse fator."
            : thisCpu && thisGpu
                ? "Jogue com o AfsBench aberto (sem limite de FPS) para ele aprender o seu PC: cada jogo medido corrige a estimativa dos outros."
                : "Nenhuma partida com essas peças no banco ainda: só a tabela. Importe os resultados do PC de teste para ele aprender.";

        var cap = int.TryParse(Cap.Split(' ')[0], out var c) ? c : 0;
        Rows.Clear();
        foreach (var g in FpsEstimator.Games)
        {
            var e = FpsEstimator.Estimate(g, gpu.Value, cpu.Value, Resolution, Preset, Upscaling);
            var limiter = Limiter(e.Limiter);
            var m = measured.FirstOrDefault(x => FpsEstimator.Find(x.Game) == g);
            if (m is not null)
            {
                Rows.Add(new EstimateRow(g.Name, g.Genre, Whole(m.Average), Whole(m.OnePercentLow), m.Capped ? "trava de FPS" : limiter,
                    $"medido ({m.Sessions} partida(s), {m.Width}x{m.Height})", FpsSource.Medido));
                continue;
            }
            double avg = e.Avg, low = e.Low1;
            var source = FpsSource.Tabela;
            if (factor is { } k && e.Limiter != FpsLimiter.Engine)
            {
                (avg, low, source) = (avg * k.Value, low * k.Value, FpsSource.Simulado);
            }
            if (cap > 0 && avg > cap)
            {
                (avg, low, limiter) = (cap, Math.Min(low, cap), "seu limite");
            }
            Rows.Add(new EstimateRow(g.Name, g.Genre, Whole(avg), Whole(low), limiter,
                source == FpsSource.Simulado ? "simulado pelos seus jogos" : "tabela", source));
        }
        // Jogos medidos que não estão na tabela também entram: é resultado real.
        foreach (var m in measured.Where(x => FpsEstimator.Find(x.Game) is null).OrderBy(x => x.Game, StringComparer.CurrentCultureIgnoreCase))
            Rows.Add(new EstimateRow(m.Game, "jogado por você", Whole(m.Average), Whole(m.OnePercentLow), m.Capped ? "trava de FPS" : "-",
                $"medido ({m.Sessions} partida(s), {m.Width}x{m.Height})", FpsSource.Medido));
    }

    [ObservableProperty] public partial string FactorText { get; private set; } = "";

    private static string Whole(double v) => Math.Round(v).ToString("0", PtBr);

    private static string Limiter(FpsLimiter l) => l switch
    {
        FpsLimiter.Gpu => "placa de vídeo",
        FpsLimiter.Cpu => "processador",
        FpsLimiter.UserCap => "seu limite",
        _ => "trava do jogo",
    };
}
