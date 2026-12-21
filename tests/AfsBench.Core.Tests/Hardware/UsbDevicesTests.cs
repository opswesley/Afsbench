using AfsBench.Core.Hardware;
using AfsBench.Core.Settings;

namespace AfsBench.Core.Tests.Hardware;

public class UsbDevicesTests
{
    private static UsbDeviceInfo D(string name, int vendor, int product, int cls = 0, int speed = 2, bool ss = false, bool capable = false, bool port = false) =>
        new(UsbDeviceNames.Key(vendor, product), name, UsbDeviceNames.Classify(name, null, vendor, cls, false), port, speed, ss, capable);

    // Os aparelhos do PC do Lucas (nomes que eles mesmos informam).
    private static readonly UsbDeviceInfo[] PcDoLucas =
    [
        D("USB Display", 0x12B7, 0x1001, speed: 1),                       // tela do water cooler
        D("Best USB Device", 0x7825, 0xA2A4, capable: true),             // HD externo
        D("Akko Keyboard", 0x3151, 0x502D),
        D("MYSTIC LIGHT", 0x1462, 0x7C95, speed: 1),                      // luzes da placa-mãe
        D("Wireless_Device", 0x0489, 0xE156),                             // Bluetooth da placa Wi-Fi
        D("2.4G Wireless Device", 0x1D57, 0xFA60, speed: 1),              // receptor do mouse
    ];

    [Fact]
    public void ReconheceOsInternosDoPcDoLucas_EContaSoOsTresDeFora()
    {
        Assert.Equal(UsbKind.Cooler, PcDoLucas[0].Kind);
        Assert.Equal(UsbKind.Lighting, PcDoLucas[3].Kind);
        Assert.Equal(UsbKind.Bluetooth, PcDoLucas[4].Kind);
        Assert.Equal(UsbKind.Input, PcDoLucas[5].Kind);
        // Teclado, mouse e o HD externo (que aguenta 3.0 mas está em 2.0).
        Assert.Equal(new UsbCount(0, 3, 1), UsbDeviceNames.Count(PcDoLucas));
    }

    [Fact]
    public void ReceptorSemFio_NaoViraBluetoothSoPeloNome()
    {
        // "2.4G Wireless Device" tem "wireless" no nome mas o fabricante não faz chip Bluetooth.
        Assert.Equal(UsbKind.Input, UsbDeviceNames.Classify("2.4G Wireless Device", null, 0x1D57, 0, false));
        Assert.Equal(UsbKind.Bluetooth, UsbDeviceNames.Classify("Wireless_Device", null, 0x0489, 0, false));
        Assert.Equal(UsbKind.Bluetooth, UsbDeviceNames.Classify("Qualquer", null, 0x1234, 0xE0, false));
    }

    [Fact]
    public void AMarcacaoDaPessoaVenceOPalpite()
    {
        var naoContar = new HashSet<string> { "3151:502d" };      // o teclado, por exemplo
        var contar = new HashSet<string> { "12b7:1001" };         // monitor USB de verdade
        var c = UsbDeviceNames.Count(PcDoLucas, naoContar, contar);
        Assert.Equal(new UsbCount(0, 3, 1), c); // saiu o teclado, entrou a tela
    }

    [Fact]
    public void PortaInterna_ContaComoInterna_ETelaSuperSpeedVaiParaUsb3()
    {
        var c = UsbDeviceNames.Count([D("Câmera", 0x04F2, 0xB5CE, port: true), D("HD 3.0", 0x1111, 0x2222, speed: 3, ss: true, capable: true)]);
        Assert.Equal(new UsbCount(1, 0, 0), c);
    }

    [Fact]
    public void ChavesDeUsbNasConfiguracoes_SoAceitamOFormatoCerto_SemRepetir()
    {
        var s = new AppSettings { UsbNotCounted = ["12B7:1001", "12b7:1001", "lixo", "1234:56789", "zzzz:0000"], UsbCounted = ["0489:e156"] }.Normalize();
        Assert.Equal(["12b7:1001"], s.UsbNotCounted);
        Assert.Equal(["0489:e156"], s.UsbCounted);
    }
}
