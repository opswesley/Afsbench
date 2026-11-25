using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace AfsBench.Windows.Sensors;

/// <summary>
/// Sensores via LibreHardwareMonitor. Temperatura de CPU e sensores da placa-mãe dependem de
/// administrador e do driver PawnIO; sem eles, esses sensores simplesmente não aparecem.
/// </summary>
public sealed class LhmSensorProvider : ISensorProvider
{
    private readonly Computer computer;
    private readonly Lock gate = new();
    private readonly Dictionary<string, double?> tdpCache = [];
    private readonly Func<IReadOnlyList<NicInfo>> readNics;
    private string? nicListKey;
    private IReadOnlyDictionary<Guid, string> keptNics = new Dictionary<Guid, string>();

    public LhmSensorProvider() : this(NicFlags.Read) { }

    /// <param name="readNics">Lê as marcas das placas de rede (o WMI no programa; uma lista falsa nos testes).</param>
    public LhmSensorProvider(Func<IReadOnlyList<NicInfo>> readNics)
    {
        this.readNics = readNics;
        computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsStorageEnabled = true,
            // Rede: só lê a vazão e o total enviado e recebido de cada placa (aba Sensores, cartão Rede).
            IsNetworkEnabled = true,
        };
        computer.Open();
    }

    public static bool IsPawnIoInstalled()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
        return key is not null;
    }

    public IReadOnlyList<SensorReading> Poll()
    {
        var readings = new List<SensorReading>(128);
        lock (gate)
        {
            RefreshKeptNics(computer.Hardware);
            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType == HardwareType.Network)
                {
                    // Só a placa física e ligada; VPN, filtros do Windows e placas desligadas ficam de fora.
                    if (NetworkAdapters.GuidOf(hardware.Identifier.ToString()) is not { } nic || !keptNics.TryGetValue(nic, out var nicName))
                        continue;
                    Collect(hardware, hardware.Identifier.ToString(), LhmMapping.ComponentType(hardware.HardwareType), nicName, readings);
                    continue;
                }
                ReadHardware(hardware, readings);
                if (hardware.HardwareType == HardwareType.Cpu)
                    AddTdp(hardware, readings);
            }
        }
        return readings;
    }

    /// <summary>
    /// Lê as marcas das placas de rede só quando a lista de placas do LHM muda (o WMI é lento para cada leitura).
    /// Se o WMI falhar, nenhuma placa entra (melhor vazio do que 20 placas de lixo).
    /// </summary>
    private void RefreshKeptNics(IEnumerable<IHardware> hardware)
    {
        var key = string.Join('|', hardware.Where(h => h.HardwareType == HardwareType.Network)
            .Select(h => h.Identifier.ToString()).Order(StringComparer.Ordinal));
        if (key == nicListKey)
            return;
        nicListKey = key;
        if (key.Length == 0)
        {
            keptNics = new Dictionary<Guid, string>();
            return;
        }
        try
        {
            keptNics = NetworkAdapters.Keep(readNics());
        }
        catch (Exception)
        {
            keptNics = new Dictionary<Guid, string>();
        }
    }

    /// <summary>TDP do processador como mais um sensor (lido uma vez só; serve para conferir o consumo).</summary>
    private void AddTdp(IHardware cpu, List<SensorReading> into)
    {
        var id = cpu.Identifier.ToString();
        if (!tdpCache.TryGetValue(id, out var tdp))
            tdpCache[id] = tdp = IntelTdp.Read(cpu);
        if (tdp is not null)
            into.Add(new SensorReading(id + "/tdp", id, cpu.Name, LhmMapping.ComponentType(cpu.HardwareType), SensorKind.Power,
                SensorPicker.CpuTdpName, tdp, LhmMapping.Unit(SensorType.Power)));
    }

    /// <summary>
    /// Lê um dispositivo. Se ele falhar (driver reiniciando, peça removida), os sensores dele saem
    /// sem valor ("sem leitura") e os demais dispositivos continuam sendo lidos normalmente.
    /// </summary>
    public static void ReadHardware(IHardware hardware, List<SensorReading> into) =>
        Collect(hardware, hardware.Identifier.ToString(), LhmMapping.ComponentType(hardware.HardwareType), hardware.Name, into);

    private static void Collect(IHardware hardware, string componentId, string componentType, string componentName,
        List<SensorReading> into)
    {
        bool updated;
        try
        {
            hardware.Update();
            updated = true;
        }
        catch (Exception)
        {
            updated = false;
        }

        foreach (var sensor in hardware.Sensors ?? [])
        {
            into.Add(new SensorReading(
                sensor.Identifier.ToString(),
                componentId,
                componentName,
                componentType,
                LhmMapping.Map(sensor.SensorType),
                sensor.Name,
                updated ? LhmMapping.Value(sensor.Value) : null,
                LhmMapping.Unit(sensor.SensorType)));
        }

        // Sub-componentes (ex.: chip Super I/O da placa-mãe) entram como parte do componente pai.
        foreach (var sub in hardware.SubHardware ?? [])
            Collect(sub, componentId, componentType, componentName, into);
    }

    public void Dispose()
    {
        lock (gate)
            computer.Close();
    }
}
