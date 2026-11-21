using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

/// <summary>Um jogo na tabela de FPS esperado.</summary>
public sealed record EstimateRow(string Name, string Genre, string Fps, string Low, string Limiter, string? Measured)
{
    public bool HasMeasured => Measured is not null;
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

        // FPS que o AfsBench já mediu jogando (só faz sentido com as peças deste PC).
        var played = thisCpu && thisGpu ? sessions() : [];
        Rows.Clear();
        foreach (var g in FpsEstimator.Games)
        {
            var cap = int.TryParse(Cap.Split(' ')[0], out var c) ? c : 0;
            var e = FpsEstimator.Estimate(g, gpu.Value, cpu.Value, Resolution, Preset, Upscaling, cap);
            Rows.Add(new EstimateRow(g.Name, g.Genre, e.Avg.ToString("0", PtBr), e.Low1.ToString("0", PtBr),
                e.Limiter switch { FpsLimiter.Gpu => "placa de vídeo", FpsLimiter.Cpu => "processador", FpsLimiter.UserCap => "seu limite", _ => "trava do jogo" },
                Measured(g.Name, played)));
        }
    }

    private static string? Measured(string game, IReadOnlyList<GameSessionRecord> played)
    {
        var mine = played.Where(s => Same(s.Game.Name, game)).ToList();
        if (mine.Count == 0)
            return null;
        var secs = mine.Sum(s => s.Fps.Measured.TotalSeconds);
        var avg = secs > 0 ? mine.Sum(s => s.Fps.Average * s.Fps.Measured.TotalSeconds) / secs : mine.Average(s => s.Fps.Average);
        return $"medido: {Math.Round(avg).ToString("0", PtBr)} FPS";
    }

    /// <summary>"Minecraft" casa com "Minecraft 1.21"; "VALORANT" com "Valorant".</summary>
    private static bool Same(string played, string catalog) =>
        played.Equals(catalog, StringComparison.OrdinalIgnoreCase) || played.StartsWith(catalog + " ", StringComparison.OrdinalIgnoreCase);
}
