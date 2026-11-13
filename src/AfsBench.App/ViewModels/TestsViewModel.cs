using System.Globalization;
using AfsBench.Core.Formatting;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Testing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Faixa de cor dos medidores. "Perigo" é o ponto onde o AfsBench corta o teste, não onde a peça estraga.</summary>
public enum Zone { Ok, Alerta, Perigo }

/// <summary>Medidor grande de temperatura: valor, máximo da sessão e quanto falta até o corte.</summary>
public sealed partial class TempTile(string title) : ObservableObject
{
    public string Title { get; } = title;
    [ObservableProperty] public partial string ValueText { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial string MaxText { get; private set; } = "máx. -";
    [ObservableProperty] public partial string LimitText { get; private set; } = "";
    [ObservableProperty] public partial double Fraction { get; private set; }
    [ObservableProperty] public partial Zone Zone { get; private set; }

    public void Update(double? temp, double? max, double limit)
    {
        ValueText = Units.Format(temp, "°C", 1);
        MaxText = max is null ? "máx. -" : "máx. " + Units.Format(max, "°C", 1);
        LimitText = $"limite {limit:0} °C";
        Fraction = temp is { } t ? Math.Clamp(t / limit, 0, 1) : 0;
        Zone = temp is not { } v ? Zone.Ok
            : v >= limit ? Zone.Perigo
            : v >= limit - ThermalLimits.WarningBandC ? Zone.Alerta
            : Zone.Ok;
    }

    public void Reset()
    {
        ValueText = Units.NoReading;
        MaxText = "máx. -";
        Fraction = 0;
        Zone = Zone.Ok;
    }
}

public sealed partial class ProfileItem(TestProfile profile) : ObservableObject
{
    public TestProfile Profile { get; } = profile;
    public string Name => Profile.Name;
    public string Description => Profile.Description;
    public string DurationText => $"{Profile.Total.TotalMinutes:0} min";
    [ObservableProperty] public partial bool IsSelected { get; set; }
}

public sealed record StatRow(string Name, string Min, string Avg, string Max);

public sealed record TestResultView(string OutcomeText, string? Reason, Zone Zone, string Summary, IReadOnlyList<StatRow> Rows);

/// <summary>Tela "Testes ao vivo": escolhe o perfil, roda, mostra números grandes e o resultado.</summary>
public sealed partial class TestsViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly (Metric Metric, string Name, string Unit, int Decimals)[] ResultMetrics =
    [
        (Metric.CpuTemp, "Temperatura CPU", "°C", 1), (Metric.GpuTemp, "Temperatura GPU", "°C", 1),
        (Metric.GpuHotSpot, "Hotspot GPU", "°C", 1), (Metric.CpuLoad, "Uso CPU", "%", 0), (Metric.GpuLoad, "Uso GPU", "%", 0),
        (Metric.CpuClock, "Clock CPU", "MHz", 0), (Metric.GpuClock, "Clock GPU", "MHz", 0),
        (Metric.CpuPower, "Consumo CPU", "W", 1), (Metric.GpuPower, "Consumo GPU", "W", 1),
        (Metric.RamLoad, "RAM em uso", "%", 0), (Metric.VramUsedMb, "VRAM em uso", "MB", 0),
    ];

    private readonly TestRunner runner;
    private readonly SettingsStore settings;
    private readonly Func<string?> gpuId;
    private readonly Action<Action> postToUi;
    private CancellationTokenSource? cts;
    private double? cpuMax, gpuMax;

    private readonly Action<TestResult>? onFinished;
    private readonly CpuPowerCheck powerCheck = new();

    public const string UnreliableText = "não confiável";

    public TestsViewModel(TestRunner runner, SettingsStore settings, Func<string?> gpuId, Action<Action> postToUi,
        Action<TestResult>? onFinished = null)
    {
        this.onFinished = onFinished;
        this.runner = runner;
        this.settings = settings;
        this.gpuId = gpuId;
        this.postToUi = postToUi;
        Profiles = TestProfiles.All.Select(p => new ProfileItem(p)).ToList();
        Selected = Profiles[0];
        runner.Progress += p => postToUi(() => Apply(p));
    }

    public IReadOnlyList<ProfileItem> Profiles { get; }
    public TempTile CpuTemp { get; } = new("TEMP. CPU");
    public TempTile GpuTemp { get; } = new("TEMP. GPU");

    [ObservableProperty] public partial ProfileItem Selected { get; set; }
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand))]
    public partial bool IsRunning { get; private set; }
    [ObservableProperty] public partial string StageText { get; private set; } = "Parado";
    [ObservableProperty] public partial string RemainingText { get; private set; } = "00:00";
    [ObservableProperty] public partial string StageRemainingText { get; private set; } = "";
    [ObservableProperty] public partial string CpuLoadText { get; private set; } = "-";
    [ObservableProperty] public partial string GpuLoadText { get; private set; } = "-";
    [ObservableProperty] public partial string CpuPowerText { get; private set; } = "-";
    [ObservableProperty] public partial string GpuPowerText { get; private set; } = "-";
    [ObservableProperty] public partial string FpsText { get; private set; } = "-";
    [ObservableProperty] public partial string? GuardText { get; private set; }
    [ObservableProperty] public partial Zone GuardZone { get; private set; }
    [ObservableProperty] public partial TestResultView? Result { get; private set; }

    /// <summary>Marca a placa de vídeo atual como protegida (teste de GPU bloqueado nela). Fica salvo.</summary>
    public bool GpuProtected
    {
        get => gpuId() is { } id && settings.Load().ProtectedComponentIds.Contains(id);
        set
        {
            if (gpuId() is not { } id)
                return;
            var s = settings.Load();
            var ids = s.ProtectedComponentIds.Where(x => x != id).ToList();
            if (value)
                ids.Add(id);
            settings.Save(s with { ProtectedComponentIds = ids });
            OnPropertyChanged();
        }
    }

    partial void OnSelectedChanged(ProfileItem value)
    {
        foreach (var p in Profiles)
            p.IsSelected = ReferenceEquals(p, value);
    }

    [RelayCommand]
    private void SelectProfile(ProfileItem item)
    {
        if (!IsRunning)
            Selected = item;
    }

    private bool CanStart() => !IsRunning;
    private bool CanStop() => IsRunning;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        Result = null;
        GuardText = null;
        cpuMax = gpuMax = null;
        CpuTemp.Reset();
        GpuTemp.Reset();
        FpsText = "-";
        IsRunning = true;
        StageText = "Preparando";
        cts = new CancellationTokenSource();
        try
        {
            var result = await runner.RunAsync(Selected.Profile, new RunOptions(GpuProtected: GpuProtected), cts.Token)
                with { CpuPowerUnreliable = powerCheck.Unreliable };
            try { onFinished?.Invoke(result); }
            catch (Exception) { /* salvar o resultado nunca derruba a tela */ }
            Result = ToView(result);
            StageText = Result.OutcomeText switch { "CONCLUÍDO" => "Concluído", "ABORTADO" => "Abortado", "INTERROMPIDO" => "Interrompido", _ => "Erro" };
        }
        finally
        {
            IsRunning = false;
            RemainingText = "00:00";
            StageRemainingText = "";
            cts.Dispose();
            cts = null;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop() => cts?.Cancel();

    /// <summary>Para o teste na hora (fechamento do programa).</summary>
    public void StopNow() => cts?.Cancel();

    /// <summary>Fora de um teste: mostra os valores atuais nos medidores, com o limite que seria usado.</summary>
    public void Preview(SensorSnapshot s)
    {
        if (IsRunning)
            return;
        // Depois de um teste, o "máx." do teste continua na tela até o próximo começar.
        var keepMax = Result is not null;
        CpuTemp.Update(SensorPicker.CpuTemp(s), keepMax ? cpuMax : null, ThermalLimits.CpuLimit(ThermalLimits.DetectCpuTjMax(s), null));
        GpuTemp.Update(SensorPicker.GpuTemp(s), keepMax ? gpuMax : null, ThermalLimits.GpuLimit(null));
        CpuLoadText = Units.Format(SensorPicker.CpuLoad(s), "%");
        GpuLoadText = Units.Format(SensorPicker.GpuLoad(s), "%");
        CpuPowerText = CpuPowerFormat(s);
        GpuPowerText = Units.Format(SensorPicker.GpuPower(s), "W");
    }

    public void Apply(TestProgress p)
    {
        StageText = p.Stage switch
        {
            TestStage.Preparando => "Preparando",
            TestStage.Aquecendo => "Aquecendo",
            TestStage.Testando => "Testando",
            TestStage.Resfriando => "Resfriando",
            _ => "Finalizado",
        };
        RemainingText = Clock(p.TotalRemaining);
        StageRemainingText = p.Stage is TestStage.Aquecendo or TestStage.Testando or TestStage.Resfriando
            ? $"etapa: {Clock(p.StageRemaining)}" : "";

        var cpu = SensorPicker.CpuTemp(p.Snapshot);
        var gpu = SensorPicker.GpuTemp(p.Snapshot);
        if (cpu is { } c && (cpuMax is null || c > cpuMax)) cpuMax = c;
        if (gpu is { } g && (gpuMax is null || g > gpuMax)) gpuMax = g;
        CpuTemp.Update(cpu, cpuMax, p.Limits.CpuC);
        GpuTemp.Update(gpu, gpuMax, p.Limits.GpuC);

        CpuLoadText = Units.Format(SensorPicker.CpuLoad(p.Snapshot), "%");
        GpuLoadText = Units.Format(SensorPicker.GpuLoad(p.Snapshot), "%");
        CpuPowerText = CpuPowerFormat(p.Snapshot);
        GpuPowerText = Units.Format(SensorPicker.GpuPower(p.Snapshot), "W");
        FpsText = p.Fps is { } fps and > 0 ? fps.ToString("0", PtBr) : "-";

        GuardText = p.Guard.Message;
        GuardZone = p.Guard.Level == GuardLevel.Ok ? Zone.Ok : Zone.Alerta;
    }

    /// <summary>Consumo da CPU, ou "não confiável" quando o sensor já marcou um valor impossível.</summary>
    private string CpuPowerFormat(SensorSnapshot s) =>
        powerCheck.Observe(s) ? UnreliableText : Units.Format(SensorPicker.CpuPower(s), "W");

    private static string Clock(TimeSpan t) => $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";

    private static TestResultView ToView(TestResult r)
    {
        var rows = ResultMetrics
            .Where(m => r.Stats[m.Metric].Count > 0)
            .Select(m =>
            {
                var s = r.Stats[m.Metric];
                if (m.Metric == Metric.CpuPower && r.CpuPowerUnreliable)
                    return new StatRow(m.Name, "", UnreliableText, "");
                return new StatRow(m.Name, Units.Format(s.Min, m.Unit, m.Decimals), Units.Format(s.Average, m.Unit, m.Decimals), Units.Format(s.Max, m.Unit, m.Decimals));
            })
            .ToList();
        if (r.Stats.Fps.Count > 0)
        {
            rows.Add(new("FPS", Units.Format(r.Stats.Fps.Min, ""), Units.Format(r.Stats.Fps.Average, ""), Units.Format(r.Stats.Fps.Max, "")));
            rows.Add(new("1% low", "", Units.Format(r.Stats.OnePercentLowFps, "FPS"), ""));
            rows.Add(new("0,1% low", "", Units.Format(r.Stats.PointOnePercentLowFps, "FPS"), ""));
        }

        var (text, zone) = r.Outcome switch
        {
            TestOutcome.Concluido => ("CONCLUÍDO", Zone.Ok),
            TestOutcome.Interrompido => ("INTERROMPIDO", Zone.Alerta),
            TestOutcome.Abortado => ("ABORTADO", Zone.Perigo),
            _ => ("ERRO", Zone.Perigo),
        };
        var duration = r.EndedAt - r.StartedAt;
        var summary = $"{r.Profile.Name} · {Clock(duration)} · erros de memória: {r.MemoryErrors} · erros de hardware: {r.HardwareErrors}";
        return new TestResultView(text, r.Reason, zone, summary, rows);
    }
}
