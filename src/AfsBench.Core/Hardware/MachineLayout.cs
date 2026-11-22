namespace AfsBench.Core.Hardware;

/// <summary>Uma placa no PCIe: largura do link de agora e a máxima (x8 de x16, por exemplo). Null quando o Windows não diz.</summary>
public sealed record PcieLink(string Name, int? Current, int? Max);

/// <summary>Um monitor: por onde está ligado, Hz de agora e o máximo, e se é a tela do próprio notebook.</summary>
public sealed record MonitorLink(string Name, string Connection, int NowHz, int? MaxHz, bool Internal);

/// <summary>A placa de rede física em uso: cabo ou Wi-Fi e a velocidade do link em bits por segundo.</summary>
public sealed record NetLink(string Name, bool Wired, long? SpeedBps);

/// <summary>
/// Como a máquina está montada, para os desenhos: slots de memória, placa de vídeo no PCIe, discos, USB, rede,
/// monitores e dados da instalação. Cada campo que não deu para ler fica nulo (ou zero/vazio).
/// </summary>
public sealed record MachineLayout
{
    public int? MemorySlots { get; init; }
    public bool IsLaptop { get; init; }
    public PcieLink? Gpu { get; init; }
    public IReadOnlyList<PcieLink> ExtraCards { get; init; } = [];
    public int M2Used { get; init; }
    public int? M2Total { get; init; }
    public int SataUsed { get; init; }
    public int Usb3InUse { get; init; }
    public int Usb2InUse { get; init; }
    /// <summary>True: contagem pela velocidade real de cada porta. False: só deu para contar. Null: USB não foi lido.</summary>
    public bool? UsbSpeedKnown { get; init; }
    public NetLink? Network { get; init; }
    public IReadOnlyList<MonitorLink> Monitors { get; init; } = [];
    public DateTime? InstalledAt { get; init; }
    public DateTime? BootAt { get; init; }
    public bool? Uefi { get; init; }
    public bool? SecureBoot { get; init; }
    public string? Tpm { get; init; }

    public const string Internal = "Interna";

    // Tipos de chassi do SMBIOS que são portáteis: 8 portátil, 9 laptop, 10 notebook, 14 subnotebook,
    // 30 tablet, 31 conversível, 32 destacável.
    private static readonly HashSet<int> LaptopChassis = [8, 9, 10, 14, 30, 31, 32];

    // Saídas em que cabe um adaptador, na ordem de preferência.
    private static readonly string[] AdapterTargets = ["DisplayPort", "HDMI"];

    /// <summary>
    /// Nome da ligação do monitor pelo VideoOutputTechnology do Windows. Se o tipo não existe nas saídas da placa
    /// (o monitor usa adaptador, tipo DVI numa placa só com HDMI e DisplayPort), devolve a saída da placa em que o
    /// adaptador encaixa. Sem a lista de saídas da placa, devolve o tipo como o Windows informa.
    /// </summary>
    public static string ConnectionName(int videoOutputTechnology, IReadOnlyList<string> gpuOutputs)
    {
        var raw = videoOutputTechnology switch
        {
            < 0 => Internal,
            0 => "VGA",
            4 => "DVI",
            5 => "HDMI",
            6 or 11 or 13 => Internal, // LVDS, DisplayPort embutido e UDI embutido: tela do notebook.
            10 => "DisplayPort",
            12 => "UDI",
            15 => "Miracast",
            _ => "Outra",
        };
        if (raw == Internal || gpuOutputs.Count == 0 || gpuOutputs.Contains(raw, StringComparer.OrdinalIgnoreCase))
            return raw;
        return AdapterTargets.FirstOrDefault(t => gpuOutputs.Contains(t, StringComparer.OrdinalIgnoreCase)) ?? raw;
    }

    /// <summary>Verdadeiro se algum tipo de chassi (Win32_SystemEnclosure.ChassisTypes) é de portátil.</summary>
    public static bool IsLaptopChassis(IEnumerable<int> chassisTypes) => chassisTypes.Any(LaptopChassis.Contains);
}
