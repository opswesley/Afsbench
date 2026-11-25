using System.Text.RegularExpressions;

namespace AfsBench.Core.Sensors;

/// <summary>
/// Os nomes que o LibreHardwareMonitor (0.9.6) dá às leituras, em português simples, só para mostrar na tela.
/// O resto do programa continua usando o nome original (SensorPicker procura "CPU Package", "GPU Core"...).
/// Nome que não está aqui fica como veio.
/// </summary>
public static partial class SensorNames
{
    private static readonly Dictionary<string, string> Exact = new(StringComparer.Ordinal)
    {
        // Processador
        ["CPU Package"] = "Pacote",
        ["Core Max"] = "Núcleo mais quente",
        ["Core Average"] = "Média dos núcleos",
        ["Cores (Average)"] = "Média dos núcleos",
        ["Cores (Average Effective)"] = "Média efetiva dos núcleos",
        ["CPU Core Max"] = "Núcleo mais usado",
        ["Bus Speed"] = "Clock do barramento",
        ["CPU Total"] = "Uso total",
        ["CPU Cores"] = "Núcleos",
        ["CPU Core"] = "Núcleo",
        ["CPU Graphics"] = "Gráfico integrado",
        ["CPU Memory"] = "Controlador de memória",
        ["CPU Platform"] = "Plataforma",
        ["CPU System Agent"] = "System Agent",
        ["Core (Tctl/Tdie)"] = "Núcleo (Tctl/Tdie)",
        ["Core (Tctl)"] = "Núcleo (Tctl)",
        ["Core (Tdie)"] = "Núcleo (Tdie)",
        ["CCDs Max (Tdie)"] = "CCD mais quente",
        ["CCDs Average (Tdie)"] = "Média dos CCDs",
        ["Core Power"] = "Consumo dos núcleos",
        ["CPU TDP"] = "TDP",

        // Placa de vídeo
        ["GPU Core"] = "Chip",
        ["GPU Hot Spot"] = "Ponto mais quente",
        ["GPU Memory"] = "Memória",
        ["GPU Memory Junction"] = "Junção da memória",
        ["GPU Memory Used"] = "Memória de vídeo usada",
        ["GPU Memory Free"] = "Memória de vídeo livre",
        ["GPU Memory Total"] = "Memória de vídeo total",
        ["GPU Memory Controller"] = "Controlador de memória",
        ["GPU Package"] = "Consumo",
        ["GPU Power"] = "Energia",
        ["GPU Board Power"] = "Consumo da placa",
        ["GPU Core Voltage"] = "Tensão do chip",
        ["GPU Fan"] = "Ventoinha",
        ["GPU Shader"] = "Shader",
        ["GPU Video"] = "Vídeo",
        ["GPU Video Engine"] = "Codificador de vídeo",
        ["GPU Bus"] = "Barramento",
        ["GPU PCIe Rx"] = "PCIe recebendo",
        ["GPU PCIe Tx"] = "PCIe enviando",
        ["GPU Total"] = "Uso total",
        ["D3D 3D"] = "3D",
        ["D3D Copy"] = "Cópia",
        ["D3D Video Decode"] = "Decodificação de vídeo",
        ["D3D Video Encode"] = "Codificação de vídeo",
        ["D3D Video Processing"] = "Processamento de vídeo",
        ["D3D Dedicated Memory Used"] = "Memória dedicada usada",
        ["D3D Dedicated Memory Free"] = "Memória dedicada livre",
        ["D3D Dedicated Memory Total"] = "Memória dedicada total",
        ["D3D Shared Memory Used"] = "Memória compartilhada usada",
        ["D3D Shared Memory Free"] = "Memória compartilhada livre",
        ["D3D Shared Memory Total"] = "Memória compartilhada total",

        // Placa-mãe
        ["CPU Fan"] = "Ventoinha do processador",
        ["CPU Optional Fan"] = "Ventoinha extra do processador",
        ["Pump Fan"] = "Bomba",
        ["CPU Pump"] = "Bomba",
        ["Chipset Fan"] = "Ventoinha do chipset",
        ["System"] = "Sistema",
        ["CPU"] = "Processador",

        // Discos
        ["Temperature"] = "Temperatura",
        ["Composite Temperature"] = "Temperatura geral",
        ["Warning Temperature"] = "Temperatura de alerta",
        ["Critical Temperature"] = "Temperatura crítica",
        ["Used Space"] = "Espaço usado",
        ["Free Space"] = "Espaço livre",
        ["Total Space"] = "Espaço total",
        ["Read Activity"] = "Atividade de leitura",
        ["Write Activity"] = "Atividade de escrita",
        ["Total Activity"] = "Atividade",
        ["Read Rate"] = "Leitura",
        ["Write Rate"] = "Escrita",
        ["Data Read"] = "Total lido",
        ["Data Written"] = "Total gravado",
        ["Available Spare"] = "Reserva disponível",
        ["Available Spare Threshold"] = "Limite da reserva",
        ["Percentage Used"] = "Vida usada",
        ["Life"] = "Vida",
        ["Power On Hours"] = "Horas ligado",
        ["Power On Count"] = "Vezes ligado",

        // Memória
        ["Memory Used"] = "Em uso",
        ["Memory Available"] = "Livre",
        ["Memory"] = "Uso",
        ["Virtual Memory Used"] = "Virtual em uso",
        ["Virtual Memory Available"] = "Virtual livre",
        ["Virtual Memory"] = "Uso da virtual",

        // Rede
        ["Upload Speed"] = "Enviando",
        ["Download Speed"] = "Baixando",
        ["Data Uploaded"] = "Enviado desde que ligou",
        ["Data Downloaded"] = "Recebido desde que ligou",
        ["Network Utilization"] = "Uso da placa",
    };

    // Totais que só crescem: mínimo e máximo não dizem nada.
    private static readonly HashSet<string> RunningTotals = new(StringComparer.Ordinal)
    {
        "Data Uploaded", "Data Downloaded", "Data Read", "Data Written", "Power On Hours", "Power On Count",
    };

    // Nomes de dispositivos que o LHM dá em inglês (a memória vem em duas partes).
    private static readonly Dictionary<string, string> Devices = new(StringComparer.Ordinal)
    {
        ["Total Memory"] = "Memória física",
        ["Virtual Memory"] = "Memória virtual",
        ["Generic Memory"] = "Memória",
    };

    /// <summary>O nome do dispositivo em português, quando é um dos nomes genéricos do LHM. Os outros ficam como vieram.</summary>
    public static string Device(string name) => name is not null && Devices.TryGetValue(name, out var pt) ? pt : name ?? "";

    public static bool IsRunningTotal(string name) => RunningTotals.Contains(name ?? "");

    public static string Pt(string name)
    {
        if (string.IsNullOrEmpty(name))
            return name ?? "";
        if (Exact.TryGetValue(name, out var pt))
            return pt;

        Match m;
        if ((m = DistanceRx().Match(name)).Success)
            return $"Núcleo {m.Groups[1].Value}: margem até o limite";
        if ((m = ThreadRx().Match(name)).Success)
            return $"Núcleo {m.Groups[1].Value}, thread {m.Groups[2].Value}";
        if ((m = CoreRx().Match(name)).Success)
            return m.Groups[1].Value switch
            {
                "P-" => $"Núcleo P {m.Groups[2].Value}",
                "E-" => $"Núcleo E {m.Groups[2].Value}",
                _ => $"Núcleo {m.Groups[2].Value}",
            };
        if ((m = GpuFanRx().Match(name)).Success)
            return $"Ventoinha {m.Groups[1].Value}";
        if ((m = FanRx().Match(name)).Success)
            return $"Ventoinha {m.Groups[1].Value}";
        if ((m = ChassisFanRx().Match(name)).Success)
            return $"Ventoinha do gabinete {m.Groups[1].Value}";
        if ((m = FanControlRx().Match(name)).Success)
            return $"Controle da ventoinha {m.Groups[1].Value}";
        if ((m = TemperatureRx().Match(name)).Success)
            return $"Temperatura {m.Groups[1].Value}";
        return name;
    }

    [GeneratedRegex(@"^(?:CPU )?Core #(\d+) Distance to TjMax$")]
    private static partial Regex DistanceRx();
    [GeneratedRegex(@"^CPU Core #(\d+) Thread #(\d+)$")]
    private static partial Regex ThreadRx();
    [GeneratedRegex(@"^(CPU |P-|E-)?Core #(\d+)$")]
    private static partial Regex CoreRx();
    [GeneratedRegex(@"^GPU Fan (\d+)$")]
    private static partial Regex GpuFanRx();
    [GeneratedRegex(@"^Fan #?(\d+)$")]
    private static partial Regex FanRx();
    [GeneratedRegex(@"^Chassis Fan #?(\d+)$")]
    private static partial Regex ChassisFanRx();
    [GeneratedRegex(@"^Fan Control #?(\d+)$")]
    private static partial Regex FanControlRx();
    [GeneratedRegex(@"^Temperature #(\d+)$")]
    private static partial Regex TemperatureRx();
}
