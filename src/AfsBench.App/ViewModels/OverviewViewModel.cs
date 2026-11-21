using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

public sealed record HealthRow(HealthItem Item)
{
    public string Title => Item.Title;
    public string Detail => Item.Detail;
    public string Mark => Item.Level switch { HealthLevel.Ok => "✓", HealthLevel.SemDado => "?", _ => "!" };
    public string Level => Item.Level.ToString();
}

public sealed record ActivityRow(string Icon, string Title, string Detail, string When);

/// <summary>
/// Tela inicial: o PC em uma linha, temperaturas dos últimos 15 minutos, a saúde do PC e as últimas atividades.
/// Recebe cada leitura dos sensores (<see cref="Add"/>, na thread da interface) e relê os arquivos salvos a cada 30 s.
/// </summary>
public sealed partial class OverviewViewModel(
    Func<HardwareInventory?> inventory, Func<(double CpuC, double GpuC)> limits, Func<IReadOnlyList<TestRecord>> tests,
    Func<IReadOnlyList<BenchmarkResult>> benchmarks, Func<IReadOnlyList<GameSessionRecord>> sessions, TimeProvider time) : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    public const int ChartSeconds = 15 * 60;
    public const double ChartWidth = 900, ChartHeight = 160;
    private const double ChartMaxC = 100;

    private readonly Queue<(DateTimeOffset At, double? Cpu, double? Gpu)> history = new();
    private SensorSnapshot? latest;
    private int ticks;

    /// <summary>Liga e desliga o aviso de USB (salvo nas configurações pelo App).</summary>
    public Func<bool>? GetDeviceToasts { get; init; }
    public Action<bool>? SetDeviceToasts { get; init; }

    public bool DeviceToasts
    {
        get => GetDeviceToasts?.Invoke() ?? true;
        set
        {
            SetDeviceToasts?.Invoke(value);
            OnPropertyChanged();
        }
    }

    [ObservableProperty] public partial string PcTitle { get; private set; } = "Seu PC";
    [ObservableProperty] public partial string PcSubtitle { get; private set; } = "Lendo as peças...";
    [ObservableProperty] public partial string CpuNow { get; private set; } = "-";
    [ObservableProperty] public partial string GpuNow { get; private set; } = "-";
    [ObservableProperty] public partial IReadOnlyList<Point> CpuLine { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<Point> GpuLine { get; private set; } = [];
    [ObservableProperty] public partial string ChartNote { get; private set; } = "O gráfico enche conforme o AfsBench fica aberto.";
    public ObservableCollection<HealthRow> Health { get; } = [];
    public ObservableCollection<ActivityRow> Activity { get; } = [];

    public void Add(SensorSnapshot snapshot)
    {
        latest = snapshot;
        var now = time.GetUtcNow();
        var cpu = SensorPicker.CpuTemp(snapshot);
        var gpu = SensorPicker.GpuTemp(snapshot);
        history.Enqueue((now, cpu, gpu));
        while (history.Count > 0 && now - history.Peek().At > TimeSpan.FromSeconds(ChartSeconds))
            history.Dequeue();
        CpuNow = Units.Format(cpu, "°C");
        GpuNow = Units.Format(gpu, "°C");
        CpuLine = Line(now, h => h.Cpu);
        GpuLine = Line(now, h => h.Gpu);
        var span = now - history.Peek().At;
        ChartNote = span < TimeSpan.FromMinutes(1)
            ? "O gráfico enche conforme o AfsBench fica aberto (até 15 minutos)."
            : $"Últimos {Math.Max(1, (int)span.TotalMinutes)} minutos. Escala de 0 a {ChartMaxC:0} °C.";
        // Saúde a cada leitura é barato; arquivos salvos (testes, benchmarks, partidas) só a cada 30 leituras.
        if (ticks++ % 30 == 0)
            Refresh();
        else
            RefreshHealth();
    }

    public void Refresh()
    {
        if (inventory() is { } inv)
        {
            var gpu = inv.Gpus.FirstOrDefault()?.Name;
            var cpu = inv.Cpus.FirstOrDefault()?.Name;
            PcTitle = string.Join(" + ", new[] { gpu is null ? null : OverlayDataBuilder.ShortGpu(gpu), cpu is null ? null : OverlayDataBuilder.ShortCpu(cpu) }
                .Where(s => s is not null)) is { Length: > 0 } t ? t : "Seu PC";
            PcSubtitle = $"{Units.FormatBytes(inv.Memory.Sum(m => m.CapacityBytes))} de RAM · {inv.Os.Name}";
        }
        RefreshHealth();
        RefreshActivity();
    }

    private void RefreshHealth()
    {
        IReadOnlyList<TestRecord> saved;
        try { saved = tests(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { saved = []; }
        var (cpuLimit, gpuLimit) = limits();
        var items = PcHealth.Check(inventory(), latest, cpuLimit, gpuLimit, saved, time.GetUtcNow());
        if (Health.Select(h => h.Item).SequenceEqual(items))
            return;
        Health.Clear();
        foreach (var i in items.OrderBy(i => i.Level switch { HealthLevel.Problema => 0, HealthLevel.Atencao => 1, HealthLevel.SemDado => 2, _ => 3 }))
            Health.Add(new HealthRow(i));
    }

    private void RefreshActivity()
    {
        var rows = new List<(DateTimeOffset At, ActivityRow Row)>();
        try
        {
            foreach (var b in benchmarks().Where(b => b.Score is not null).OrderByDescending(b => b.StartedAt).Take(3))
                rows.Add((b.StartedAt, new("", b.Name, $"{b.Score!.Value.ToString("N0", PtBr)} {BenchmarkCatalog.Find(b.TestId)?.Unit}", When(b.StartedAt))));
            foreach (var t in tests().OrderByDescending(t => t.StartedAt).Take(2))
                rows.Add((t.StartedAt, new("", t.Profile, t.Outcome == nameof(TestOutcome.Concluido) ? "Rodou até o fim" : t.Reason ?? t.Outcome, When(t.StartedAt))));
            foreach (var s in sessions().OrderByDescending(s => s.StartedAt).Take(3))
                rows.Add((s.StartedAt, new("", s.Game.Name, $"Média de {Math.Round(s.Fps.Average):0} FPS", When(s.StartedAt))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Activity.Clear();
        foreach (var (_, row) in rows.OrderByDescending(r => r.At).Take(6))
            Activity.Add(row);
    }

    private IReadOnlyList<Point> Line(DateTimeOffset now, Func<(DateTimeOffset At, double? Cpu, double? Gpu), double?> pick)
    {
        var points = new List<Point>(history.Count);
        foreach (var h in history)
        {
            if (pick(h) is not { } v)
                continue;
            var x = ChartWidth - (now - h.At).TotalSeconds / ChartSeconds * ChartWidth;
            points.Add(new Point(x, ChartHeight - Math.Clamp(v / ChartMaxC, 0, 1) * ChartHeight));
        }
        return points;
    }

    private static string When(DateTimeOffset t) => t.ToLocalTime().ToString("dd/MM 'às' HH:mm", PtBr);
}
