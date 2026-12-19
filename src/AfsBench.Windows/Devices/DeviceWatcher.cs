// Ideia de ResetExplode (MIT): aviso de dispositivo conectado (MainWindow.xaml.cs, OnDeviceChange + ToastWindow).
// Aqui pelo WMI (eventos do Windows), sem depender de uma janela: unidades e dispositivos USB.
using System.Management;
using AfsBench.Core.Formatting;

namespace AfsBench.Windows.Devices;

/// <summary>Um aviso para mostrar: o que entrou ou saiu.</summary>
public sealed record DeviceNotice(string Title, string Text, bool Arrived);

/// <summary>
/// Avisa quando conecta ou desconecta pendrive, HD externo ou qualquer dispositivo USB (mouse, controle, Arduino...).
/// Unidades pelo Win32_VolumeChangeEvent; USB comparando a lista de dispositivos antes e depois de cada mudança
/// (com 1,5 s de espera, porque um dispositivo aparece em vários pedaços). Nomes genéricos do Windows ficam de lado
/// quando há um nome melhor. <see cref="Notice"/> chega fora da thread da interface.
/// </summary>
public sealed class DeviceWatcher : IDisposable
{
    private static readonly string[] Generic =
    [
        "Dispositivo USB Composto", "USB Composite Device", "Hub USB Genérico", "Generic USB Hub", "USB Root Hub", "Hub raiz USB",
        "Dispositivo de Entrada USB", "USB Input Device", "Dispositivo de Armazenamento em Massa USB", "USB Mass Storage Device",
        "Dispositivo de interface humana", "HID-compliant", "Dispositivo HID",
    ];

    private ManagementEventWatcher? volumes, devices;
    private Dictionary<string, string> present = [];
    private Timer? debounce;
    private DateTime lastVolume = DateTime.MinValue;
    private readonly object gate = new();
    private bool disposed;

    public event Action<DeviceNotice>? Notice;

    public void Start()
    {
        present = UsbDevices();
        volumes = new ManagementEventWatcher(new WqlEventQuery("SELECT * FROM Win32_VolumeChangeEvent WHERE EventType = 2 OR EventType = 3"));
        volumes.EventArrived += (_, e) => OnVolume(e.NewEvent);
        volumes.Start();
        devices = new ManagementEventWatcher(new WqlEventQuery("SELECT * FROM Win32_DeviceChangeEvent WHERE EventType = 2 OR EventType = 3"));
        devices.EventArrived += (_, _) =>
        {
            lock (gate)
            {
                if (disposed)
                    return;
                debounce?.Dispose();
                debounce = new Timer(_ => CompareUsb(), null, 1500, Timeout.Infinite);
            }
        };
        devices.Start();
    }

    private void OnVolume(ManagementBaseObject e)
    {
        try
        {
            var drive = e["DriveName"] as string ?? "";
            var arrived = Convert.ToInt32(e["EventType"]) == 2;
            lastVolume = DateTime.UtcNow;
            if (!arrived)
            {
                Notice?.Invoke(new DeviceNotice("Unidade removida", $"{drive} foi desconectada.", false));
                return;
            }
            var info = new DriveInfo(drive);
            var label = info.IsReady && !string.IsNullOrWhiteSpace(info.VolumeLabel) ? info.VolumeLabel : info.DriveType == DriveType.Removable ? "Pendrive" : "Disco";
            var size = info.IsReady ? $" · {Units.FormatBytes(info.TotalSize)}, {Units.FormatBytes(info.AvailableFreeSpace)} livres" : "";
            Notice?.Invoke(new DeviceNotice("Unidade conectada", $"{label} ({drive}){size}", true));
        }
        // Roda numa thread do WMI: qualquer erro aqui derrubaria o programa inteiro, então o aviso só é pulado.
        catch (Exception) { }
    }

    private void CompareUsb()
    {
        lock (compareGate)
            CompareUsbLocked();
    }

    private readonly object compareGate = new();

    private void CompareUsbLocked()
    {
        try
        {
            var now = UsbDevices();
            var added = now.Where(kv => !present.ContainsKey(kv.Key)).Select(kv => kv.Value).ToList();
            var removed = present.Where(kv => !now.ContainsKey(kv.Key)).Select(kv => kv.Value).ToList();
            present = now;
            // Pendrive e HD externo já ganharam o aviso da unidade: não repete com "armazenamento USB".
            if (DateTime.UtcNow - lastVolume < TimeSpan.FromSeconds(4))
                return;
            if (Best(added) is { } a)
                Notice?.Invoke(new DeviceNotice("Dispositivo USB conectado", a, true));
            else if (Best(removed) is { } r)
                Notice?.Invoke(new DeviceNotice("Dispositivo USB removido", r, false));
        }
        // Roda no timer, fora da interface: erro do WMI, do COM ou de um dispositivo saindo no meio da leitura só pula este aviso.
        catch (Exception) { }
    }

    /// <summary>O nome mais útil de um grupo: o primeiro que não é genérico; senão o primeiro mesmo.</summary>
    public static string? Best(IReadOnlyList<string> names) =>
        names.FirstOrDefault(n => !Generic.Any(g => n.Contains(g, StringComparison.OrdinalIgnoreCase))) ?? names.FirstOrDefault();

    private static Dictionary<string, string> UsbDevices()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var searcher = AfsBench.Windows.Wmi.Searcher("SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'USB%' OR PNPDeviceID LIKE 'HID%'");
        foreach (var o in searcher.Get())
        {
            using (o)
            {
                if (o["PNPDeviceID"] is string id && o["Name"] is string name && !string.IsNullOrWhiteSpace(name))
                    map[id] = name;
            }
        }
        return map;
    }

    public void Dispose()
    {
        try { volumes?.Stop(); devices?.Stop(); }
        catch (ManagementException) { }
        volumes?.Dispose();
        devices?.Dispose();
        lock (gate)
        {
            disposed = true;
            debounce?.Dispose();
        }
    }
}
