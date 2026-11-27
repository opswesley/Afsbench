using System.Text.RegularExpressions;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;

namespace AfsBench.Core.Presentation;

/// <summary>Um slot de memória no desenho: o rótulo, se tem pente e se roda abaixo do nominal (laranja).</summary>
public sealed record BoardSlot(string Label, bool Used, bool Slow);

/// <summary>Uma placa extra no PCIe (captura, NVMe num adaptador): o nome curto e a largura (1 = x1).</summary>
public sealed record BoardCard(string Label, int? Width);

/// <summary>
/// O que o desenho da placa-mãe precisa, montado do layout da máquina e do inventário. Número nulo é "não sei": nada
/// aceso nem apagado de propósito, só o slot ou a porta vazios.
/// </summary>
public sealed record BoardArtSpec
{
    public CpuArtSpec Cpu { get; init; } = new("CPU", "", CpuStyle.Generico);
    /// <summary>Cor da marca no processador (#rrggbb).</summary>
    public string CpuColor { get; init; } = "#a8b0bf";
    public string? Socket { get; init; }
    public IReadOnlyList<BoardSlot> Slots { get; init; } = [];
    /// <summary>Nome da placa de vídeo dedicada no x16 ("GEFORCE RTX 5060"); null sem dedicada.</summary>
    public string? GpuLabel { get; init; }
    /// <summary>Largura de agora do link da placa ("x8"); null quando o Windows não diz.</summary>
    public string? GpuWidth { get; init; }
    /// <summary>A placa roda numa largura menor que a máxima dela.</summary>
    public bool GpuNarrow { get; init; }
    public IReadOnlyList<BoardCard> Extras { get; init; } = [];
    public int M2Used { get; init; }
    public int SataUsed { get; init; }
    /// <summary>Portas USB em uso; null quando não deu para ler (fica tudo apagado).</summary>
    public int? Usb3InUse { get; init; }
    public int? Usb2InUse { get; init; }
    /// <summary>Cabo de rede ligado (LED do RJ45). Null sem leitura; false é Wi-Fi.</summary>
    public bool? Wired { get; init; }
    public string? Chipset { get; init; }
}

/// <summary>O que o desenho do notebook precisa.</summary>
public sealed record LaptopArtSpec
{
    public CpuArtSpec Cpu { get; init; } = new("CPU", "", CpuStyle.Generico);
    public string CpuColor { get; init; } = "#a8b0bf";
    /// <summary>"1920 × 1080"; null sem leitura.</summary>
    public string? Resolution { get; init; }
    public int? Hz { get; init; }
    /// <summary>Nome da dedicada para o adesivo ("RTX 3050"); null quando só tem a integrada.</summary>
    public string? DedicatedLabel { get; init; }
    public GpuVendor DedicatedVendor { get; init; } = GpuVendor.Nvidia;
    public int? Usb3InUse { get; init; }
    /// <summary>Carga da bateria (0 a 100) para o ícone da tela; null sem leitura.</summary>
    public int? Battery { get; init; }
    /// <summary>Carregando: o LED da frente fica laranja; senão verde.</summary>
    public bool Charging { get; init; }
}

/// <summary>Monta as specs da placa-mãe e do notebook.</summary>
public static partial class MachineArtSpec
{
    [GeneratedRegex(@"^\s*socket\s*\d*\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UselessSocket();

    public static string CpuColor(CpuStyle style) => style switch
    {
        CpuStyle.Aluminio => "#3d7bff",
        CpuStyle.IntelCore => "#4aa3ff",
        CpuStyle.Ryzen => "#ff7a2f",
        _ => "#a8b0bf",
    };

    /// <summary>
    /// Soquete do processador. O Windows costuma dizer "SOCKET 0", que não serve: aí tenta pelo nome (Xeon E5 v3/v4 é
    /// LGA 2011-3, Ryzen 1000 a 5000 de desktop é AM4, 7000 e 9000 é AM5). Sem ter certeza (E5 v1/v2, Threadripper,
    /// notebook), null.
    /// </summary>
    public static string? Socket(CpuInfo? cpu)
    {
        if (cpu is null)
            return null;
        if (!string.IsNullOrWhiteSpace(cpu.Socket) && !UselessSocket().IsMatch(cpu.Socket))
            return cpu.Socket.Trim();
        var n = cpu.Name;
        if (Regex.IsMatch(n, @"\bE5-\d{4}[A-Z]?\s*v[34]\b", RegexOptions.IgnoreCase)) return "LGA 2011-3";
        // Threadripper tem soquetes próprios (TR4, sTRX4, sWRX8...): sem certeza, nada.
        if (Regex.IsMatch(n, @"\bThreadripper\b", RegexOptions.IgnoreCase)) return null;
        // Ryzen de desktop (sem H, HS, HX ou U no fim do modelo): o primeiro dígito do modelo diz a geração.
        if (Regex.Match(n, @"\bRyzen\b.*?\b(\d)\d{3}([A-Z0-9]*)\b", RegexOptions.IgnoreCase) is { Success: true } r
            && !Regex.IsMatch(r.Groups[2].Value, @"^(H|HS|HX|U)(3D)?$", RegexOptions.IgnoreCase))
            return r.Groups[1].Value[0] switch { >= '1' and <= '5' => "AM4", '7' or '9' => "AM5", _ => null };
        return null;
    }

    /// <summary>A placa de vídeo dedicada do inventário (a primeira que não é integrada), ou null.</summary>
    public static GpuInfo? Dedicated(HardwareInventory? inv) =>
        inv?.Gpus.FirstOrDefault(g => !PartArtSpec.Gpu(g.Name, g.VramBytes).Integrated);

    public static BoardArtSpec Board(MachineLayout? layout, HardwareInventory? inv, IReadOnlyList<SlotStick> slots, string? chipset)
    {
        var cpuInfo = inv?.Cpus.FirstOrDefault();
        var cpu = PartArtSpec.Cpu(cpuInfo?.Name);
        var gpu = Dedicated(inv);
        var link = layout?.Gpu;
        var known = layout?.UsbSpeedKnown is not null;
        return new BoardArtSpec
        {
            Cpu = cpu,
            CpuColor = CpuColor(cpu.Style),
            Socket = Socket(cpuInfo),
            Slots = [.. slots.Select(s => new BoardSlot(s.Label, s.Used, s.Slow))],
            GpuLabel = gpu is null ? null : PartArtSpec.Gpu(gpu.Name, gpu.VramBytes).Label,
            GpuWidth = gpu is not null && link?.Current is > 0 ? $"x{link.Current}" : null,
            GpuNarrow = gpu is not null && link is { Current: > 0, Max: > 0 } && link.Current < link.Max,
            Extras = [.. (layout?.ExtraCards ?? []).Select(c => new BoardCard(ShortCard(c.Name), c.Current ?? c.Max))],
            M2Used = layout?.M2Used ?? 0,
            SataUsed = layout?.SataUsed ?? 0,
            Usb3InUse = known ? layout!.Usb3InUse : null,
            Usb2InUse = known ? layout!.Usb2InUse : null,
            Wired = layout?.Network?.Wired,
            Chipset = chipset,
        };
    }

    public static LaptopArtSpec Laptop(MachineLayout? layout, HardwareInventory? inv, int? battery, bool charging)
    {
        var cpu = PartArtSpec.Cpu(inv?.Cpus.FirstOrDefault()?.Name);
        var mon = inv?.Monitors.FirstOrDefault();
        var link = layout?.Monitors.FirstOrDefault(m => m.Internal) ?? layout?.Monitors.FirstOrDefault();
        var gpu = Dedicated(inv);
        var gspec = gpu is null ? null : PartArtSpec.Gpu(gpu.Name, gpu.VramBytes);
        return new LaptopArtSpec
        {
            Cpu = cpu,
            CpuColor = CpuColor(cpu.Style),
            Resolution = mon is { Width: > 0, Height: > 0 } ? $"{mon.Width} × {mon.Height}" : null,
            Hz = link?.NowHz is > 0 ? link.NowHz : mon?.CurrentRefreshHz is > 0 ? mon.CurrentRefreshHz : null,
            DedicatedLabel = gspec is null ? null : Regex.Replace(Regex.Replace(gspec.Label, @"\b(GEFORCE|RADEON)\b", ""), @"\b(LAPTOP GPU|LAPTOP)\b", "").Trim(),
            DedicatedVendor = gspec?.Vendor ?? GpuVendor.Nvidia,
            Usb3InUse = layout?.UsbSpeedKnown is null ? null : layout.Usb3InUse,
            Battery = battery is >= 0 and <= 100 ? battery : null,
            Charging = charging,
        };
    }

    // Nome curto de uma placa extra para caber no slot: sem marca registrada nem parênteses, até 3 palavras.
    private static string ShortCard(string name)
    {
        var s = Regex.Replace(name, @"\((R|TM|C)\)|\(.*?\)", "", RegexOptions.IgnoreCase);
        var words = s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(3);
        return string.Join(' ', words);
    }
}
