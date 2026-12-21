using System.Globalization;

namespace AfsBench.Core.Hardware;

/// <summary>Os aparelhos USB ligados e a contagem deles (só os de fora).</summary>
public sealed record UsbSnapshot(UsbCount Count, IReadOnlyList<UsbDeviceInfo> Devices);

public enum UsbKind { Other, Input, Storage, Bluetooth, Lighting, Cooler, Hub }

/// <summary>
/// Um aparelho USB ligado agora. <paramref name="Key"/> é "vvvv:pppp" (fabricante e produto), a chave que a pessoa usa para dizer
/// "não contar". <paramref name="InternalPort"/>: o firmware diz que a porta não é uma entrada de fora.
/// </summary>
public sealed record UsbDeviceInfo(string Key, string Name, UsbKind Kind, bool InternalPort, int Speed, bool SuperSpeedNow, bool SuperSpeedCapable)
{
    public bool SuperSpeed => Speed >= 3 || SuperSpeedNow;

    /// <summary>Parece peça de dentro do PC (luzes RGB, Bluetooth da placa Wi-Fi, bomba do water cooler, hub interno).</summary>
    public bool LooksInternal => InternalPort || Kind is UsbKind.Bluetooth or UsbKind.Lighting or UsbKind.Cooler or UsbKind.Hub;

    public string KindText => Kind switch
    {
        UsbKind.Bluetooth => "Bluetooth",
        UsbKind.Lighting => "luzes RGB",
        UsbKind.Cooler => "water cooler",
        UsbKind.Hub => "hub",
        UsbKind.Storage => "armazenamento",
        UsbKind.Input => "teclado, mouse ou controle",
        _ => "",
    };
}

/// <summary>Adivinha o que é um aparelho USB pelo nome que ele mesmo informa e pelo fabricante. Só um palpite: a pessoa pode corrigir.</summary>
public static class UsbDeviceNames
{
    private static readonly string[] Lighting = ["rgb", " led", "led ", "light", "aura", "mystic", "illumination", "argb", "lumi"];
    private static readonly string[] Cooler = ["pump", "cooler", "cooling", "aio", "liquid", "water", "kraken", "hydro", "icue", "commander", "capellix", "asetek", "galahad", "ryujin", "coolit", "h100", "h115", "h150", "lcd"];
    private static readonly string[] Input = ["keyboard", "teclado", "mouse", "gamepad", "controller", "joystick", "receiver", "receptor", "dongle", "wireless device"];
    private static readonly string[] Storage = ["storage", "armazenamento", "ssd", "hdd", "disk", "uas", "flash", "card reader", "mass"];

    /// <summary>Fabricantes de chips Bluetooth (os que vêm na placa Wi-Fi/Bluetooth M.2 do PC): Foxconn, Realtek, Intel, MediaTek, Qualcomm, Lite-On, Broadcom.</summary>
    private static readonly HashSet<int> BluetoothChips = [0x0489, 0x0BDA, 0x8087, 0x13D3, 0x0CF3, 0x04CA, 0x0A5C, 0x0E8D, 0x105B];

    public static string Key(int vendor, int product) => $"{vendor:x4}:{product:x4}";

    public static UsbKind Classify(string? product, string? manufacturer, int vendor, int deviceClass, bool isHub)
    {
        var text = ((manufacturer ?? "") + " " + (product ?? "")).ToLower(CultureInfo.InvariantCulture);
        if (isHub || text.Contains("hub", StringComparison.Ordinal))
            return UsbKind.Hub;
        // 0xE0 = controlador sem fio (Bluetooth); as placas Wi-Fi/Bluetooth são M.2 e ficam dentro do PC.
        if (deviceClass == 0xE0 || text.Contains("bluetooth", StringComparison.Ordinal)
            || (BluetoothChips.Contains(vendor) && (text.Contains("wireless", StringComparison.Ordinal) || text.Contains("bt", StringComparison.Ordinal))))
            return UsbKind.Bluetooth;
        if (deviceClass == 0x08 || Storage.Any(k => text.Contains(k, StringComparison.Ordinal)))
            return UsbKind.Storage;
        // "USB Display" é a telinha do water cooler (a bomba com tela); um monitor USB de verdade a pessoa marca como "contar".
        if (Cooler.Any(k => text.Contains(k, StringComparison.Ordinal)) || vendor is 0x2433 or 0x1E71 || text.Contains("usb display", StringComparison.Ordinal))
            return UsbKind.Cooler;
        if (Lighting.Any(k => text.Contains(k, StringComparison.Ordinal)) || vendor == 0x048D)
            return UsbKind.Lighting;
        if (Input.Any(k => text.Contains(k, StringComparison.Ordinal)))
            return UsbKind.Input;
        return UsbKind.Other;
    }

    /// <summary>Conta os aparelhos de fora, por velocidade. Quem a pessoa marcou "não contar" fica de fora; o que só parece interno também, a não ser que ela tenha marcado "contar".</summary>
    public static UsbCount Count(IEnumerable<UsbDeviceInfo> devices, IReadOnlySet<string>? notCounted = null, IReadOnlySet<string>? counted = null)
    {
        int usb3 = 0, usb2 = 0, slow = 0;
        foreach (var d in devices)
        {
            if (notCounted?.Contains(d.Key) == true)
                continue;
            if (d.LooksInternal && counted?.Contains(d.Key) != true)
                continue;
            if (d.SuperSpeed)
                usb3++;
            else
            {
                usb2++;
                if (d.SuperSpeedCapable)
                    slow++;
            }
        }
        return new UsbCount(usb3, usb2, slow);
    }
}
