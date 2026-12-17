using System.Globalization;
using AfsBench.App.Presentation;
using AfsBench.Core.Formatting;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Testing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Faixa de cor dos medidores. "Perigo" é o ponto onde o AfsBench corta o teste, não onde a peça estraga.</summary>
public enum Zone { Ok, Alerta, Perigo }

/// <summary>
/// Escalas fixas das linhas do último minuto (docs/design-salvo/testes/testes-ao-vivo-quadros.html). Fixas para a
/// linha não esticar até encher o quadro: 100% de uso fica perto do topo, não grudado nele.
/// </summary>
public static class LiveScale
{
    public const double TempMin = 30, TempMax = 100;
    public const double LoadMin = 0, LoadMax = 105;
    public const double FpsMin = 0, FpsMax = 300;
    public const double PowerMin = 0, PowerMax = 160;
    public const double GpuClockMin = 0, GpuClockMax = 3200;
    public const double CpuClockMin = 0, CpuClockMax = 4;

    /// <summary>Onde a régua de temperatura começa (o "30 °C" do modelo).</summary>
    public const double RulerFromC = 30;
}

/// <summary>Medidor grande de temperatura: valor, máximo da sessão e quanto falta até o corte.</summary>
public sealed partial class TempTile(string title) : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public string Title { get; } = title;
    [ObservableProperty] public partial Zone Zone { get; private set; }

    /// <summary>O número do quadro, sem casa decimal e sem unidade (null mostra "sem leitura").</summary>
    [ObservableProperty] public partial string? Number { get; private set; }

    /// <summary>"17 °C até o limite de 95 °C".</summary>
    [ObservableProperty] public partial string HeadroomText { get; private set; } = "";

    /// <summary>Máximo do teste, curto: "máx. 78 °C" (vazio sem máximo).</summary>
    [ObservableProperty] public partial string MaxShort { get; private set; } = "";

    /// <summary>Posição na régua, de 30 °C (0) até o limite (1).</summary>
    [ObservableProperty] public partial double RulerFraction { get; private set; }

    public void Update(double? temp, double? max, double limit)
    {
        MaxShort = max is { } m ? $"máx. {m.ToString("0", PtBr)} °C" : "";
        Number = temp is { } n ? n.ToString("0", PtBr) : null;
        RulerFraction = temp is { } r && limit > LiveScale.RulerFromC
            ? Math.Clamp((r - LiveScale.RulerFromC) / (limit - LiveScale.RulerFromC), 0, 1) : 0;
        var limite = limit.ToString("0", PtBr);
        HeadroomText = temp is { } h
            ? $"{Math.Max(0, Math.Round(limit) - Math.Round(h)).ToString("0", PtBr)} °C até o limite de {limite} °C"
            : $"limite de {limite} °C";
        Zone = temp is not { } v ? Zone.Ok
            : v >= limit ? Zone.Perigo
            : v >= limit - ThermalLimits.WarningBandC ? Zone.Alerta
            : Zone.Ok;
    }

    public void Reset()
    {
        MaxShort = "";
        Number = null;
        RulerFraction = 0;
        Zone = Zone.Ok;
    }
}

public sealed partial class ProfileItem : ObservableObject
{
    private static readonly Dictionary<string, string> Short = new(StringComparer.Ordinal)
    {
        ["rapido-cpu"] = "Todos os núcleos em 100%",
        ["rapido-gpu"] = "Placa de vídeo no máximo",
        ["ram"] = "Grava e confere padrões na RAM livre",
        ["padrao-completo"] = "Processador, memória e placa de vídeo juntos",
        ["longo-cpu"] = "Processador em 100% por mais tempo",
        ["longo-gpu"] = "Placa de vídeo no máximo, intensidade alta",
        ["extremo-cpu"] = "Carga AVX2 pesada, confere se as contas dão certo",
        ["extremo-gpu"] = "Intensidade máxima, de olho no driver",
        ["extremo-pc"] = "Tudo no máximo junto, testa também a fonte",
    };

    public ProfileItem(TestProfile profile)
    {
        Profile = profile;
        // "Rápido: CPU" vira o nível "Rápido" e a peça "Processador". Sem nível no nome (Memória RAM): Padrão.
        var i = profile.Name.IndexOf(": ", StringComparison.Ordinal);
        Level = i > 0 ? profile.Name[..i] : "Padrão";
        var loads = profile.Loads;
        (PartName, IconKey) = loads switch
        {
            { Cpu: true, Gpu: true } => ("PC inteiro", "monitor"),
            { Gpu: true } => ("Placa de vídeo", "gpu"),
            { Cpu: true } => ("Processador", "cpu"),
            _ => ("Memória RAM", "memory"),
        };
        ShortDescription = Short.TryGetValue(profile.Id, out var s) ? s : profile.Description;
    }

    public TestProfile Profile { get; }
    public string Name => Profile.Name;
    public string Description => Profile.Description;
    public string DurationText => $"{Profile.Total.TotalMinutes:0} min";

    /// <summary>Rápido, Padrão, Longo ou Extremo.</summary>
    public string Level { get; }

    /// <summary>Processador, Placa de vídeo, PC inteiro ou Memória RAM.</summary>
    public string PartName { get; }

    /// <summary>Ícone da peça (Icon.cpu, Icon.gpu, Icon.monitor ou Icon.memory).</summary>
    public string IconKey { get; }

    public string ShortDescription { get; }

    /// <summary>O nível, só no primeiro teste de cada nível da lista (o título do grupo).</summary>
    public string? GroupHeader { get; internal set; }

    public bool IsQuick => Level == "Rápido";
    public bool IsStandard => Level == "Padrão";
    public bool IsLong => Level == "Longo";
    public bool IsExtreme => Level == "Extremo";
    public bool IsCpu => IconKey == "cpu";
    public bool IsGpu => IconKey == "gpu";
    public bool IsPc => IconKey == "monitor";
    public bool IsRam => IconKey == "memory";

    [ObservableProperty] public partial bool IsSelected { get; set; }
}

/// <summary>Uma etapa da barra do topo (aquecimento, teste, resfriamento): o tamanho é a duração dela.</summary>
public sealed partial class StageItem(string name) : ObservableObject
{
    public string Name { get; } = name;
    [ObservableProperty] public partial double Weight { get; internal set; } = 1;
    [ObservableProperty] public partial double Fill { get; internal set; }
    [ObservableProperty] public partial bool IsCurrent { get; internal set; }
    [ObservableProperty] public partial string Label { get; internal set; } = name;
}

public sealed record StatRow(string Name, string Min, string Avg, string Max);

public sealed record TestResultView(string OutcomeText, string? Reason, Zone Zone, string Summary, IReadOnlyList<StatRow> Rows);

/// <summary>
/// Tela "Testes ao vivo": a lista de testes por nível, o topo com a barra por etapas e o tempo que falta, a faixa do
/// limite e os 9 quadros com a linha do último minuto. No fim, o resultado.
/// </summary>
public sealed partial class TestsViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Pontos da linha de cada quadro: um por segundo, o último minuto.</summary>
    public const int LastMinutePoints = 60;

    /// <summary>Leituras mais próximas que isto da anterior não entram na linha (o anel cobre sempre 60 segundos).</summary>
    private static readonly TimeSpan PointEvery = TimeSpan.FromSeconds(0.95);

    private static readonly (Metric Metric, string Name, string Unit, int Decimals)[] ResultMetrics =
    [
        (Metric.CpuTemp, "Temperatura do processador", "°C", 1), (Metric.GpuTemp, "Temperatura da placa de vídeo", "°C", 1),
        (Metric.GpuHotSpot, "Hotspot da placa de vídeo", "°C", 1), (Metric.CpuLoad, "Uso do processador", "%", 0), (Metric.GpuLoad, "Uso da placa de vídeo", "%", 0),
        (Metric.CpuClock, "Clock do processador", "MHz", 0), (Metric.GpuClock, "Clock da placa de vídeo", "MHz", 0),
        (Metric.CpuPower, "Consumo do processador", "W", 1), (Metric.GpuPower, "Consumo da placa de vídeo", "W", 1),
        (Metric.RamLoad, "RAM em uso", "%", 0), (Metric.VramUsedMb, "VRAM em uso", "MB", 0),
    ];

    private readonly TestRunner runner;
    private readonly SettingsStore settings;
    private readonly Func<string?> gpuId;
    private readonly Action<Action> postToUi;
    private CancellationTokenSource? cts;
    private double? cpuMax, gpuMax;
    private TestProfile? running;
    private double cpuLimit = ThermalLimits.CpuFallbackC, gpuLimit = ThermalLimits.GpuDefaultC;
    private DateTimeOffset? lastPoint;
    // A última leitura veio do teste (Apply), não da prévia de fora do teste.
    private bool fromTest;

    private readonly Action<TestResult>? onFinished;
    private readonly CpuPowerCheck powerCheck = new();

    public const string UnreliableText = "não confiável";

    /// <summary>A Estabilidade (Benchmarks) está usando o mesmo motor de estresse.</summary>
    public const string StabilityRunningText = "A estabilidade está rodando em Benchmarks. Pare ela lá para usar os testes ao vivo.";

    /// <summary>Um benchmark ou o teste da memória está rodando.</summary>
    public const string BusyMessage = "Tem um benchmark ou um teste de memória rodando. Espere ele terminar para começar este teste.";

    /// <summary>Benchmark, Estabilidade da memória ou teste da memória rodando (o App liga). O teste ao vivo espera.</summary>
    public Func<bool>? BusyElsewhere { get; init; }

    /// <summary>O motivo de não dar para começar agora (outro teste usa o PC), ou null.</summary>
    public string? BusyText => IsRunning ? null
        : runner.IsRunning ? StabilityRunningText
        : BusyElsewhere?.Invoke() == true ? BusyMessage
        : null;

    // O último motivo avisado (null = livre); começa "não avisado" para a primeira chamada sempre atualizar.
    private string? lastBusy;
    private bool busyKnown;

    public TestsViewModel(TestRunner runner, SettingsStore settings, Func<string?> gpuId, Action<Action> postToUi,
        Action<TestResult>? onFinished = null)
    {
        this.onFinished = onFinished;
        this.runner = runner;
        this.settings = settings;
        this.gpuId = gpuId;
        this.postToUi = postToUi;
        Profiles = TestProfiles.All.Select(p => new ProfileItem(p)).ToList();
        string? nivel = null;
        foreach (var p in Profiles)
        {
            p.GroupHeader = p.Level != nivel ? p.Level : null;
            nivel = p.Level;
        }
        Selected = Profiles[0];
        // Andamento que não é de um teste desta tela (a Estabilidade de Benchmarks usa o mesmo motor) é ignorado.
        runner.Progress += p => postToUi(() =>
        {
            if (running is not null)
                Apply(p);
        });
    }

    public IReadOnlyList<ProfileItem> Profiles { get; }
    public TempTile CpuTemp { get; } = new("Processador, temperatura");
    public TempTile GpuTemp { get; } = new("Placa de vídeo, temperatura");

    /// <summary>Aquecimento, teste e resfriamento. Sempre os mesmos 3 objetos; só os números mudam.</summary>
    public IReadOnlyList<StageItem> Stages { get; } = [new("Aquecimento"), new("Teste"), new("Resfriamento")];

    // Linhas do último minuto (anéis de 60, criados uma vez).
    public RollingSeries CpuTempSpark { get; } = new(LastMinutePoints);
    public RollingSeries GpuTempSpark { get; } = new(LastMinutePoints);
    public RollingSeries FpsSpark { get; } = new(LastMinutePoints);
    public RollingSeries CpuLoadSpark { get; } = new(LastMinutePoints);
    public RollingSeries GpuLoadSpark { get; } = new(LastMinutePoints);
    public RollingSeries GpuClockSpark { get; } = new(LastMinutePoints);
    public RollingSeries CpuPowerSpark { get; } = new(LastMinutePoints);
    public RollingSeries GpuPowerSpark { get; } = new(LastMinutePoints);
    public RollingSeries CpuClockSpark { get; } = new(LastMinutePoints);

    [ObservableProperty] public partial ProfileItem Selected { get; set; }
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand))]
    public partial bool IsRunning { get; private set; }
    [ObservableProperty] public partial string StageText { get; private set; } = "Parado";
    [ObservableProperty] public partial string StageRemainingText { get; private set; } = "";
    [ObservableProperty] public partial string? GuardText { get; private set; }
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(ShowResultCommand))] [NotifyPropertyChangedFor(nameof(ResultHidden))]
    public partial TestResultView? Result { get; private set; }

    /// <summary>O resultado está no lugar dos quadros (logo depois do teste). "Ver ao vivo" volta aos quadros.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ResultHidden))]
    public partial bool ShowingResult { get; private set; }

    /// <summary>Há um resultado, mas os quadros estão na tela: aparece o botão "Ver resultado".</summary>
    public bool ResultHidden => Result is not null && !ShowingResult;

    // Topo: o tempo que falta, grande ("7:48"), e "faltam, de 14:00".
    [ObservableProperty] public partial string ClockText { get; private set; } = "0:00";
    [ObservableProperty] public partial string ClockSub { get; private set; } = "";

    /// <summary>A faixa do limite: quando o AfsBench para sozinho, ou o aviso do guarda de segurança.</summary>
    [ObservableProperty] public partial string LimitText { get; private set; } = "";
    [ObservableProperty] public partial bool GuardIsWarning { get; private set; }

    // Números dos quadros (sem unidade; null mostra "sem leitura") e a linha de baixo (mín., média e máx. do minuto).
    [ObservableProperty] public partial string? CpuLoadValue { get; private set; }
    [ObservableProperty] public partial string? GpuLoadValue { get; private set; }
    [ObservableProperty] public partial string? FpsValue { get; private set; }
    [ObservableProperty] public partial string? GpuClockValue { get; private set; }
    [ObservableProperty] public partial string? CpuPowerValue { get; private set; }
    [ObservableProperty] public partial string? GpuPowerValue { get; private set; }
    [ObservableProperty] public partial string? CpuClockValue { get; private set; }
    [ObservableProperty] public partial string CpuLoadSub { get; private set; } = "";
    [ObservableProperty] public partial string GpuLoadSub { get; private set; } = "";
    [ObservableProperty] public partial string FpsSub { get; private set; } = "";
    [ObservableProperty] public partial string GpuClockSub { get; private set; } = "";
    [ObservableProperty] public partial string CpuPowerSub { get; private set; } = "";
    [ObservableProperty] public partial string GpuPowerSub { get; private set; } = "";
    [ObservableProperty] public partial string CpuClockSub { get; private set; } = "";

    /// <summary>Nome da placa que os testes de GPU usam (a carga e a proteção de temperatura acompanham ela).</summary>
    public Func<string?>? GpuName { get; init; }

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
        if (IsRunning)
            return;
        ResetStages(value.Profile);
        ClockSub = $"dura {Short(value.Profile.Total)}";
        UpdateLimitText();
        UpdateFpsSub();
    }

    [RelayCommand]
    private void SelectProfile(ProfileItem item)
    {
        if (!IsRunning)
            Selected = item;
    }

    private bool CanStart() => !IsRunning && BusyText is null;
    private bool CanStop() => IsRunning;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        // Outro teste usando o PC (Estabilidade, benchmark ou memória): não começa e diz o porquê na faixa do limite.
        if (IsRunning || BusyText is not null)
        {
            UpdateLimitText();
            return;
        }
        Result = null;
        ShowingResult = false;
        GuardText = null;
        cpuMax = gpuMax = null;
        CpuTemp.Reset();
        GpuTemp.Reset();
        FpsValue = null;
        running = Selected.Profile;
        ResetStages(running);
        ClockText = Short(running.Total);
        ClockSub = $"faltam, de {Short(running.Total)}";
        IsRunning = true;
        StageText = "Preparando";
        UpdateLimitText();
        cts = new CancellationTokenSource();
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                TestResult result;
                try
                {
                    result = await runner.RunAsync(Selected.Profile, new RunOptions(GpuProtected: GpuProtected, GpuAdapterName: GpuName?.Invoke(), ThermalProtection: settings.Load().ThermalProtection), cts.Token)
                        with { CpuPowerUnreliable = powerCheck.Unreliable };
                }
                catch (InvalidOperationException)
                {
                    // A Estabilidade começou no mesmo instante: nada rodou.
                    StageText = "Parado";
                    return;
                }
                try { onFinished?.Invoke(result); }
                catch (Exception) { /* salvar o resultado nunca derruba a tela */ }
                Result = ToView(result);
                ShowingResult = true;
                StageText = Result.OutcomeText;
            }
            finally
            {
                IsRunning = false;
                running = null;
                fromTest = false;
                GuardText = null;
                StageRemainingText = "";
                ClockSub = $"dura {Short(Selected.Profile.Total)}";
                UpdateLimitText();
                cts.Dispose();
                cts = null;
            }
        }, m => StageText = m, "fazer o teste", stoppedText: "Parado");
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop() => cts?.Cancel();

    /// <summary>Para o teste na hora (fechamento do programa).</summary>
    public void StopNow() => cts?.Cancel();

    private bool HasResult() => Result is not null;

    [RelayCommand(CanExecute = nameof(HasResult))]
    private void ShowResult() => ShowingResult = Result is not null;

    [RelayCommand]
    private void ShowLive() => ShowingResult = false;

    /// <summary>Fora de um teste: mostra os valores atuais nos medidores, com o limite que seria usado.</summary>
    public void Preview(SensorSnapshot s)
    {
        if (IsRunning)
            return;
        RefreshBusy();
        // Estabilidade usando o motor: os quadros ficam como estão (quem mostra o andamento é Benchmarks).
        if (runner.IsRunning)
            return;
        // Depois de um teste, o "máx." do teste continua na tela até o próximo começar.
        var keepMax = Result is not null;
        cpuLimit = ThermalLimits.CpuLimit(ThermalLimits.DetectCpuTjMax(s), null);
        gpuLimit = ThermalLimits.GpuLimit(null);
        CpuTemp.Update(SensorPicker.CpuTemp(s), keepMax ? cpuMax : null, cpuLimit);
        GpuTemp.Update(SensorPicker.GpuTemp(s), keepMax ? gpuMax : null, gpuLimit);
        fromTest = false;
        Live(s, null);
        UpdateLimitText();
    }

    /// <summary>Outro teste começou ou terminou: o Iniciar e a faixa do limite acompanham.</summary>
    public void RefreshBusy()
    {
        // Atualiza quando fica ocupado ou livre e também quando o motivo muda (benchmark virou Estabilidade, por exemplo).
        var busy = BusyText;
        if (busyKnown && busy == lastBusy)
            return;
        busyKnown = true;
        lastBusy = busy;
        StartCommand.NotifyCanExecuteChanged();
        UpdateLimitText();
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
        StageRemainingText = p.Stage is TestStage.Aquecendo or TestStage.Testando or TestStage.Resfriando
            ? $"etapa: {Clock(p.StageRemaining)}" : "";
        var profile = running ?? Selected.Profile;
        UpdateStages(profile, p);
        ClockText = Short(p.TotalRemaining);
        ClockSub = $"faltam, de {Short(profile.Total)}";

        var cpu = SensorPicker.CpuTemp(p.Snapshot);
        var gpu = SensorPicker.GpuTemp(p.Snapshot);
        if (cpu is { } c && (cpuMax is null || c > cpuMax)) cpuMax = c;
        if (gpu is { } g && (gpuMax is null || g > gpuMax)) gpuMax = g;
        cpuLimit = p.Limits.CpuC;
        gpuLimit = p.Limits.GpuC;
        CpuTemp.Update(cpu, cpuMax, p.Limits.CpuC);
        GpuTemp.Update(gpu, gpuMax, p.Limits.GpuC);


        GuardText = p.Guard.Message;
        fromTest = true;
        Live(p.Snapshot, p.Fps is > 0 ? p.Fps : null);
        UpdateLimitText();
    }

    /// <summary>Números dos 9 quadros e um ponto por segundo nas linhas. Sem lista nova: os anéis são os mesmos.</summary>
    private void Live(SensorSnapshot s, double? fps)
    {
        // Confere o consumo da CPU: depois de um valor impossível, ele fica "não confiável" até fechar o programa.
        var unreliable = powerCheck.Observe(s);
        var cpuLoad = SensorPicker.CpuLoad(s);
        var gpuLoad = SensorPicker.GpuLoad(s);
        var gpuClock = SensorPicker.GpuClock(s);
        var cpuPower = unreliable ? null : SensorPicker.CpuPower(s);
        var gpuPower = SensorPicker.GpuPower(s);
        var cpuClock = SensorPicker.CpuClock(s) is { } mhz ? mhz / 1000 : (double?)null;

        if (lastPoint is not { } last || s.At - last >= PointEvery || s.At < last)
        {
            lastPoint = s.At;
            CpuTempSpark.Push(SensorPicker.CpuTemp(s));
            GpuTempSpark.Push(SensorPicker.GpuTemp(s));
            FpsSpark.Push(fps);
            CpuLoadSpark.Push(cpuLoad);
            GpuLoadSpark.Push(gpuLoad);
            GpuClockSpark.Push(gpuClock);
            CpuPowerSpark.Push(cpuPower);
            GpuPowerSpark.Push(gpuPower);
            CpuClockSpark.Push(cpuClock);
        }

        CpuLoadValue = Num(cpuLoad, 0);
        GpuLoadValue = Num(gpuLoad, 0);
        FpsValue = Num(fps, 0);
        GpuClockValue = Num(gpuClock, 0);
        CpuPowerValue = Num(cpuPower, 0);
        GpuPowerValue = Num(gpuPower, 0);
        CpuClockValue = Num(cpuClock, 1);
        CpuLoadSub = MinAvgMax(CpuLoadSpark, 0);
        GpuLoadSub = MinAvgMax(GpuLoadSpark, 0);
        UpdateFpsSub();
        GpuClockSub = MinAvgMax(GpuClockSpark, 0);
        CpuPowerSub = unreliable ? "não confiável: o sensor marcou um valor impossível" : MinAvgMax(CpuPowerSpark, 0);
        GpuPowerSub = MinAvgMax(GpuPowerSpark, 0);
        CpuClockSub = MinAvgMax(CpuClockSpark, 1);
    }

    /// <summary>"mín., média, máx." do FPS do último minuto; sem nenhum FPS no minuto, diz quando ele aparece.</summary>
    private void UpdateFpsSub()
    {
        var minuto = MinAvgMax(FpsSpark, 0);
        FpsSub = minuto.Length > 0 ? minuto
            : (running ?? Selected.Profile).Loads.Gpu ? "aparece quando a cena da placa de vídeo rodar" : "só nos testes da placa de vídeo";
    }

    private static string? Num(double? v, int decimals) =>
        v is { } x && double.IsFinite(x) ? x.ToString("N" + decimals, PtBr) : null;

    /// <summary>"mín. 99, média 100, máx. 100" do último minuto, sem criar lista (vazio sem leitura).</summary>
    private static string MinAvgMax(RollingSeries s, int decimals)
    {
        double min = double.MaxValue, max = double.MinValue, sum = 0;
        var n = 0;
        for (var i = 0; i < s.Count; i++)
        {
            if (s[i] is not { } v)
                continue;
            if (v < min) min = v;
            if (v > max) max = v;
            sum += v;
            n++;
        }
        if (n == 0)
            return "";
        var f = "N" + decimals;
        return $"mín. {min.ToString(f, PtBr)}, média {(sum / n).ToString(f, PtBr)}, máx. {max.ToString(f, PtBr)}";
    }

    private void ResetStages(TestProfile profile)
    {
        Stages[0].Weight = profile.Warmup.TotalSeconds;
        Stages[1].Weight = profile.Run.TotalSeconds;
        Stages[2].Weight = profile.Cooldown.TotalSeconds;
        foreach (var s in Stages)
        {
            s.Fill = 0;
            s.IsCurrent = false;
            s.Label = s.Name;
        }
    }

    private void UpdateStages(TestProfile profile, TestProgress p)
    {
        var elapsed = (profile.Total - p.TotalRemaining).TotalSeconds;
        var current = p.Stage switch
        {
            TestStage.Aquecendo => 0,
            TestStage.Testando => 1,
            TestStage.Resfriando => 2,
            _ => -1,
        };
        double from = 0;
        for (var i = 0; i < Stages.Count; i++)
        {
            var s = Stages[i];
            var dur = s.Weight;
            s.Fill = p.Stage == TestStage.Finalizado ? 1
                : p.Stage == TestStage.Preparando || dur <= 0 ? 0
                : Math.Clamp((elapsed - from) / dur, 0, 1);
            s.IsCurrent = i == current;
            s.Label = i == current ? $"{s.Name}, agora ({Short(p.StageRemaining)})"
                : i == 0 && p.Stage == TestStage.Preparando ? "Preparando, agora"
                : s.Name;
            from += dur;
        }
    }

    private void UpdateLimitText()
    {
        if (BusyText is { } ocupado)
        {
            GuardIsWarning = true;
            LimitText = ocupado;
            return;
        }
        if (GuardText is { } aviso && fromTest)
        {
            GuardIsWarning = true;
            LimitText = aviso;
            return;
        }
        GuardIsWarning = false;
        var loads = (running ?? Selected.Profile).Loads;
        var cpu = $"o processador chegar a {cpuLimit.ToString("0", PtBr)} °C";
        var gpuQuando = loads.HeatsCpu ? "a placa de vídeo a" : "a placa de vídeo chegar a";
        var gpu = $"{gpuQuando} {gpuLimit.ToString("0", PtBr)} °C";
        var partes = loads.HeatsCpu && loads.Gpu ? $"{cpu} ou {gpu}" : loads.Gpu ? gpu : cpu;
        LimitText = (fromTest ? "Tudo dentro do limite. " : "") + $"O AfsBench para sozinho se {partes}.";
    }

    partial void OnGuardTextChanged(string? value) => UpdateLimitText();

    private static string Clock(TimeSpan t) => $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";

    /// <summary>"7:48" (minutos sem zero na frente, como no modelo).</summary>
    private static string Short(TimeSpan t) => $"{(int)t.TotalMinutes}:{t.Seconds:00}";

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
            TestOutcome.Concluido => ("Concluído", Zone.Ok),
            TestOutcome.Interrompido => ("Interrompido", Zone.Alerta),
            TestOutcome.Abortado => ("Abortado", Zone.Perigo),
            _ => ("Erro", Zone.Perigo),
        };
        var duration = r.EndedAt - r.StartedAt;
        var summary = $"{r.Profile.Name}, {Clock(duration)}, erros de memória: {r.MemoryErrors}, erros de hardware: {r.HardwareErrors}";
        return new TestResultView(text, r.Reason, zone, summary, rows);
    }
}
