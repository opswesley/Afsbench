using System.Management;
using System.Runtime.InteropServices;
using AfsBench.Core.Hardware;
using Microsoft.Win32;

namespace AfsBench.Windows.Inventory;

/// <summary>
/// Lê como a máquina está montada (para os desenhos). Só leitura: WMI, SetupAPI, registro e consultas aos hubs USB.
/// Cada parte roda separada e com tempo máximo: se uma travar ou falhar, só ela fica nula e o resto segue.
/// </summary>
public static partial class MachineLayoutProbe
{
    private static readonly TimeSpan PartTimeout = TimeSpan.FromSeconds(8);
    private const string StorageNamespace = @"root\Microsoft\Windows\Storage";
    private const string SecureBootKey = @"SYSTEM\CurrentControlSet\Control\SecureBoot\State";
    private static readonly string[] VirtualNames = ["Radmin", "WARP", "VPN", "TAP"];

    // Cada parte é uma só para o programa todo: se uma leitura ficar presa, a próxima não abre outra thread,
    // só pula a parte (fica o valor anterior) até a presa voltar.
    private static readonly TimedPart<int?> SlotsPart = new("memória", ReadMemorySlots);
    private static readonly TimedPart<bool?> LaptopPart = new("chassi", ReadIsLaptop);
    private static readonly TimedPart<PcieInfo> PciePart = new("pcie", ReadPcie);
    private static readonly TimedPart<DiskCount> DisksPart = new("discos", ReadDisks);
    private static readonly TimedPart<UsbSnapshot> UsbPart = new("usb", ReadUsb);

    /// <summary>Chaves "vvvv:pppp" dos aparelhos que a pessoa marcou "não contar" e "contar" (o App liga a isto).</summary>
    public static Func<IReadOnlySet<string>>? UsbNotCounted { get; set; }
    public static Func<IReadOnlySet<string>>? UsbCounted { get; set; }
    private static readonly TimedPart<NetLink> NetPart = new("rede", ReadNetwork);
    private static readonly TimedPart<List<MonitorLink>> MonitorsPart = new("monitores", ReadMonitors);
    private static readonly TimedPart<OsDates> OsPart = new("windows", ReadOsDates);
    private static readonly TimedPart<bool?> UefiPart = new("uefi", ReadUefi);
    private static readonly TimedPart<bool?> SecureBootPart = new("secure boot", ReadSecureBoot);
    private static readonly TimedPart<string> TpmPart = new("tpm", ReadTpm);

    /// <summary>Leitura completa, bloqueando quem chama (no máximo uns 8 s). Use fora da thread da tela.</summary>
    public static MachineLayout Read() => ReadAsync(CancellationToken.None).GetAwaiter().GetResult();

    /// <summary>Leitura completa: todas as partes ao mesmo tempo, cada uma com o seu limite de tempo. Nunca lança.</summary>
    public static async Task<MachineLayout> ReadAsync(CancellationToken ct)
    {
        var slots = SlotsPart.RunAsync(PartTimeout, ct);
        var laptop = LaptopPart.RunAsync(PartTimeout, ct);
        var pcie = PciePart.RunAsync(PartTimeout, ct);
        var disks = DisksPart.RunAsync(PartTimeout, ct);
        var usb = UsbPart.RunAsync(PartTimeout, ct);
        var net = NetPart.RunAsync(PartTimeout, ct);
        var monitors = MonitorsPart.RunAsync(PartTimeout, ct);
        var os = OsPart.RunAsync(PartTimeout, ct);
        var uefi = UefiPart.RunAsync(PartTimeout, ct);
        var secure = SecureBootPart.RunAsync(PartTimeout, ct);
        var tpm = TpmPart.RunAsync(PartTimeout, ct);
        await Task.WhenAll(slots, laptop, pcie, disks, usb, net, monitors, os, uefi, secure, tpm);

        return new MachineLayout
        {
            MemorySlots = slots.Result.Value,
            IsLaptop = laptop.Result.Value ?? false,
            Gpu = pcie.Result.Value?.Gpu,
            ExtraCards = pcie.Result.Value?.Extra ?? [],
            M2Used = disks.Result.Value?.M2 ?? 0,
            SataUsed = disks.Result.Value?.Sata ?? 0,
            UsbDevices = usb.Result.Value?.Devices ?? [],
            Usb3InUse = usb.Result.Value?.Count.Usb3 ?? 0,
            Usb2InUse = usb.Result.Value?.Count.Usb2 ?? 0,
            Usb2CapableOf3 = usb.Result.Value?.Count.Usb2Capable3 ?? 0,
            UsbSpeedKnown = usb.Result.Value is null ? null : true,
            Network = net.Result.Value,
            Monitors = monitors.Result.Value ?? [],
            InstalledAt = os.Result.Value?.Installed,
            BootAt = os.Result.Value?.Boot ?? DateTime.Now - TimeSpan.FromMilliseconds(Environment.TickCount64),
            Uefi = uefi.Result.Value,
            SecureBoot = secure.Result.Value,
            Tpm = tpm.Result.Value,
            FailedParts = Failed(
                (SlotsPart.Name, slots.Result.Status), (LaptopPart.Name, laptop.Result.Status), (PciePart.Name, pcie.Result.Status),
                (DisksPart.Name, disks.Result.Status), (UsbPart.Name, usb.Result.Status), (NetPart.Name, net.Result.Status),
                (MonitorsPart.Name, monitors.Result.Status), (OsPart.Name, os.Result.Status), (UefiPart.Name, uefi.Result.Status),
                (SecureBootPart.Name, secure.Result.Status), (TpmPart.Name, tpm.Result.Status)),
        };
    }

    /// <summary>
    /// Relê só USB e rede (o que muda com o PC ligado). Parte que falhar, demorar ou ainda estiver presa da vez
    /// anterior mantém o valor anterior. Nunca lança.
    /// </summary>
    public static async Task<MachineLayout> ReadLiveAsync(MachineLayout previous, CancellationToken ct)
    {
        var usb = UsbPart.RunAsync(PartTimeout, ct);
        var net = NetPart.RunAsync(PartTimeout, ct);
        await Task.WhenAll(usb, net);
        var layout = previous with { FailedParts = Failed((UsbPart.Name, usb.Result.Status), (NetPart.Name, net.Result.Status)) };
        if (usb.Result.Ok && usb.Result.Value is { } u)
            layout = layout with { UsbDevices = u.Devices, Usb3InUse = u.Count.Usb3, Usb2InUse = u.Count.Usb2, Usb2CapableOf3 = u.Count.Usb2Capable3, UsbSpeedKnown = true };
        if (net.Result.Ok)
            layout = layout with { Network = net.Result.Value };
        return layout;
    }

    private static List<string> Failed(params (string Name, TimedPartStatus Status)[] parts) =>
        [.. parts.Where(p => p.Status != TimedPartStatus.Ok).Select(p => p.Status switch
        {
            TimedPartStatus.TimedOut => p.Name + " (sem resposta)",
            TimedPartStatus.Skipped => p.Name + " (ainda presa)",
            _ => p.Name + " (erro)",
        })];

    // ---------- Memória e chassi ----------

    // O Windows pode listar a mesma placa em mais de um "array" com o total repetido: fica o maior.
    private static int? ReadMemorySlots()
    {
        var counts = Query("SELECT MemoryDevices FROM Win32_PhysicalMemoryArray")
            .Select(m => m["MemoryDevices"] is ushort n ? (int)n : m["MemoryDevices"] is uint u ? (int)u : 0)
            .Where(n => n > 0)
            .ToList();
        return counts.Count == 0 ? null : counts.Max();
    }

    private static bool? ReadIsLaptop()
    {
        var types = Query("SELECT ChassisTypes FROM Win32_SystemEnclosure")
            .SelectMany(m => m["ChassisTypes"] as ushort[] ?? [])
            .Select(t => (int)t)
            .ToList();
        return types.Count == 0 ? null : MachineLayout.IsLaptopChassis(types);
    }

    // ---------- PCIe ----------

    private sealed record PcieInfo(PcieLink? Gpu, IReadOnlyList<PcieLink> Extra);

    private sealed record PciDevice(string Name, string? Parent, int BaseClass, int SubClass, int DeviceType, int? Current, int? Max);

    private static PcieInfo ReadPcie()
    {
        var devices = PciDevices();
        // Placa de vídeo: a de link mais largo entre as de vídeo no PCIe.
        var gpu = devices.Where(d => d.BaseClass == 0x03 && d.Current is not null)
            .OrderByDescending(d => d.Max ?? d.Current)
            .FirstOrDefault();
        var extra = devices
            .Where(d => d.DeviceType is 2 or 3 && d.Current is not null)
            .Where(d => !IsOnBoardClass(d.BaseClass, d.SubClass))
            // O áudio HDMI da placa de vídeo fica atrás da mesma porta: é a própria placa.
            .Where(d => gpu is null || d.Parent is null || !d.Parent.Equals(gpu.Parent, StringComparison.OrdinalIgnoreCase))
            .Select(d => new PcieLink(d.Name, d.Current, d.Max))
            .ToList();
        return new PcieInfo(gpu is null ? null : new PcieLink(gpu.Name, gpu.Current, gpu.Max), extra);
    }

    // Classes que quase sempre são da própria placa-mãe: disco (conta como M.2), vídeo, pontes, sistema,
    // USB/SMBus e a rede por cabo. Sem um jeito confiável de saber o slot, ficam fora das placas extras.
    private static bool IsOnBoardClass(int baseClass, int subClass) =>
        baseClass is 0x01 or 0x03 or 0x05 or 0x06 or 0x08 or 0x0C or 0x11 || baseClass == 0x02 && subClass == 0x00;

    private static List<PciDevice> PciDevices()
    {
        var list = new List<PciDevice>();
        var set = SetupDiGetClassDevsW(IntPtr.Zero, "PCI", IntPtr.Zero, DigcfPresent | DigcfAllClasses);
        if (set == InvalidHandle)
            return list;
        try
        {
            var data = SpDevInfoData.Create();
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref data); i++)
            {
                var baseClass = UInt32Prop(set, ref data, PciBaseClass);
                if (baseClass is null)
                    continue;
                list.Add(new PciDevice(
                    StringProp(set, ref data, DeviceFriendlyName) ?? StringProp(set, ref data, DeviceDesc) ?? "Placa PCIe",
                    StringProp(set, ref data, DeviceParent),
                    (int)baseClass.Value,
                    (int)(UInt32Prop(set, ref data, PciSubClass) ?? 0),
                    (int)(UInt32Prop(set, ref data, PciDeviceType) ?? 0),
                    Width(UInt32Prop(set, ref data, PciCurrentLinkWidth)),
                    Width(UInt32Prop(set, ref data, PciMaxLinkWidth))));
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
        return list;
    }

    // Larguras válidas do PCIe; zero ou lixo vira nulo.
    private static int? Width(uint? w) => w is 1 or 2 or 4 or 8 or 12 or 16 or 32 ? (int)w.Value : null;

    // ---------- Discos ----------

    private sealed record DiskCount(int M2, int Sata);

    private static DiskCount ReadDisks()
    {
        int m2 = 0, sata = 0;
        foreach (var d in Query("SELECT BusType FROM MSFT_PhysicalDisk", StorageNamespace))
        {
            switch (d["BusType"] as ushort?)
            {
                case 17: m2++; break;   // NVMe
                case 11: sata++; break; // SATA
            }
        }
        return new DiskCount(m2, sata);
    }

    // ---------- USB ----------

    /// <summary>
    /// Pergunta a cada hub USB o que está ligado em cada porta e em que velocidade (o mesmo que o USBView faz).
    /// Hubs não contam como aparelho. Null se nenhum hub respondeu.
    /// </summary>
    private static UsbSnapshot? ReadUsb()
    {
        var devices = new List<UsbDeviceInfo>();
        var readings = new List<UsbPortReading>();
        var anyUserPort = false; // o firmware informa pelo menos uma porta "de verdade": dá para ignorar as internas
        int hubsRead = 0;
        foreach (var path in InterfacePaths(UsbHubInterface))
        {
            using var hub = CreateFileW(path, 0, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (hub.IsInvalid)
                continue;
            var node = new byte[256];
            if (!DeviceIoControl(hub, IoctlUsbGetNodeInformation, node, node.Length, node, node.Length, out _, IntPtr.Zero))
                continue;
            hubsRead++;
            int ports = node[6]; // USB_NODE_INFORMATION: NodeType (4 bytes) e o descritor do hub; bNumberOfPorts no byte 6.
            for (var port = 1; port <= ports; port++)
            {
                var info = new byte[512];
                BitConverter.TryWriteBytes(info.AsSpan(0, 4), port);
                if (!DeviceIoControl(hub, IoctlUsbGetNodeConnectionInformationEx, info, info.Length, info, info.Length, out var got, IntPtr.Zero) || got < 35)
                    continue;
                // USB_NODE_CONNECTION_INFORMATION_EX (empacotada): Speed no 23, DeviceIsHub no 24, ConnectionStatus no 31.
                var connected = BitConverter.ToInt32(info, 31) == 1;
                var userPort = UserConnectable(hub, port);
                anyUserPort |= userPort == true;
                if (!connected)
                    continue;
                var (now, capable) = SuperSpeedFlags(hub, port);
                readings.Add(new UsbPortReading($"{hubsRead}:{port}", true, info[24] != 0, info[23], now, capable, userPort));
                if (info[24] == 0) // hub não é aparelho
                {
                    // USB_NODE_CONNECTION_INFORMATION_EX: o descritor do aparelho começa no byte 4 (classe 8, fabricante 12, produto 14,
                    // índices dos textos de fabricante e produto 18 e 19).
                    int vendor = BitConverter.ToUInt16(info, 12), product = BitConverter.ToUInt16(info, 14), devClass = info[8];
                    var name = UsbString(hub, port, info[19]);
                    var maker = UsbString(hub, port, info[18]);
                    var kind = UsbDeviceNames.Classify(name, maker, vendor, devClass, isHub: false);
                    var shown = !string.IsNullOrWhiteSpace(name) ? name!.Trim() : !string.IsNullOrWhiteSpace(maker) ? maker!.Trim() + " (aparelho USB)" : "Aparelho USB";
                    devices.Add(new UsbDeviceInfo(UsbDeviceNames.Key(vendor, product), shown, kind, userPort == false, info[23], now, capable));
                }
            }
        }
        if (hubsRead == 0)
            return null;
        // Porta interna só vale quando o firmware informa as portas de verdade (senão tudo viraria "interno").
        if (!anyUserPort)
            devices = [.. devices.Select(d => d with { InternalPort = false })];
        var count = UsbDeviceNames.Count(devices, UsbNotCounted?.Invoke(), UsbCounted?.Invoke());
        return new UsbSnapshot(count, devices);
    }

    /// <summary>
    /// IOCTL_USB_GET_PORT_CONNECTOR_PROPERTIES (Windows 8 ou mais novo): o bit 0 de UsbPortProperties diz se a porta é uma entrada que
    /// o usuário vê. Portas de câmera, Bluetooth e leitor de cartão do notebook vêm como "não". null = o Windows não respondeu.
    /// </summary>
    private static bool? UserConnectable(Microsoft.Win32.SafeHandles.SafeFileHandle hub, int port)
    {
        var buf = new byte[512];
        BitConverter.TryWriteBytes(buf.AsSpan(0, 4), port);
        if (!DeviceIoControl(hub, IoctlUsbGetPortConnectorProperties, buf, buf.Length, buf, buf.Length, out var got, IntPtr.Zero) || got < 12)
            return null;
        return (BitConverter.ToUInt32(buf, 8) & 0x1) != 0; // USB_PORT_CONNECTOR_PROPERTIES: ConnectionIndex, ActualLength, UsbPortProperties
    }

    /// <summary>
    /// Texto que o próprio aparelho informa (fabricante ou produto), pelo IOCTL_USB_GET_DESCRIPTOR_FROM_NODE_CONNECTION (como o USBView).
    /// null se o aparelho não tem o texto ou não respondeu.
    /// </summary>
    private static string? UsbString(Microsoft.Win32.SafeHandles.SafeFileHandle hub, int port, byte index)
    {
        if (index == 0)
            return null;
        var buf = new byte[12 + 255];
        BitConverter.TryWriteBytes(buf.AsSpan(0, 4), port);
        buf[4] = 0x80; // IN, padrão, aparelho
        buf[5] = 0x06; // GET_DESCRIPTOR
        BitConverter.TryWriteBytes(buf.AsSpan(6, 2), (ushort)((3 << 8) | index)); // texto de número "index"
        BitConverter.TryWriteBytes(buf.AsSpan(8, 2), (ushort)0x0409);            // inglês (EUA)
        BitConverter.TryWriteBytes(buf.AsSpan(10, 2), (ushort)255);
        if (!DeviceIoControl(hub, IoctlUsbGetDescriptorFromNodeConnection, buf, buf.Length, buf, buf.Length, out var got, IntPtr.Zero) || got < 14)
            return null;
        int len = Math.Min(buf[12], (int)got - 12);
        if (len < 4 || buf[13] != 3)
            return null;
        var text = System.Text.Encoding.Unicode.GetString(buf, 14, len - 2).Trim('\0', ' ');
        return text.Length > 0 && text.All(c => !char.IsControl(c)) ? text : null;
    }

    // USB_NODE_CONNECTION_INFORMATION_EX_V2: entra ConnectionIndex, Length = 16 e os protocolos (1.1, 2.0 e 3.0);
    // volta Flags no byte 12: bit 0 = rodando em SuperSpeed ou mais; bit 1 = aguenta SuperSpeed (mesmo que esteja mais lento).
    private static (bool Now, bool Capable) SuperSpeedFlags(Microsoft.Win32.SafeHandles.SafeFileHandle hub, int port)
    {
        var v2 = new byte[16];
        BitConverter.TryWriteBytes(v2.AsSpan(0, 4), port);
        BitConverter.TryWriteBytes(v2.AsSpan(4, 4), 16);
        BitConverter.TryWriteBytes(v2.AsSpan(8, 4), 0x7);
        if (!DeviceIoControl(hub, IoctlUsbGetNodeConnectionInformationExV2, v2, v2.Length, v2, v2.Length, out var got, IntPtr.Zero) || got < 16)
            return (false, false);
        var flags = BitConverter.ToUInt32(v2, 12);
        return ((flags & 0x1) != 0, (flags & 0x2) != 0);
    }

    // ---------- Rede ----------

    private static NetLink? ReadNetwork()
    {
        var adapters = Query("SELECT Name, InterfaceDescription, Virtual, MediaConnectState, NdisPhysicalMedium, Speed FROM MSFT_NetAdapter", @"root\StandardCimv2")
            .Where(a => a["Virtual"] is not true)
            .Where(a => a["MediaConnectState"] is uint state && state == 1)
            .Select(a => new
            {
                Name = WmiMappings.Clean(a["Name"]?.ToString()) ?? "Rede",
                Description = a["InterfaceDescription"]?.ToString() ?? "",
                Medium = a["NdisPhysicalMedium"] as uint? ?? 0,
                Speed = a["Speed"] is ulong s && s is > 0 and < long.MaxValue ? (long?)s : null,
            })
            .Where(a => !VirtualNames.Any(v => a.Name.Contains(v, StringComparison.OrdinalIgnoreCase)
                                               || a.Description.Contains(v, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        // Cabo (802.3) primeiro; depois a mais rápida.
        var pick = adapters.OrderByDescending(a => a.Medium == 14).ThenByDescending(a => a.Speed ?? 0).FirstOrDefault();
        return pick is null ? null : new NetLink(pick.Name, pick.Medium == 14, pick.Speed);
    }

    // ---------- Monitores ----------

    private static List<MonitorLink> ReadMonitors()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var m in Query("SELECT InstanceName, UserFriendlyName FROM WmiMonitorID", @"root\wmi"))
                if (m["InstanceName"] is string inst && m["UserFriendlyName"] is ushort[] chars)
                    names[inst] = new string(chars.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim();
        }
        catch (ManagementException)
        {
            // Sem EDID: monitor aparece com nome genérico.
        }
        var screens = DisplayCollector.ActiveScreens();
        var pcieGpu = new Lazy<string?>(() => PciDevices().Where(d => d.BaseClass == 0x03 && d.Current is not null)
            .OrderByDescending(d => d.Max ?? d.Current).FirstOrDefault()?.Name);
        var list = new List<MonitorLink>();
        foreach (var m in Query("SELECT InstanceName, VideoOutputTechnology, Active FROM WmiMonitorConnectionParams", @"root\wmi"))
        {
            if (m["Active"] is false || m["InstanceName"] is not string instance)
                continue;
            var tech = m["VideoOutputTechnology"] is uint t ? unchecked((int)t) : -1;
            var screen = screens.FirstOrDefault(s => instance.StartsWith(s.InstancePrefix, StringComparison.OrdinalIgnoreCase));
            // Saídas pela placa que liga este monitor (ou a placa de vídeo do PCIe). Placa fora das famílias
            // conhecidas: vai o tipo como o Windows informa.
            var gpuName = string.IsNullOrWhiteSpace(screen.AdapterName) ? pcieGpu.Value : screen.AdapterName;
            var connection = MachineLayout.ConnectionName(tech, MachineLayout.KnownGpuOutputs(gpuName));
            var nowHz = screen.DeviceName is { } dev ? DisplayCollector.CurrentRefreshHz(dev) ?? 0 : 0;
            var maxHz = screen.DeviceName is { } dev2 ? DisplayCollector.MaxRefreshHz(dev2) : null;
            names.TryGetValue(instance, out var name);
            list.Add(new MonitorLink(string.IsNullOrEmpty(name) ? "Monitor" : name, connection, nowHz, maxHz,
                connection == MachineLayout.Internal));
        }
        return list;
    }

    // ---------- Windows, firmware e TPM ----------

    private sealed record OsDates(DateTime? Installed, DateTime? Boot);

    private static OsDates ReadOsDates()
    {
        var os = Query("SELECT InstallDate, LastBootUpTime FROM Win32_OperatingSystem").First();
        return new OsDates(CimDate(os["InstallDate"]), CimDate(os["LastBootUpTime"]));
    }

    private static DateTime? CimDate(object? value)
    {
        try { return value is string s ? ManagementDateTimeConverter.ToDateTime(s) : null; }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    private static bool? ReadUefi() => GetFirmwareType(out var type) ? type switch { 2 => true, 1 => false, _ => null } : null;

    // Mesmo valor que o Confirm-SecureBootUEFI mostra, só que sem precisar de administrador.
    private static bool? ReadSecureBoot()
    {
        using var key = Registry.LocalMachine.OpenSubKey(SecureBootKey, writable: false);
        return key?.GetValue("UEFISecureBootEnabled") is int v ? v != 0 : null;
    }

    /// <summary>Versão do TPM ("2.0", "1.2") ou "Nenhum". O WMI exige administrador; sem ele, pergunta ao TBS do Windows.</summary>
    private static string? ReadTpm()
    {
        try
        {
            var tpm = Query("SELECT SpecVersion FROM Win32_Tpm", @"root\cimv2\security\microsofttpm").FirstOrDefault();
            if (tpm?["SpecVersion"] is string spec && spec.Split(',')[0].Trim() is { Length: > 0 } version)
                return version;
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or COMException)
        {
            // Sem permissão: segue para o TBS.
        }
        var info = new TpmDeviceInfo { StructVersion = 1 };
        var result = Tbsi_GetDeviceInfo((uint)Marshal.SizeOf<TpmDeviceInfo>(), ref info);
        if (result == TbsTpmNotFound)
            return "Nenhum";
        return result != 0 ? null : info.TpmVersion switch { 2 => "2.0", 1 => "1.2", _ => null };
    }

    // ---------- WMI ----------

    private static List<ManagementBaseObject> Query(string wql, string scope = @"root\cimv2")
    {
        var options = new System.Management.EnumerationOptions { Timeout = PartTimeout, ReturnImmediately = false };
        using var searcher = new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(wql), options);
        return searcher.Get().Cast<ManagementBaseObject>().ToList();
    }

    // ---------- SetupAPI ----------

    private static readonly Guid UsbHubInterface = new("f18a0e88-c30c-11d0-8815-00a0c906bed8");
    private static readonly Guid PciProps = new("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62");
    private static readonly Guid DeviceProps = new("a45c254e-df1c-4efd-8020-67d146a850e0");
    private static readonly DevPropKey PciDeviceType = new(PciProps, 1);
    private static readonly DevPropKey PciBaseClass = new(PciProps, 3);
    private static readonly DevPropKey PciSubClass = new(PciProps, 4);
    private static readonly DevPropKey PciCurrentLinkWidth = new(PciProps, 10);
    private static readonly DevPropKey PciMaxLinkWidth = new(PciProps, 12);
    private static readonly DevPropKey DeviceDesc = new(DeviceProps, 2);
    private static readonly DevPropKey DeviceFriendlyName = new(DeviceProps, 14);
    private static readonly DevPropKey DeviceParent = new(new Guid("4340a6c5-93fa-4706-972c-7b648008a5a7"), 8);

    private const uint DigcfPresent = 0x2;
    private const uint DigcfAllClasses = 0x4;
    private const uint DigcfDeviceInterface = 0x10;
    private const uint DevPropTypeUInt32 = 0x7;
    private const uint DevPropTypeByte = 0x3;
    private const uint DevPropTypeString = 0x12;
    private const uint FileShareRead = 0x1;
    private const uint FileShareWrite = 0x2;
    private const uint OpenExisting = 3;
    private const uint IoctlUsbGetNodeInformation = 0x220408;
    private const uint IoctlUsbGetNodeConnectionInformationEx = 0x220448;
    private const uint IoctlUsbGetPortConnectorProperties = 0x220458;
    private const uint IoctlUsbGetDescriptorFromNodeConnection = 0x220410;
    private const uint IoctlUsbGetNodeConnectionInformationExV2 = 0x22045C;
    private const uint TbsTpmNotFound = 0x8028400F;
    private static readonly IntPtr InvalidHandle = new(-1);

    private static uint? UInt32Prop(IntPtr set, ref SpDevInfoData data, DevPropKey key)
    {
        var buffer = new byte[8];
        var k = key;
        if (!SetupDiGetDevicePropertyW(set, ref data, ref k, out var type, buffer, (uint)buffer.Length, out _, 0))
            return null;
        return type switch
        {
            DevPropTypeUInt32 => BitConverter.ToUInt32(buffer, 0),
            DevPropTypeByte => buffer[0],
            _ => null,
        };
    }

    private static string? StringProp(IntPtr set, ref SpDevInfoData data, DevPropKey key)
    {
        var buffer = new byte[1024];
        var k = key;
        if (!SetupDiGetDevicePropertyW(set, ref data, ref k, out var type, buffer, (uint)buffer.Length, out var size, 0)
            || type != DevPropTypeString)
            return null;
        var text = System.Text.Encoding.Unicode.GetString(buffer, 0, (int)Math.Min(size, (uint)buffer.Length)).TrimEnd('\0');
        return WmiMappings.Clean(text);
    }

    private static List<string> InterfacePaths(Guid interfaceGuid)
    {
        var paths = new List<string>();
        var guid = interfaceGuid;
        var set = SetupDiGetClassDevsW(ref guid, null, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (set == InvalidHandle)
            return paths;
        try
        {
            var iface = SpDeviceInterfaceData.Create();
            for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref iface); i++)
            {
                // SP_DEVICE_INTERFACE_DETAIL_DATA_W: cbSize (8 no x64, 6 no x86) e o caminho logo depois.
                var detail = Marshal.AllocHGlobal(2048);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetailW(set, ref iface, detail, 2048, out _, IntPtr.Zero)
                        && Marshal.PtrToStringUni(detail + 4) is { Length: > 0 } path)
                        paths.Add(path);
                }
                finally
                {
                    Marshal.FreeHGlobal(detail);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
        return paths;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevInfoData
    {
        public uint CbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;

        public static SpDevInfoData Create() => new() { CbSize = (uint)Marshal.SizeOf<SpDevInfoData>() };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public uint CbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;

        public static SpDeviceInterfaceData Create() => new() { CbSize = (uint)Marshal.SizeOf<SpDeviceInterfaceData>() };
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct DevPropKey(Guid fmtid, uint pid)
    {
        public readonly Guid Fmtid = fmtid;
        public readonly uint Pid = pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TpmDeviceInfo
    {
        public uint StructVersion;
        public uint TpmVersion;
        public uint TpmInterfaceType;
        public uint TpmImpRevision;
    }

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr hwndParent, uint flags);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr SetupDiGetClassDevsW(ref Guid classGuid, string? enumerator, IntPtr hwndParent, uint flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SpDevInfoData data);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiGetDevicePropertyW(IntPtr set, ref SpDevInfoData data, ref DevPropKey key, out uint type,
        [Out] byte[] buffer, uint bufferSize, out uint requiredSize, uint flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid interfaceGuid, uint index,
        ref SpDeviceInterfaceData data);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref SpDeviceInterfaceData data, IntPtr detail,
        uint detailSize, out uint requiredSize, IntPtr devInfo);

    [LibraryImport("setupapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiDestroyDeviceInfoList(IntPtr set);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share,
        IntPtr security, uint creation, uint flags, IntPtr template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle device, uint code, byte[] inBuffer, int inSize,
        [Out] byte[] outBuffer, int outSize, out int returned, IntPtr overlapped);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFirmwareType(out int firmwareType);

    [LibraryImport("tbs.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint Tbsi_GetDeviceInfo(uint size, ref TpmDeviceInfo info);
}
