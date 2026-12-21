using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;
using AfsBench.Core.Sensors;
using AfsBench.Core.Social;
using AfsBench.Core.Testing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Um número do cartão: título, valor (null = sem leitura), unidade, linha pequena e a régua de 0 a 1.</summary>
public sealed record HomeMetric(string Title, string? Value, string Unit, string? Sub = null, double Fraction = 0)
{
    public bool HasValue => Value is not null;
    public string Shown => Value ?? Units.NoReading;
}

/// <summary>Um pente (ou slot vazio) no cartão Memória.</summary>
public sealed record StickRow(string Label, bool Used, string? Size, string? Brand, string? Speed, double Fill, bool Slow);

/// <summary>Uma linha "chave: valor" das fichas.</summary>
public sealed record FactRow(string Key, string Value);

/// <summary>Uma linha de "Conectado agora" com os quadradinhos das portas (acesos em ordem).</summary>
public sealed record ConnectedRow(string Kind, string Name, string Value, IReadOnlyList<bool> Pips, string? Tip = null)
{
    /// <summary>Peças internas ("Internos da placa") só mostram o número, sem quadradinhos de porta.</summary>
    public bool HasPips => Kind != "usbint" && Kind != "wifi";
    public bool IsUsb3 => Kind == "usb3";
    public bool IsUsb2 => Kind == "usb2";
    public bool IsNet => Kind is "cabo" or "net";
    public bool IsWifi => Kind == "wifi";
}

/// <summary>Um monitor no cartão Monitor.</summary>
public sealed record MonitorCardRow(string Name, string? Connection, string ConnectionColor, string Sub, bool Main, bool Internal, string Shape)
{
    public bool HasConnection => Connection is not null;
}

/// <summary>Uma unidade no cartão Discos.</summary>
public sealed record DiskRow(string Letter, string Name, string Kind, string Total, double UsedFraction, string Sizes, string Color);

/// <summary>Uma dica colorida (ok, warn ou info).</summary>
public sealed record HintRow(string Level, string Text)
{
    public bool Ok => Level == "ok";
    public bool Warn => Level == "warn";
    public bool Info => Level == "info";
    public static HintRow? From(Hint? h) => h is null ? null : new(h.Level.ToString().ToLowerInvariant(), h.Text);
}

/// <summary>
/// Início (o Resumo, "Modelo A"): processador, memória e placa de vídeo ao vivo; a placa-mãe (ou o notebook)
/// desenhada com a ficha e o que está conectado; monitores, discos e o sistema. Recebe cada leitura dos sensores
/// (<see cref="Add"/>, na thread da interface) e refaz as partes paradas a cada 30 leituras ou quando o layout da
/// máquina muda (<see cref="Refresh"/>). Tudo que não veio aparece como "sem leitura" ou some.
/// </summary>
public sealed partial class OverviewViewModel(
    Func<HardwareInventory?> inventory, Func<(double CpuC, double GpuC)> limits, Func<IReadOnlyList<TestRecord>> tests,
    TimeProvider time) : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    /// <summary>Pontos das linhas ao vivo (uma leitura por segundo: o último minuto).</summary>
    public const int SparkPoints = 60;

    private readonly Queue<double?> cpuTemp = new(), cpuLoad = new(), gpuTemp = new(), gpuLoad = new();
    private SensorSnapshot? latest;
    private int ticks;

    // ---------- de onde vêm os dados (o App liga; nos testes podem ficar nulos) ----------

    /// <summary>Layout da máquina (slots, PCIe, USB, rede, monitores, instalação). Null até a primeira leitura.</summary>
    public Func<MachineLayout?>? Layout { get; set; }
    /// <summary>Unidades com o espaço usado (as mesmas da tela Peças).</summary>
    public Func<IReadOnlyList<DriveCard>>? Drives { get; set; }
    /// <summary>Chipset da placa ("X99"), quando dá para saber.</summary>
    public Func<string?>? Chipset { get; set; }
    /// <summary>Ficha da bateria (notebook); vazia sem bateria.</summary>
    public Func<IReadOnlyList<KeyValuePair<string, string>>>? Battery { get; set; }
    /// <summary>Resposta rápida de "tem bateria?", para o desenho do notebook aparecer antes do layout chegar.</summary>
    public Func<bool>? HasBattery { get; set; }
    /// <summary>Plano de energia ativo (GUID). Pode demorar: roda fora da tela.</summary>
    public Func<Guid?>? PowerPlan { get; set; }
    public Func<bool?>? Hags { get; set; }
    public Func<bool>? PawnIo { get; set; }

    /// <summary>O PawnIO está rodando (instalado mas parado não lê os sensores). Montado no App.</summary>
    public Func<bool?>? PawnIoRunning { get; set; }
    public Func<int?>? Processes { get; set; }
    /// <summary>Erros de hardware (WHEA, driver de vídeo) desde a hora dada. Lê o registro de eventos: fora da tela.</summary>
    public Func<DateTimeOffset, int?>? HardwareErrors { get; set; }
    /// <summary>Abre um endereço já conferido no navegador padrão, sem herdar o administrador (montado no App).</summary>
    public Action<Uri>? OpenUrl { get; set; }

    // ---------- topo ----------

    [ObservableProperty] public partial string StatusText { get; private set; } = "Tudo tranquilo";
    /// <summary>"ok", "warn" ou "bad" (a cor do selo).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(StatusOk), nameof(StatusWarn), nameof(StatusBad))]
    public partial string StatusLevel { get; private set; } = "ok";
    public bool StatusOk => StatusLevel == "ok";
    public bool StatusWarn => StatusLevel == "warn";
    public bool StatusBad => StatusLevel == "bad";
    [ObservableProperty] public partial string? StatusTip { get; private set; }

    /// <summary>Os avisos de saúde (um por linha) que a etiqueta do topo abre ao clicar; "Nada fora do normal agora." quando não há.</summary>
    [ObservableProperty] public partial IReadOnlyList<string> StatusItems { get; private set; } = ["Nada fora do normal agora."];

    /// <summary>Se a lista de avisos da etiqueta está aberta.</summary>
    [ObservableProperty] public partial bool StatusOpen { get; set; }

    [RelayCommand]
    private void ToggleStatus() => StatusOpen = !StatusOpen;

    /// <summary>Com menos pontos que isto o gráfico do último minuto não diz nada: aparece "Juntando leituras...".</summary>
    public const int MinSparkPoints = 10;

    private static bool Ready(IReadOnlyList<double?> v) => v.Count(x => x is not null) >= MinSparkPoints;

    public bool CpuSparkReady => Ready(CpuTempSpark) || Ready(CpuLoadSpark);
    public bool CpuSparkWaiting => !CpuSparkReady;
    public bool GpuSparkReady => Ready(GpuTempSpark) || Ready(GpuLoadSpark);
    public bool GpuSparkWaiting => !GpuSparkReady;

    public IReadOnlyList<(string Name, string IconKey, Uri Url)> Socials => SocialLinks.All;

    /// <summary>Abre a rede pelo nome ("Twitch", "YouTube" ou "TikTok"). Qualquer outro texto é ignorado.</summary>
    [RelayCommand]
    private void OpenSocial(string? name)
    {
        if (SocialLinks.Find(name) is { } url && SocialLinks.IsAllowed(url))
            OpenUrl?.Invoke(url);
    }

    // ---------- processador ----------

    [ObservableProperty] public partial string CpuName { get; private set; } = "Processador";
    [ObservableProperty] public partial string CpuTag { get; private set; } = "";
    [ObservableProperty] public partial HomeMetric CpuTempMetric { get; private set; } = new("Temperatura", null, "°C");
    [ObservableProperty] public partial HomeMetric CpuLoadMetric { get; private set; } = new("Uso", null, "%");
    [ObservableProperty] public partial HomeMetric CpuClockMetric { get; private set; } = new("Clock", null, "GHz");
    [ObservableProperty] public partial HomeMetric CpuPowerMetric { get; private set; } = new("Consumo", null, "W");
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CpuSparkReady), nameof(CpuSparkWaiting))]
    public partial IReadOnlyList<double?> CpuTempSpark { get; private set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CpuSparkReady), nameof(CpuSparkWaiting))]
    public partial IReadOnlyList<double?> CpuLoadSpark { get; private set; } = [];

    // ---------- memória ----------

    [ObservableProperty] public partial string MemTag { get; private set; } = "";
    [ObservableProperty] public partial HomeMetric MemUsed { get; private set; } = new("Em uso", null, "GB");
    [ObservableProperty] public partial string MemSlotsText { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<StickRow> Sticks { get; private set; } = [];
    [ObservableProperty] public partial HintRow? ChannelHint { get; private set; }

    /// <summary>Simulador de slots: "Seu PC" mostra o real; 2, 4 ou 8 mostram como ficaria numa placa assim.</summary>
    public IReadOnlyList<string> SlotChoices { get; } = ["Seu PC", "2 slots", "4 slots", "8 slots"];

    [ObservableProperty] public partial string SlotChoice { get; set; } = "Seu PC";

    partial void OnSlotChoiceChanged(string value) => RefreshMemoryAndBoard();

    // ---------- placa de vídeo ----------

    [ObservableProperty] public partial string GpuName { get; private set; } = "Placa de vídeo";
    [ObservableProperty] public partial string GpuTag { get; private set; } = "";
    [ObservableProperty] public partial bool GpuIntegrated { get; private set; }
    [ObservableProperty] public partial HomeMetric GpuTempMetric { get; private set; } = new("Temperatura", null, "°C");
    [ObservableProperty] public partial IReadOnlyList<HomeMetric> GpuMetrics { get; private set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(GpuSparkReady), nameof(GpuSparkWaiting))]
    public partial IReadOnlyList<double?> GpuTempSpark { get; private set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(GpuSparkReady), nameof(GpuSparkWaiting))]
    public partial IReadOnlyList<double?> GpuLoadSpark { get; private set; } = [];
    /// <summary>A outra placa do notebook, que fica em espera ("Radeon integrada").</summary>
    [ObservableProperty] public partial IReadOnlyList<FactRow> OtherGpus { get; private set; } = [];

    // ---------- placa-mãe ou notebook ----------

    [ObservableProperty] public partial bool IsLaptop { get; private set; }
    [ObservableProperty] public partial string BoardTitle { get; private set; } = "Placa-mãe";
    [ObservableProperty] public partial string BoardTag { get; private set; } = "";
    [ObservableProperty] public partial BoardArtSpec BoardSpec { get; private set; } = new();
    [ObservableProperty] public partial LaptopArtSpec LaptopSpec { get; private set; } = new();
    [ObservableProperty] public partial IReadOnlyList<FactRow> BoardFacts { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<ConnectedRow> Connected { get; private set; } = [];

    // ---------- monitores, discos e sistema ----------

    [ObservableProperty] public partial IReadOnlyList<MonitorCardRow> MonitorRows { get; private set; } = [];
    [ObservableProperty] public partial string MonitorTitle { get; private set; } = "Monitor";
    [ObservableProperty] public partial string MonitorTag { get; private set; } = "";
    [ObservableProperty] public partial string MainNowHz { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial string MainMaxHz { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial HintRow? RefreshHint { get; private set; }

    [ObservableProperty] public partial IReadOnlyList<DiskRow> DiskRows { get; private set; } = [];
    [ObservableProperty] public partial string DiskTag { get; private set; } = "";
    /// <summary>Soma de todas as unidades: "1,1 TB usados, 1,5 TB livres", o total e a régua.</summary>
    [ObservableProperty] public partial string DiskTotalText { get; private set; } = "";
    [ObservableProperty] public partial string DiskTotalSize { get; private set; } = "";
    [ObservableProperty] public partial double DiskTotalFraction { get; private set; }

    [ObservableProperty] public partial IReadOnlyList<FactRow> SystemFacts { get; private set; } = [];
    [ObservableProperty] public partial string UptimeTag { get; private set; } = "";
    [ObservableProperty] public partial HintRow? ErrorsHint { get; private set; }

    // As partes lentas do Sistema (plano, processos, erros), lidas fora da tela e guardadas até a próxima vez.
    private (string Plan, string? Hags, string? PawnIo, int? Processes, int? Errors) slow = (Units.NoReading, null, null, null, null);
    private bool readingSlow;

    /// <summary>Uma leitura dos sensores (uma por segundo): atualiza os números e as linhas.</summary>
    public void Add(SensorSnapshot snapshot)
    {
        latest = snapshot;
        // As partes paradas (inventário, layout, discos, saúde) só a cada 30 leituras e só com o Início na tela.
        if (OverviewRefreshPolicy.StaticDue(IsShown, ref ticks))
            RefreshStatic();
        UpdateLive(snapshot, push: true);
    }

    /// <summary>A leitura dos sensores parou: os números ao vivo viram "sem leitura".</summary>
    public void MarkNoReading() => UpdateLive(new SensorSnapshot(DateTimeOffset.UtcNow, []), push: false);

    /// <summary>Refaz tudo que não é leitura ao vivo. Chamado também quando o layout da máquina muda.</summary>
    public void Refresh()
    {
        // Escondido, nada é lido: ao voltar para a tela o IsShown refaz tudo.
        if (!IsShown)
            return;
        RefreshStatic();
        if (latest is { } s)
            UpdateLive(s, push: false);
    }

    /// <summary>
    /// O Início está na tela? Escondido, as leituras pesadas (plano de energia, processos, log de erros) não rodam;
    /// ao abrir a tela tudo é lido de novo na hora.
    /// </summary>
    public bool IsShown
    {
        get;
        set
        {
            if (field == value)
                return;
            field = value;
            ShownChanged?.Invoke(value);
            // Sem nenhuma leitura ainda, a primeira Add faz a leitura inicial.
            if (!value || ticks == 0)
                return;
            ticks = 1; // a próxima leitura periódica fica a 30 s daqui
            RefreshStatic(forceRare: true);
            if (latest is { } s)
                UpdateLive(s, push: false);
        }
    } = true;

    /// <summary>Avisa quando o Início aparece ou some (o App usa para parar a releitura de USB e rede do mapa).</summary>
    public event Action<bool>? ShownChanged;

    private DateTimeOffset? lastRare;

    private void RefreshStatic(bool forceRare = false)
    {
        var inv = inventory();
        var layout = Layout?.Invoke();
        IsLaptop = layout?.IsLaptop ?? HasBattery?.Invoke() ?? false;
        RefreshHeader(inv);
        RefreshMemoryAndBoard();
        RefreshMonitors(inv, layout);
        RefreshDisks();
        RefreshSystem(inv, layout);
        RefreshHealth(inv);
        if (!readingSlow)
            SlowRead = ReadSlowAsync(layout, forceRare || OverviewRefreshPolicy.RareDue(lastRare, time.GetUtcNow()));
    }

    /// <summary>A leitura das partes lentas do Sistema em andamento (os testes esperam por ela).</summary>
    internal Task SlowRead { get; private set; } = Task.CompletedTask;

    private void RefreshHeader(HardwareInventory? inv)
    {
        var cpu = inv?.Cpus.FirstOrDefault();
        CpuName = HomeSummary.CpuTitle(cpu?.Name);
        CpuTag = cpu is { Cores: > 0 } ? $"{cpu.Cores} núcleos, {cpu.Threads} threads" : "";

        var gpu = MachineArtSpec.Dedicated(inv) ?? inv?.Gpus.FirstOrDefault();
        GpuIntegrated = gpu is null || PartArtSpec.Gpu(gpu.Name, gpu.VramBytes).Integrated;
        GpuName = gpu is null ? "Placa de vídeo" : FpsEstimator.ShortGpuName(gpu.Name);
        GpuTag = gpu is null ? "" : GpuIntegrated ? "no processador, usa a RAM" : gpu.VramBytes is { } v ? $"{Units.FormatBytes(v)} de VRAM" : "";
        OtherGpus = IsLaptop && inv is not null
            ? [.. inv.Gpus.Where(g => g != gpu).Select(g => new FactRow(FpsEstimator.ShortGpuName(g.Name),
                PartArtSpec.Gpu(g.Name, g.VramBytes).Integrated ? "integrada, usa a RAM" : "dedicada"))]
            : [];
    }

    // Pentes por slot (com o simulador), a dica dos canais, o desenho e a ficha da placa.
    private void RefreshMemoryAndBoard()
    {
        var inv = inventory();
        var layout = Layout?.Invoke();
        var modules = inv?.Memory ?? [];
        int? slots = SlotChoice switch { "2 slots" => 2, "4 slots" => 4, "8 slots" => 8, _ => layout?.MemorySlots };
        var list = HomeSummary.Slots(modules, slots);
        Sticks = [.. list.Select(s => s.Module is { } m
            ? new StickRow(s.Label, true, Units.FormatBytes(m.CapacityBytes), Brand(m),
                m.ConfiguredSpeedMts is { } now && m.SpeedMts is { } rated ? $"{now} de {rated}" : m.ConfiguredSpeedMts?.ToString(PtBr) ?? m.SpeedMts?.ToString(PtBr),
                s.Fill ?? 1, s.Slow)
            : new StickRow(s.Label, false, null, null, null, 0, false))];
        ChannelHint = HintRow.From(HomeSummary.ChannelHint(list, IsLaptop));

        var total = modules.Sum(m => m.CapacityBytes);
        var type = modules.Select(m => m.Type).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
        MemTag = total > 0 ? $"{Units.FormatBytes(total)} {type}".Trim() : "";
        var form = IsLaptop ? "SO-DIMM" : "DIMM";
        // Curto para caber ao lado do simulador.
        MemSlotsText = list.Count == 0 ? "" : IsLaptop && SlotChoice == "Seu PC"
            ? $"{list.Count} {(list.Count == 1 ? "slot" : "slots")} SO-DIMM"
            : $"{list.Count} {(list.Count == 1 ? "slot" : "slots")} {form}";

        var chipset = Chipset?.Invoke();
        BoardSpec = MachineArtSpec.Board(layout, inv, list, chipset);
        var battery = Battery?.Invoke() ?? [];
        var charge = battery.FirstOrDefault(m => m.Key == "Carga atual").Value;
        LaptopSpec = MachineArtSpec.Laptop(layout, inv, charge is not null && int.TryParse(charge.TrimEnd('%'), out var pct) ? pct : null,
            battery.FirstOrDefault(m => m.Key == "Estado").Value == "Carregando");

        var board = inv?.Board;
        var model = string.Join(' ', new[] { board?.Manufacturer, board?.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var cpuName = inv?.Cpus.FirstOrDefault()?.Name;
        var used = list.Count(s => s.Used);
        var storage = Storage(layout);
        var facts = new List<FactRow>();
        if (IsLaptop)
        {
            BoardTitle = string.IsNullOrEmpty(model) ? "Notebook" : $"Notebook {model}";
            BoardTag = "notebook";
            if (!string.IsNullOrEmpty(model)) facts.Add(new("Modelo", model));
            facts.Add(new("Processador", $"{HomeSummary.CpuTitle(cpuName)}, soldado"));
            if (list.Count > 0) facts.Add(new("Memória", $"{list.Count} {(list.Count == 1 ? "slot" : "slots")} SO-DIMM, {used} em uso"));
            if (inv is { Gpus.Count: > 0 }) facts.Add(new("Placa de vídeo", string.Join(" + ", inv.Gpus.Select(g => FpsEstimator.ShortGpuName(g.Name)))));
            foreach (var (k, v) in HomeSummary.BatteryLines(battery).Take(1)) facts.Add(new(k, v));
            if (storage is not null) facts.Add(new("Armazenamento", storage));
        }
        else
        {
            BoardTitle = string.IsNullOrEmpty(board?.Model) ? "Placa-mãe" : $"Placa-mãe {board.Model}";
            var vendor = inv?.Cpus.FirstOrDefault()?.Name is { } n ? n.Contains("AMD", StringComparison.OrdinalIgnoreCase) ? "AMD " : n.Contains("Intel", StringComparison.OrdinalIgnoreCase) ? "Intel " : "" : "";
            BoardTag = chipset is null ? "" : $"chipset {vendor}{chipset}";
            facts.Add(new("Soquete", BoardSpec.Socket ?? Units.NoReading));
            facts.Add(new("Chipset", chipset is null ? Units.NoReading : vendor + chipset));
            if (list.Count > 0) facts.Add(new("Memória", $"{list.Count} {(list.Count == 1 ? "slot" : "slots")}, {used} em uso"));
            var dgpu = MachineArtSpec.Dedicated(inv);
            if (dgpu is not null)
                facts.Add(new("Placa de vídeo", FpsEstimator.ShortGpuName(dgpu.Name) + (layout?.Gpu is { Current: > 0 } l
                    ? $", PCIe x{l.Current}" + (l.Max is { } max && max > l.Current ? $" de x{max}" : "") : "")));
            if (layout is { ExtraCards.Count: > 0 })
                facts.Add(new("Outras placas", string.Join(", ", layout.ExtraCards.Select(c => c.Current is { } w ? $"{c.Name} no x{w}" : c.Name))));
            if (storage is not null) facts.Add(new("Armazenamento", storage));
            if (board?.BiosVersion is { Length: > 0 } bios)
                facts.Add(new("BIOS", board.BiosDate is { } bd ? $"{bios} de {bd.ToString("dd/MM/yyyy", PtBr)}" : bios));
        }
        BoardFacts = facts;

        Connected = [.. HomeSummary.ConnectedNow(layout).Select(c => new ConnectedRow(c.Kind, c.Name, c.Value, Pips(c), c.Tip))];
    }

    // Quadradinhos das portas: os do desenho (4 USB 3, 6 USB 2), ou mais se tiver mais em uso.
    private static IReadOnlyList<bool> Pips(HomeSummary.Connected c) => c.Kind switch
    {
        "usb3" => [.. Enumerable.Range(0, Math.Max(MotherboardPorts.Usb3, c.Lit)).Select(i => i < c.Lit)],
        "usb2" => [.. Enumerable.Range(0, Math.Max(MotherboardPorts.Usb2, c.Lit)).Select(i => i < c.Lit)],
        "usbint" => [],
        _ => [c.Lit > 0],
    };

    private static string? Storage(MachineLayout? layout)
    {
        if (layout is null)
            return null;
        var parts = new List<string>();
        if (layout.M2Used > 0) parts.Add(layout.M2Used == 1 ? "1 M.2 em uso" : $"{layout.M2Used} M.2 em uso");
        if (layout.SataUsed > 0) parts.Add($"{layout.SataUsed} SATA em uso");
        if (layout.M2Used == 0 && !layout.IsLaptop) parts.Add("M.2 livre");
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    private static string? Brand(MemoryModule m)
    {
        // O fabricante que a BIOS informa costuma vir vazio ou em código ("Unknown", "0000"): o modelo diz melhor.
        if (MemoryBrands.FromPartNumber(m.PartNumber) is { } b)
            return b;
        return string.IsNullOrWhiteSpace(m.Manufacturer) || m.Manufacturer.Trim().All(c => char.IsAsciiHexDigit(c) || c == ' ')
            || m.Manufacturer.Contains("Unknown", StringComparison.OrdinalIgnoreCase) ? null : m.Manufacturer.Trim();
    }

    private void RefreshMonitors(HardwareInventory? inv, MachineLayout? layout)
    {
        var rows = HomeSummary.Monitors(inv?.Monitors ?? [], layout?.Monitors);
        MonitorTitle = rows.Count > 1 ? "Monitores" : "Monitor";
        MonitorTag = rows.Count switch { 0 => "", 1 => "1 conectado", var n => $"{n} conectados" };
        MonitorRows = [.. rows.Select((m, i) => new MonitorCardRow(m.Name, m.Connection, ConnectionColor(m.Connection),
            $"{m.Resolution}" + (m.NowHz is { } hz ? $" a {hz} Hz" : ""), i == 0 && rows.Count > 1, m.Internal,
            m.Internal ? "tela" : Aspect(inv?.Monitors.ElementAtOrDefault(i))))];
        var main = rows.FirstOrDefault();
        MainNowHz = main?.NowHz is { } now ? $"{now} Hz" : Units.NoReading;
        MainMaxHz = main?.MaxHz is { } max ? $"{max} Hz" : Units.NoReading;
        RefreshHint = HintRow.From(HomeSummary.RefreshHint(main));
    }

    /// <summary>Formato da tela pela resolução ("16:9", "21:9", "16:10"); vazio quando não dá para saber.</summary>
    public static string Aspect(MonitorInfo? m)
    {
        if (m is not { Width: > 0, Height: > 0 })
            return "";
        var r = (double)m.Width / m.Height;
        return Math.Abs(r - 16.0 / 9) < .03 ? "16:9" : Math.Abs(r - 16.0 / 10) < .03 ? "16:10" : r > 2.2 ? "21:9"
            : Math.Abs(r - 4.0 / 3) < .03 ? "4:3" : "";
    }

    /// <summary>Cor da etiqueta da ligação do monitor (a mesma do modelo).</summary>
    public static string ConnectionColor(string? connection) => connection switch
    {
        "DVI" => "#5cc8e0",
        "HDMI" => "#ff9a52",
        "DisplayPort" => "#7c5cff",
        MachineLayout.Internal => "#62d79a",
        _ => "#a8b0bf",
    };

    private void RefreshDisks()
    {
        IReadOnlyList<DriveCard> drives;
        try { drives = Drives?.Invoke() ?? []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { drives = []; }
        DiskRows = [.. drives.Select(d => new DiskRow(d.Letter.TrimEnd('\\'), DiskName(d), DiskKind(d), DriveCard.Fmt(d.Total), d.UsedFraction,
            $"{DriveCard.Fmt(d.Total - d.Free)} usados, {DriveCard.Fmt(d.Free)} livres",
            d.AlmostFull ? "#ffb347" : d.Letter.StartsWith("C", StringComparison.OrdinalIgnoreCase) ? "#7c5cff" : "#5cc8e0"))];
        var total = drives.Sum(d => d.Total);
        DiskTag = drives.Count == 0 ? "" : $"{drives.Count} {(drives.Count == 1 ? "unidade" : "unidades")}, {DriveCard.Fmt(total)}";
        var free = drives.Sum(d => d.Free);
        DiskTotalText = drives.Count == 0 ? "" : $"{DriveCard.Fmt(total - free)} usados, {DriveCard.Fmt(free)} livres";
        DiskTotalSize = drives.Count == 0 ? "" : DriveCard.Fmt(total);
        DiskTotalFraction = total > 0 ? (double)(total - free) / total : 0;
    }

    private static string DiskName(DriveCard d) => !string.IsNullOrWhiteSpace(d.Disk) ? d.Disk : string.IsNullOrWhiteSpace(d.Label) ? d.Letter : d.Label;

    private static string DiskKind(DriveCard d) =>
        d.Letter.StartsWith("C", StringComparison.OrdinalIgnoreCase) ? "sistema" : d.Removable ? "USB" : d.Label;

    private void RefreshSystem(HardwareInventory? inv, MachineLayout? layout)
    {
        var now = time.GetLocalNow().DateTime;
        var rows = new List<FactRow>();
        if (inv is not null)
            rows.Add(new("Windows", $"{WindowsName(inv.Os.Name)}, build {inv.Os.Build}"));
        if (layout?.InstalledAt is { } inst) rows.Add(new("Instalado em", HomeSummary.InstalledText(Local(inst), now)));
        if (layout?.BootAt is { } boot) rows.Add(new("Ligado desde", HomeSummary.BootText(Local(boot), now)));
        if (layout is not null) rows.Add(new("Modo da BIOS", HomeSummary.Firmware(layout.Uefi, layout.SecureBoot)));
        if (layout?.Tpm is { Length: > 0 } tpm) rows.Add(new("TPM", tpm));
        foreach (var (k, v) in HomeSummary.BatteryLines(Battery?.Invoke() ?? [])) rows.Add(new(k, v));
        var gpu = MachineArtSpec.Dedicated(inv) ?? inv?.Gpus.FirstOrDefault();
        if (gpu is not null) rows.Add(new("Driver de vídeo", HomeSummary.DriverText(gpu.Name, gpu.DriverVersion, gpu.DriverDate)));
        rows.Add(new("Plano de energia", slow.Plan));
        if (slow.Hags is { } hags) rows.Add(new("HAGS", hags));
        if (slow.PawnIo is { } pawn) rows.Add(new("Sensores", pawn));
        if (slow.Processes is { } p) rows.Add(new("Processos", $"{p} abertos"));
        SystemFacts = rows;
        UptimeTag = layout?.BootAt is { } b ? $"ligado há {HomeSummary.Uptime(now - Local(b))}" : "";
        ErrorsHint = slow.Errors switch
        {
            null => null,
            0 => new("ok", "Nenhum erro de hardware desde que o PC ligou."),
            1 => new("warn", "1 erro de hardware desde que o PC ligou (está no Visualizador de eventos do Windows)."),
            var n => new("warn", $"{n} erros de hardware desde que o PC ligou (estão no Visualizador de eventos do Windows)."),
        };
    }

    // Hora do Windows (UTC ou local) no fuso do relógio da tela; sem fuso informado, fica como veio.
    private DateTime Local(DateTime d) =>
        d.Kind == DateTimeKind.Unspecified ? d : TimeZoneInfo.ConvertTime(d, time.LocalTimeZone);

    // "Microsoft Windows 11 Pro" vira "Windows 11 Pro".
    private static string WindowsName(string name) => name.Replace("Microsoft ", "", StringComparison.Ordinal).Trim();

    // Plano de energia, HAGS, PawnIO, processos e erros: fora da tela; quando chegam, a ficha do Sistema é refeita.
    private async Task ReadSlowAsync(MachineLayout? layout, bool includeRare)
    {
        if (readingSlow || (PowerPlan, Hags, PawnIo, Processes, HardwareErrors) is (null, null, null, null, null))
            return;
        readingSlow = true;
        try
        {
            var boot = layout?.BootAt is { } b ? new DateTimeOffset(b.ToUniversalTime(), TimeSpan.Zero) : (DateTimeOffset?)null;
            // Plano de energia, HAGS e PawnIO quase nunca mudam: só relidos a cada poucos minutos (ou ao abrir a tela).
            var before = slow;
            if (includeRare)
                lastRare = time.GetUtcNow();
            slow = await Task.Run(() => (
                !includeRare ? before.Plan : HomeSummary.PowerPlan(Safe(PowerPlan)),
                !includeRare ? before.Hags : Safe(Hags) is { } h ? h ? "ligado" : "desligado" : null,
                !includeRare ? before.PawnIo : PawnIo is null ? null : AfsBench.Windows.Sensors.LhmSensorProvider.PawnIoText(Safe(() => (bool?)PawnIo()) == true,
                    PawnIoRunning is null ? null : Safe(PawnIoRunning)),
                Safe(Processes),
                boot is { } since && HardwareErrors is { } errors ? Safe(() => errors(since)) : null));
            RefreshSystem(inventory(), Layout?.Invoke());
        }
        finally
        {
            readingSlow = false;
        }
    }

    // Uma leitura que falhou vira "sem leitura", nunca derruba a tela.
    private static T? Safe<T>(Func<T?>? read) where T : struct
    {
        if (read is null)
            return null;
        try { return read(); }
        catch (Exception) { return null; }
    }

    private void RefreshHealth(HardwareInventory? inv)
    {
        IReadOnlyList<TestRecord> saved;
        try { saved = tests(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { saved = []; }
        var (cpuLimit, gpuLimit) = limits();
        var items = PcHealth.Check(inv, latest, cpuLimit, gpuLimit, saved, time.GetUtcNow());
        var bad = items.Where(i => i.Level == HealthLevel.Problema).ToList();
        var warn = items.Where(i => i.Level == HealthLevel.Atencao).ToList();
        (StatusText, StatusLevel) = bad.Count > 0 ? ("Tem algo errado", "bad") : warn.Count > 0 ? ("Vale dar uma olhada", "warn") : ("Tudo tranquilo", "ok");
        StatusItems = [.. bad.Concat(warn).Select(i => $"{i.Title}: {i.Detail}").DefaultIfEmpty("Nada fora do normal agora.")];
        StatusTip = string.Join("\n", StatusItems);
    }

    // ---------- leituras ao vivo ----------

    private void UpdateLive(SensorSnapshot s, bool push)
    {
        var (cpuLimit, gpuLimit) = limits();
        var inv = inventory();
        var cpu = inv?.Cpus.FirstOrDefault();

        var ct = SensorPicker.CpuTemp(s);
        var cl = SensorPicker.CpuLoad(s);
        CpuTempMetric = new("Temperatura", Num(ct), "°C", $"limite {cpuLimit:0} °C", Frac(ct, cpuLimit));
        CpuLoadMetric = new("Uso", Num(cl), "%", SensorPicker.CpuMaxCoreLoad(s) is { } busy ? $"mais ocupado {busy:0}%" : null, Frac(cl, 100));
        var clock = SensorPicker.CpuClock(s);
        CpuClockMetric = new("Clock", clock is { } c ? (c / 1000).ToString("0.0", PtBr) : null, "GHz",
            cpu?.BaseClockMhz is { } bc ? $"base {(bc / 1000.0).ToString("0.0", PtBr)} GHz" : null);
        CpuPowerMetric = new("Consumo", Num(SensorPicker.CpuPower(s)), "W", SensorPicker.CpuTdp(s) is { } tdp ? $"TDP {tdp:0} W" : null);
        if (push) CpuTempSpark = Push(cpuTemp, ct);
        if (push) CpuLoadSpark = Push(cpuLoad, cl);

        var used = SensorPicker.RamUsedGb(s);
        var totalGb = (inv?.Memory.Sum(m => m.CapacityBytes) ?? 0) / (double)(1L << 30);
        var run = inv?.Memory.Select(m => m.ConfiguredSpeedMts).Where(v => v is > 0).Min();
        MemUsed = new("Em uso", used is { } u ? u.ToString("0.0", PtBr) : null, "GB",
            $"em uso de {totalGb:0}" + (run is { } r ? $", {r} MT/s" : ""), totalGb > 0 && used is { } uu ? Math.Clamp(uu / totalGb, 0, 1) : 0);

        var gt = SensorPicker.GpuTemp(s);
        var gl = SensorPicker.GpuLoad(s);
        GpuTempMetric = new("Temperatura", Num(gt), "°C", $"limite {gpuLimit:0} °C", Frac(gt, gpuLimit));
        if (push) GpuTempSpark = Push(gpuTemp, gt);
        if (push) GpuLoadSpark = Push(gpuLoad, gl);
        var gclock = SensorPicker.GpuClock(s);
        var load = new HomeMetric("Uso", Num(gl), "%", null, Frac(gl, 100));
        var clockM = new HomeMetric("Clock", Num(gclock), "MHz", null, Frac(gclock, GpuIntegrated ? 1500 : 3100));
        if (GpuIntegrated)
        {
            var shared = SharedGpuMemoryGb(s);
            GpuMetrics = [load, clockM, new("Da RAM em uso", shared is { } sh ? sh.ToString("0.0", PtBr) : null, "GB", null, Frac(shared, totalGb > 0 ? totalGb / 2 : 8))];
            return;
        }
        var vramUsed = SensorPicker.VramUsedMb(s) / 1024;
        var vramTotal = SensorPicker.VramTotalMb(s) / 1024 ?? (MachineArtSpec.Dedicated(inv)?.VramBytes / (double)(1L << 30));
        var fan = SensorPicker.GpuFanRpm(s);
        var fanPct = fan is null ? SensorPicker.GpuFanPercent(s) : null;
        GpuMetrics =
        [
            load,
            clockM,
            new("Consumo", Num(SensorPicker.GpuPower(s)), "W", null, Frac(SensorPicker.GpuPower(s), 200)),
            new("VRAM", vramUsed is { } vu ? vu.ToString("0.0", PtBr) : null, vramTotal is { } vt ? $"/ {vt:0} GB" : "GB", null, Frac(vramUsed, vramTotal ?? 8)),
            fanPct is { } fp ? new("Ventoinha", Num(fp), "%", null, Frac(fp, 100)) : new("Ventoinha", Num(fan), "RPM", null, Frac(fan, 4000)),
            new("Memória", Num(SensorPicker.GpuMemoryTemp(s)), "°C", null, Frac(SensorPicker.GpuMemoryTemp(s), 110)),
        ];
    }

    // Memória compartilhada da integrada ("D3D Shared Memory Used" do LHM), em GB.
    private static double? SharedGpuMemoryGb(SensorSnapshot s)
    {
        double? v = null;
        foreach (var r in s.Readings)
            if (r.ComponentType == "GPU" && r.Value is { } x && r.Name.Contains("Shared Memory Used", StringComparison.Ordinal))
                v = Math.Max(v ?? 0, x);
        return v / 1024;
    }

    private static string? Num(double? v) => v is { } x && double.IsFinite(x) ? x.ToString("0", PtBr) : null;

    private static double Frac(double? v, double? max) => v is { } x && max is > 0 ? Math.Clamp(x / max.Value, 0, 1) : 0;

    private static IReadOnlyList<double?> Push(Queue<double?> q, double? v)
    {
        q.Enqueue(v);
        while (q.Count > SparkPoints)
            q.Dequeue();
        return [.. q];
    }
}

/// <summary>Quantas portas o painel traseiro desenhado tem (as mesmas do desenho da placa-mãe).</summary>
public static class MotherboardPorts
{
    public const int Usb3 = AfsBench.App.Controls.Art.MotherboardArt.PortasUsb3;
    public const int Usb2 = AfsBench.App.Controls.Art.MotherboardArt.PortasUsb2;
}
