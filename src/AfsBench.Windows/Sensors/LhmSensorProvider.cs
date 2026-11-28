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
    private readonly NicFilter nics;

    public LhmSensorProvider() : this(NicFlags.Read) { }

    /// <param name="readNics">Lê as marcas das placas de rede (o WMI no programa; uma lista falsa nos testes).</param>
    public LhmSensorProvider(Func<IReadOnlyList<NicInfo>> readNics, TimeProvider? time = null)
    {
        nics = new NicFilter(readNics, time);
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

    /// <summary>O driver PawnIO está instalado e rodando agora? null = não deu para perguntar ao Windows.</summary>
    public static bool? IsPawnIoRunning()
    {
        var scm = OpenSCManager(null, null, ScManagerConnect);
        if (scm == 0)
            return null;
        try
        {
            var svc = OpenService(scm, "PawnIO", ServiceQueryStatus);
            if (svc == 0)
                return false; // não instalado
            try { return QueryServiceStatus(svc, out var st) ? st.CurrentState == ServiceRunning : null; }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }
    }

    /// <summary>Texto para a tela: rodando, instalado mas parado, ou não instalado.</summary>
    public static string PawnIoText(bool installed, bool? running) =>
        !installed ? "PawnIO não instalado"
        : running == false ? "PawnIO instalado, mas parado (reinicie o PC)"
        : "PawnIO instalado";

    private const uint ScManagerConnect = 0x0001, ServiceQueryStatus = 0x0004, ServiceRunning = 4;

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public uint ServiceType, CurrentState, ControlsAccepted, Win32ExitCode, ServiceSpecificExitCode, CheckPoint, WaitHint;
    }

    [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern nint OpenSCManager(string? machine, string? database, uint access);

    [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern nint OpenService(nint scm, string name, uint access);

    [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatus(nint service, out ServiceStatus status);

    [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(nint handle);

    public IReadOnlyList<SensorReading> Poll()
    {
        var readings = new List<SensorReading>(128);
        lock (gate)
            ReadAll(computer.Hardware, nics, readings, AddTdp);
        return readings;
    }

    /// <summary>
    /// Lê todos os dispositivos. Placa de rede só entra se o <see cref="NicFilter"/> disser que é física e ligada;
    /// o filtro nunca espera o WMI, então uma leitura de rede travada não segura os outros sensores.
    /// </summary>
    public static void ReadAll(IEnumerable<IHardware> hardware, NicFilter nics, List<SensorReading> into,
        Action<IHardware, List<SensorReading>>? afterCpu = null)
    {
        var all = hardware.ToList();
        var key = string.Join('|', all.Where(h => h.HardwareType == HardwareType.Network)
            .Select(h => h.Identifier.ToString()).Order(StringComparer.Ordinal));
        var kept = nics.Update(key);
        foreach (var h in all)
        {
            if (h.HardwareType == HardwareType.Network)
            {
                // Só a placa física e ligada; VPN, filtros do Windows e placas desligadas ficam de fora.
                if (NetworkAdapters.GuidOf(h.Identifier.ToString()) is { } nic && kept.TryGetValue(nic, out var nicName))
                    Collect(h, h.Identifier.ToString(), LhmMapping.ComponentType(h.HardwareType), nicName, into);
                continue;
            }
            ReadHardware(h, into);
            if (h.HardwareType == HardwareType.Cpu)
                afterCpu?.Invoke(h, into);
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
