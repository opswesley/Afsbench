using AfsBench.Windows.Devices;

namespace AfsBench.Windows.Tests.Devices;

public class DeviceWatcherTests
{
    [Fact]
    public void Best_SkipsGenericWindowsNames() =>
        Assert.Equal("Controle Xbox", DeviceWatcher.Best(["Dispositivo USB Composto", "Dispositivo de Entrada USB", "Controle Xbox"]));

    [Fact]
    public void Best_OnlyGeneric_UsesTheFirst() =>
        Assert.Equal("Dispositivo USB Composto", DeviceWatcher.Best(["Dispositivo USB Composto", "Hub USB Genérico"]));

    [Fact]
    public void Best_Nothing_IsNull() => Assert.Null(DeviceWatcher.Best([]));
}
