using System.Globalization;
using AfsBench.App.Presentation;
using AfsBench.Core.Formatting;
using AfsBench.Core.Hardware;
using AfsBench.Core.Presentation;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using AfsBench.Windows.Inventory;
using AfsBench.Windows.Sensors;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Aba da placa de vídeo: o desenho e a ficha à esquerda (o que a placa e o driver informam: DirectX, PCIe, limite de
/// energia, VBIOS, e os dados de fábrica do chip do banco do ResetExplode, marcados como tal), os quadros ao vivo em
/// cima e os perfis embaixo. A ficha é lida uma vez, em segundo plano, quando o inventário fica pronto. As linhas dos
/// quadros e o gráfico do consumo são anéis de tamanho fixo (RollingSeries): nenhuma lista nova por leitura.
/// </summary>
public sealed partial class GpuViewModel(
    Func<HardwareInventory?> inventory, Func<string?, GpuCapabilities?> caps, Func<NvmlDetails?> nvml, Action<Action> post) : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private int loading;

    /// <summary>Perfis da placa (NVIDIA); montado no App.</summary>
    public GpuTuningViewModel? Tuning { get; init; }

    [ObservableProperty] public partial string Title { get; private set; } = "Placa de vídeo";
    [ObservableProperty] public partial string Subtitle { get; private set; } = "Lendo a placa...";
    [ObservableProperty] public partial string Load { get; private set; } = "-";
    [ObservableProperty] public partial string Temp { get; private set; } = "-";
    [ObservableProperty] public partial string Hotspot { get; private set; } = "-";
    /// <summary>"HOTSPOT" quando a placa informa; senão a temperatura da memória (as RTX 50 não têm hotspot).</summary>
    [ObservableProperty] public partial string HotspotLabel { get; private set; } = "Hotspot";
    [ObservableProperty] public partial string HotspotTip { get; private set; } = "Ponto mais quente do chip da placa.";
    [ObservableProperty] public partial string Clock { get; private set; } = "-";
    [ObservableProperty] public partial string Power { get; private set; } = "-";
    [ObservableProperty] public partial string Fan { get; private set; } = "-";
    [ObservableProperty] public partial string Vram { get; private set; } = "-";
    [ObservableProperty] public partial IReadOnlyList<InfoSection> Sections { get; private set; } = [];

    /// <summary>Pontos das linhas dos quadros (o último minuto, uma leitura por segundo).</summary>
    public const int SparkPoints = 60;

    /// <summary>Pontos do gráfico do consumo (os últimos 2 minutos).</summary>
    public const int PowerPoints = 120;

    // Os números dos 6 quadros ao vivo (null = sem leitura) e as linhas de cada um.
    [ObservableProperty] public partial string? LoadValue { get; private set; }
    [ObservableProperty] public partial string? TempValue { get; private set; }
    [ObservableProperty] public partial string? HotspotValue { get; private set; }
    [ObservableProperty] public partial string? ClockValue { get; private set; }
    [ObservableProperty] public partial string? PowerValue { get; private set; }
    [ObservableProperty] public partial string? FanValue { get; private set; }
    [ObservableProperty] public partial string FanUnit { get; private set; } = "RPM";
    [ObservableProperty] public partial double FanSparkMax { get; private set; } = 3000;
    /// <summary>"VRAM em uso 1,9 de 8 GB", embaixo do uso.</summary>
    [ObservableProperty] public partial string? VramSub { get; private set; }
    public RollingSeries LoadSpark { get; } = new(SparkPoints);
    public RollingSeries TempSpark { get; } = new(SparkPoints);
    public RollingSeries HotspotSpark { get; } = new(SparkPoints);
    public RollingSeries ClockSpark { get; } = new(SparkPoints);
    public RollingSeries PowerSpark { get; } = new(SparkPoints);
    public RollingSeries FanSpark { get; } = new(SparkPoints);
    public RollingSeries PowerHistory { get; } = new(PowerPoints);

    /// <summary>O desenho da placa; o nome curto ("RTX 5060") e a marca com a memória ("NVIDIA GeForce, 8 GB").</summary>
    [ObservableProperty] public partial GpuArtSpec Spec { get; private set; } = PartArtSpec.Gpu(null, null);
    [ObservableProperty] public partial string ShortName { get; private set; } = "Placa de vídeo";
    [ObservableProperty] public partial string? Brand { get; private set; }

    public void Add(SensorSnapshot s)
    {
        var load = SensorPicker.GpuLoad(s);
        var temp = SensorPicker.GpuTemp(s);
        Load = Units.Format(load, "%");
        Temp = Units.Format(temp, "°C");
        double? hotOrMem;
        if (SensorPicker.GpuHotSpot(s) is { } hot)
        {
            hotOrMem = hot;
            Hotspot = Units.Format(hot, "°C");
            HotspotLabel = "Hotspot";
            HotspotTip = "Ponto mais quente do chip da placa.";
        }
        else
        {
            hotOrMem = SensorPicker.GpuMemoryTemp(s);
            Hotspot = Units.Format(hotOrMem, "°C");
            HotspotLabel = "Memória";
            HotspotTip = "Temperatura da memória de vídeo. Esta placa não informa hotspot (a NVIDIA tirou esse sensor das RTX 50; GPU-Z e HWiNFO também não mostram). Memória até uns 95 °C é normal.";
        }
        var clock = SensorPicker.GpuClock(s);
        var power = SensorPicker.GpuPower(s);
        Clock = Units.Format(clock, "MHz");
        Power = Units.Format(power, "W");
        var rpm = SensorPicker.GpuFanRpm(s);
        var fan = rpm ?? SensorPicker.GpuFanPercent(s);
        Fan = rpm is { } r ? Units.Format(r, "RPM") : Units.Format(fan, "%");
        FanUnit = rpm is null && fan is not null ? "%" : "RPM";
        FanSparkMax = FanUnit == "%" ? 100 : 3000;
        Vram = SensorPicker.VramUsedMb(s) is { } used && SensorPicker.VramTotalMb(s) is { } total
            ? $"{(used / 1024).ToString("0.0", PtBr)} / {(total / 1024).ToString("0", PtBr)} GB"
            : "-";
        VramSub = Vram == "-" ? null : "VRAM em uso " + Vram.Replace(" / ", " de ", StringComparison.Ordinal);

        LoadValue = Num(load);
        TempValue = Num(temp);
        HotspotValue = Num(hotOrMem);
        ClockValue = Num(clock);
        PowerValue = Num(power);
        FanValue = Num(fan);
        LoadSpark.Push(load);
        TempSpark.Push(temp);
        HotspotSpark.Push(hotOrMem);
        ClockSpark.Push(clock);
        PowerSpark.Push(power);
        FanSpark.Push(fan);
        PowerHistory.Push(power);
        // A ficha só uma vez, quando o inventário já existe (a leitura do DirectX leva alguns décimos de segundo).
        if (!sheetDone && DateTime.UtcNow >= nextSheetTry && inventory() is { } inv && Interlocked.CompareExchange(ref loading, 1, 0) == 0)
            _ = Task.Run(() =>
            {
              try
              {
                var gpu = inv.Gpus.OrderByDescending(g => g.VramBytes ?? 0).FirstOrDefault();
                var c = caps(gpu?.Name);
                NvmlDetails? n = null;
                var isNvidia = gpu?.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) == true;
                try { n = isNvidia ? nvml() : null; }
                catch (Exception ex) when (ex is not OutOfMemoryException) { }
                // O driver da NVIDIA pode abrir tarde: PCIe, limite de energia e VBIOS ficam faltando; tenta de novo (poucas vezes).
                var missing = isNvidia && (n is null || n.PcieGen is null || n.PowerLimitW is null || string.IsNullOrEmpty(n.Vbios));
                var attempt = Interlocked.Increment(ref sheetAttempts);
                sheetDone = !missing || attempt >= MaxSheetAttempts;
                nextSheetTry = DateTime.UtcNow + SheetRetryEvery;
                var sections = Build(gpu, c, n);
                var vramBytes = c?.DedicatedVramBytes is > 0 ? c.DedicatedVramBytes : gpu?.VramBytes;
                var (shortName, brand) = SplitName(gpu?.Name, vramBytes);
                var spec = PartArtSpec.Gpu(gpu?.Name, vramBytes);
                post(() =>
                {
                    Title = gpu?.Name ?? "Placa de vídeo";
                    ShortName = shortName;
                    Brand = brand;
                    Spec = spec;
                    Subtitle = gpu is null ? "Nenhuma placa de vídeo encontrada."
                        : vramBytes is < 1L << 30 ? "Placa integrada: ela usa o processador e a memória do PC. Aqui aparece o uso; temperatura, clock e consumo ficam na leitura do processador."
                        : "Ao vivo e a ficha completa, no estilo do GPU-Z.";
                    Sections = sections;
                });
              }
              catch (Exception ex) when (ex is not OutOfMemoryException)
              {
                // Falhou: mostra o aviso e tenta de novo daqui a pouco (com limite).
                var attempt = Interlocked.Increment(ref sheetAttempts);
                sheetDone = attempt >= MaxSheetAttempts;
                nextSheetTry = DateTime.UtcNow + SheetRetryEvery;
                post(() => Subtitle = sheetDone ? "Não deu para ler a placa de vídeo." : "Não deu para ler a placa. Tentando de novo...");
              }
              finally { Interlocked.Exchange(ref loading, 0); }
            });
    }

    private volatile bool sheetDone;
    private int sheetAttempts;
    private DateTime nextSheetTry = DateTime.MinValue;
    private const int MaxSheetAttempts = 6;
    private static readonly TimeSpan SheetRetryEvery = TimeSpan.FromSeconds(20);

    /// <summary>A leitura dos sensores parou: os quadros ao vivo mostram "sem leitura" (a ficha continua).</summary>
    public void MarkNoReading() => Add(new SensorSnapshot(DateTimeOffset.UtcNow, []));

    // Número inteiro com ponto no milhar ("2.610"); null quando não há leitura.
    private static string? Num(double? v) => v is { } x && double.IsFinite(x) ? x.ToString("N0", PtBr) : null;

    private static readonly string[] BrandWords = ["NVIDIA", "GeForce", "AMD", "Radeon", "Intel"];

    /// <summary>"NVIDIA GeForce RTX 5060" e 8 GB viram ("RTX 5060", "NVIDIA GeForce, 8 GB").</summary>
    public static (string ShortName, string? Brand) SplitName(string? name, long? vramBytes)
    {
        if (string.IsNullOrWhiteSpace(name))
            return ("Placa de vídeo", null);
        var words = name.Replace("(R)", "", StringComparison.OrdinalIgnoreCase).Replace("(TM)", "", StringComparison.OrdinalIgnoreCase)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var brand = words.Where(w => BrandWords.Contains(w, StringComparer.OrdinalIgnoreCase)).ToList();
        var rest = string.Join(' ', words.Where(w => !BrandWords.Contains(w, StringComparer.OrdinalIgnoreCase)));
        if (rest.Length == 0)
            (rest, brand) = (string.Join(' ', words), []);
        // Menos de 1 GB dedicado: é a placa integrada, que usa a memória do PC (o "0 GB" confundia).
        var mem = vramBytes is >= 1L << 30 ? $"{Math.Round(vramBytes.Value / (double)(1L << 30)):0} GB" : vramBytes is > 0 ? "memória compartilhada" : null;
        var line = string.Join(", ", new[] { brand.Count > 0 ? string.Join(' ', brand) : null, mem }.Where(x => x is not null));
        return (rest, line.Length > 0 ? line : null);
    }

    public static IReadOnlyList<InfoSection> Build(GpuInfo? gpu, GpuCapabilities? c, NvmlDetails? n)
    {
        if (gpu is null)
            return [];
        var pci = GpuSpecDb.ParsePci(gpu.PnpDeviceId);
        var spec = pci is { } p ? GpuSpecDb.Find(p.Vendor, p.Device, gpu.Name) : null;
        var sections = new List<InfoSection>();

        var board = new List<InfoRow>();
        if (pci?.Subvendor is { } sub)
            board.Add(new("Fabricante da placa", GpuSpecDb.SubvendorName(sub)));
        var vram = c?.DedicatedVramBytes is > 0 ? c.DedicatedVramBytes : gpu.VramBytes;
        board.Add(new("Memória (VRAM)", string.Join(" ", new[] { vram is { } v ? Units.FormatBytes(v) : null, spec?.MemType }.Where(s => s is not null)) is { Length: > 0 } m ? m : "sem leitura"));
        board.Add(new("Driver", string.Join(", ", new[] { gpu.DriverVersion, gpu.DriverDate?.ToString("dd/MM/yyyy", PtBr) }.Where(s => s is not null))));
        if (c is not null)
        {
            board.Add(new("DirectX 12", c.FeatureLevel ?? "sem leitura"));
            board.Add(new("Ray tracing", c.RaytracingTier ?? "sem leitura"));
            board.Add(new("Mesh shaders", c.MeshShaders ?? "sem leitura"));
        }
        if (pci is { } id)
            board.Add(new("ID do chip (PCI)", $"{id.Vendor}:{id.Device}"));
        sections.Add(new("Placa", [new(gpu.Name, board)]));

        if (n is not null)
        {
            var link = new List<InfoRow>();
            if (n.PcieGen is { } g && n.PcieWidth is { } w)
                link.Add(new("PCIe agora", $"{g}.0 x{w}" + (n.PcieGenMax is { } gm && n.PcieWidthMax is { } wm ? $" (máximo {gm}.0 x{wm})" : "")));
            link.Add(new("Sobre o PCIe", "Parada, a placa baixa a velocidade do PCIe para economizar; em jogo ela sobe sozinha."));
            if (n.PowerLimitW is { } pl)
                link.Add(new("Limite de energia", $"{pl:0} W" + (n.PowerDefaultW is { } pd && Math.Abs(pd - pl) > 1 ? $" (padrão {pd:0} W)" : "")));
            if (n.MaxCoreMHz is { } mc)
                link.Add(new("Clock máximo do núcleo", $"{mc} MHz"));
            if (n.MaxMemMHz is { } mm)
                link.Add(new("Clock máximo da memória", $"{mm} MHz"));
            if (n.Vbios is { Length: > 0 } vb)
                link.Add(new("VBIOS", vb));
            sections.Add(new("Conexão e energia", [new("Lido do driver da NVIDIA", link)]));
        }

        if (spec is not null)
        {
            var chip = new List<InfoRow>
            {
                new("Chip", $"{spec.Chip} ({spec.Arch})"),
                new("Fabricação", spec.Process),
                new("Tamanho do chip", $"{spec.DieMm2} mm²"),
                new("Transistores", $"{spec.TransistorsBi.ToString("0.#", PtBr)} bilhões"),
                new("Núcleos (shaders)", spec.Shaders.ToString("N0", PtBr)),
                new("ROPs / TMUs", $"{spec.Rops} / {spec.Tmus}"),
                new("Clock de fábrica", $"{spec.BaseMHz} MHz, até {spec.BoostMHz} MHz no boost"),
                new("Consumo de fábrica (TDP)", $"{spec.TdpW} W"),
                new("Lançamento", spec.Release),
            };
            if (GpuSpecDb.ArchFeatures.TryGetValue(spec.Arch, out var tech))
                chip.Add(new("Tecnologias", tech));
            sections.Add(new("Chip (dados de fábrica)", [new("Do banco de dados de placas, não lido da placa", chip)]));
        }
        return sections;
    }
}
