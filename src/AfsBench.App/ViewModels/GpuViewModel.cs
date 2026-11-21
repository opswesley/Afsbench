using System.Globalization;
using AfsBench.App.Presentation;
using AfsBench.Core.Formatting;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using AfsBench.Windows.Inventory;
using AfsBench.Windows.Sensors;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Aba da placa de vídeo, no estilo do GPU-Z: ao vivo (sensores) no topo, e a ficha embaixo: o que a placa e o
/// driver informam (DirectX, PCIe, limite de energia, VBIOS) e os dados de fábrica do chip (banco do ResetExplode),
/// marcados como tal. A ficha é lida uma vez, em segundo plano, quando o inventário fica pronto.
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
    [ObservableProperty] public partial string HotspotLabel { get; private set; } = "HOTSPOT";
    [ObservableProperty] public partial string HotspotTip { get; private set; } = "Ponto mais quente do chip da placa.";
    [ObservableProperty] public partial string Clock { get; private set; } = "-";
    [ObservableProperty] public partial string Power { get; private set; } = "-";
    [ObservableProperty] public partial string Fan { get; private set; } = "-";
    [ObservableProperty] public partial string Vram { get; private set; } = "-";
    [ObservableProperty] public partial IReadOnlyList<InfoSection> Sections { get; private set; } = [];

    public void Add(SensorSnapshot s)
    {
        Load = Units.Format(SensorPicker.GpuLoad(s), "%");
        Temp = Units.Format(SensorPicker.GpuTemp(s), "°C");
        if (SensorPicker.GpuHotSpot(s) is { } hot)
        {
            Hotspot = Units.Format(hot, "°C");
            HotspotLabel = "HOTSPOT";
            HotspotTip = "Ponto mais quente do chip da placa.";
        }
        else
        {
            Hotspot = Units.Format(SensorPicker.GpuMemoryTemp(s), "°C");
            HotspotLabel = "MEMÓRIA (VRAM)";
            HotspotTip = "Temperatura da memória de vídeo. Esta placa não informa hotspot (a NVIDIA tirou esse sensor das RTX 50; GPU-Z e HWiNFO também não mostram). Memória até uns 95 °C é normal.";
        }
        Clock = Units.Format(SensorPicker.GpuClock(s), "MHz");
        Power = Units.Format(SensorPicker.GpuPower(s), "W");
        Fan = SensorPicker.GpuFanRpm(s) is { } rpm ? Units.Format(rpm, "RPM") : Units.Format(SensorPicker.GpuFanPercent(s), "%");
        Vram = SensorPicker.VramUsedMb(s) is { } used && SensorPicker.VramTotalMb(s) is { } total
            ? $"{(used / 1024).ToString("0.0", PtBr)} / {(total / 1024).ToString("0", PtBr)} GB"
            : "-";
        // A ficha só uma vez, quando o inventário já existe (a leitura do DirectX leva alguns décimos de segundo).
        if (inventory() is { } inv && Interlocked.CompareExchange(ref loading, 1, 0) == 0)
            _ = Task.Run(() =>
            {
                var gpu = inv.Gpus.OrderByDescending(g => g.VramBytes ?? 0).FirstOrDefault();
                var c = caps(gpu?.Name);
                NvmlDetails? n = null;
                try { n = gpu?.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) == true ? nvml() : null; }
                catch (Exception ex) when (ex is not OutOfMemoryException) { }
                var sections = Build(gpu, c, n);
                post(() =>
                {
                    Title = gpu?.Name ?? "Placa de vídeo";
                    Subtitle = gpu is null ? "Nenhuma placa de vídeo encontrada." : "Ao vivo e a ficha completa, no estilo do GPU-Z.";
                    Sections = sections;
                });
            });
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
