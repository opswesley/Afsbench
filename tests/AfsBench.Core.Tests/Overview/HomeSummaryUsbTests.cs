using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;

namespace AfsBench.Core.Tests.Overview;

public class HomeSummaryUsbTests
{
    private static UsbDeviceInfo D(string name, UsbKind kind, int speed = 2, bool capable = false) =>
        new(name.ToLowerInvariant(), name, kind, false, speed, false, capable);

    [Fact]
    public void PcDoLucas_TresDeForaEntramNasPortas_ETresInternosAparecemSeparados()
    {
        UsbDeviceInfo[] devices =
        [
            D("USB Display", UsbKind.Cooler, 1), D("Best USB Device", UsbKind.Other, capable: true), D("Akko Keyboard", UsbKind.Input),
            D("MYSTIC LIGHT", UsbKind.Lighting, 1), D("Wireless_Device", UsbKind.Bluetooth), D("2.4G Wireless Device", UsbKind.Input, 1),
        ];
        var layout = new MachineLayout { UsbSpeedKnown = true, UsbDevices = devices, Usb3InUse = 0, Usb2InUse = 3, Usb2CapableOf3 = 1 };
        var rows = HomeSummary.ConnectedNow(layout);

        var usb2 = rows.Single(r => r.Kind == "usb2");
        Assert.Contains("Best USB Device", usb2.Tip);
        Assert.Contains("Akko Keyboard", usb2.Tip);
        Assert.DoesNotContain("MYSTIC LIGHT", usb2.Tip);

        var inside = rows.Single(r => r.Kind == "usbint");
        Assert.Equal("Internos da placa", inside.Name);
        Assert.Equal("3", inside.Value);
        Assert.Contains("MYSTIC LIGHT (luzes RGB)", inside.Tip);
        Assert.Contains("Wireless_Device (Bluetooth)", inside.Tip);
        Assert.Contains("USB Display (water cooler)", inside.Tip);
    }

    [Fact]
    public void SemAparelhosInternos_NaoApareceALinhaExtra() =>
        Assert.DoesNotContain(HomeSummary.ConnectedNow(new MachineLayout { UsbSpeedKnown = true }), r => r.Kind == "usbint");
}
