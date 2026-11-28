using System.Management;
using System.Runtime.InteropServices;
using AfsBench.Core.Hardware;

namespace AfsBench.Windows.Inventory;

/// <summary>
/// Monitores ativos: resolução e Hz pelo user32 (o que o Windows está usando de fato),
/// fabricante/modelo/serial pelo EDID exposto em root\wmi:WmiMonitorID.
/// </summary>
public sealed partial class DisplayCollector
{
    private const int EnumCurrentSettings = -1;
    private const int EnumRegistrySettings = -2;
    private const uint AttachedToDesktop = 0x1;
    private const uint GetDeviceInterfaceName = 0x1;

    public IReadOnlyList<MonitorInfo> Collect()
    {
        var edids = ReadEdids();
        var result = new List<MonitorInfo>();

        for (uint i = 0; ; i++)
        {
            var adapter = DisplayDevice.Create();
            if (!EnumDisplayDevicesW(null, i, ref adapter, 0))
                break;
            if ((adapter.StateFlags & AttachedToDesktop) == 0)
                continue;

            var adapterName = adapter.GetDeviceName();
            var current = DevMode.Create();
            if (!EnumDisplaySettingsW(adapterName, EnumCurrentSettings, ref current))
                continue;

            var maxHz = MaxRefreshAt(adapterName, current.dmPelsWidth, current.dmPelsHeight, current.dmDisplayFrequency);
            var monitor = DisplayDevice.Create();
            var edid = EnumDisplayDevicesW(adapterName, 0, ref monitor, GetDeviceInterfaceName)
                ? FindEdid(edids, monitor.GetDeviceId())
                : null;

            result.Add(new MonitorInfo(
                edid?.Manufacturer, edid?.Model, edid?.Serial,
                (int)current.dmPelsWidth, (int)current.dmPelsHeight,
                (int)current.dmDisplayFrequency, (int)maxHz,
                WmiMappings.Clean(adapter.GetDeviceString())));
        }

        return result;
    }

    /// <summary>
    /// Telas ligadas na área de trabalho: nome do dispositivo ("\\.\DISPLAY1"), a placa que liga a tela e o começo da instância WMI
    /// ("DISPLAY\AOC2402\5&amp;abc&amp;0&amp;UID4353") para casar com as classes de root\wmi.
    /// </summary>
    internal static IReadOnlyList<(string DeviceName, string InstancePrefix, string? AdapterName)> ActiveScreens()
    {
        var list = new List<(string, string, string?)>();
        for (uint i = 0; ; i++)
        {
            var adapter = DisplayDevice.Create();
            if (!EnumDisplayDevicesW(null, i, ref adapter, 0))
                break;
            if ((adapter.StateFlags & AttachedToDesktop) == 0)
                continue;
            var name = adapter.GetDeviceName();
            var monitor = DisplayDevice.Create();
            if (EnumDisplayDevicesW(name, 0, ref monitor, GetDeviceInterfaceName))
                list.Add((name, InstancePrefix(monitor.GetDeviceId()), WmiMappings.Clean(adapter.GetDeviceString())));
        }
        return list;
    }

    private static string InstancePrefix(string interfaceName)
    {
        var path = interfaceName.StartsWith(@"\\?\", StringComparison.Ordinal) ? interfaceName[4..] : interfaceName;
        var guidStart = path.IndexOf("#{", StringComparison.Ordinal);
        if (guidStart >= 0)
            path = path[..guidStart];
        return path.Replace('#', '\\');
    }

    private static uint MaxRefreshAt(string adapterName, uint width, uint height, uint currentHz)
    {
        var max = currentHz;
        for (var mode = 0; ; mode++)
        {
            var dm = DevMode.Create();
            if (!EnumDisplaySettingsW(adapterName, mode, ref dm))
                break;
            if (dm.dmPelsWidth == width && dm.dmPelsHeight == height && dm.dmDisplayFrequency > max)
                max = dm.dmDisplayFrequency;
        }
        return max;
    }

    private sealed record Edid(string InstanceName, string? Manufacturer, string? Model, string? Serial);

    private static List<Edid> ReadEdids()
    {
        var list = new List<Edid>();
        try
        {
            using var searcher = AfsBench.Windows.Wmi.Searcher(@"root\wmi", "SELECT * FROM WmiMonitorID");
            foreach (var mo in searcher.Get().Cast<ManagementObject>())
            {
                using (mo)
                {
                    list.Add(new Edid(
                        (string)mo["InstanceName"],
                        WmiMappings.Clean(DecodeUShorts(mo["ManufacturerName"])),
                        WmiMappings.Clean(DecodeUShorts(mo["UserFriendlyName"])),
                        WmiMappings.Clean(DecodeUShorts(mo["SerialNumberID"]))));
                }
            }
        }
        catch (ManagementException)
        {
            // Sem EDID (alguns adaptadores/KVMs não repassam): monitor aparece sem fabricante/modelo.
        }
        return list;
    }

    // Interface "\\?\DISPLAY#AOC2402#5&abc&0&UID4353#{guid}" ↔ instância WMI "DISPLAY\AOC2402\5&abc&0&UID4353_0".
    private static Edid? FindEdid(List<Edid> edids, string interfaceName)
    {
        var instancePrefix = InstancePrefix(interfaceName);
        return edids.FirstOrDefault(e => e.InstanceName.StartsWith(instancePrefix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Maior Hz que o monitor (nome de dispositivo tipo "\\.\DISPLAY1") aceita na resolução da área de trabalho,
    /// ou null se o Windows não informar. Usa a configuração salva, não a de agora: um jogo em tela cheia
    /// exclusiva pode ter trocado a resolução.
    /// </summary>
    internal static int? MaxRefreshHz(string deviceName)
    {
        var dm = DevMode.Create();
        if (!EnumDisplaySettingsW(deviceName, EnumRegistrySettings, ref dm) && !EnumDisplaySettingsW(deviceName, EnumCurrentSettings, ref dm))
            return null;
        return (int)MaxRefreshAt(deviceName, dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency);
    }

    internal static int? CurrentRefreshHz(string deviceName)
    {
        var dm = DevMode.Create();
        return EnumDisplaySettingsW(deviceName, EnumCurrentSettings, ref dm) && dm.dmDisplayFrequency > 1
            ? (int)dm.dmDisplayFrequency
            : null;
    }

    /// <summary>Hz escolhido para a área de trabalho no Windows (o jogo em tela cheia exclusiva pode usar outro).</summary>
    internal static int? DesktopRefreshHz(string deviceName)
    {
        var dm = DevMode.Create();
        return EnumDisplaySettingsW(deviceName, EnumRegistrySettings, ref dm) && dm.dmDisplayFrequency > 1
            ? (int)dm.dmDisplayFrequency
            : CurrentRefreshHz(deviceName);
    }

    private static string? DecodeUShorts(object? value) =>
        value is ushort[] chars ? new string(chars.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()) : null;

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumDisplayDevicesW(string? lpDevice, uint iDevNum, ref DisplayDevice lpDisplayDevice, uint dwFlags);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumDisplaySettingsW(string lpszDeviceName, int iModeNum, ref DevMode lpDevMode);

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct DisplayDevice
    {
        public uint cb;
        public fixed char DeviceName[32];
        public fixed char DeviceString[128];
        public uint StateFlags;
        public fixed char DeviceID[128];
        public fixed char DeviceKey[128];

        public static DisplayDevice Create() => new() { cb = (uint)sizeof(DisplayDevice) };

        public string GetDeviceName() { fixed (char* p = DeviceName) return new string(p); }
        public string GetDeviceString() { fixed (char* p = DeviceString) return new string(p); }
        public string GetDeviceId() { fixed (char* p = DeviceID) return new string(p); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct DevMode
    {
        public fixed char dmDeviceName[32];
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        public fixed char dmFormName[32];
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;

        public static DevMode Create() => new() { dmSize = (ushort)sizeof(DevMode) };
    }
}
