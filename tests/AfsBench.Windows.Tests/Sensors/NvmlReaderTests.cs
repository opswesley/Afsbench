using AfsBench.Windows.Sensors;

namespace AfsBench.Windows.Tests.Sensors;

public class NvmlReaderTests
{
    [Fact]
    public void TryOpen_NeverThrows_AndAnswersWhenAvailable()
    {
        using var nvml = NvmlReader.TryOpen();
        // Na máquina do Lucas (RTX 5060) abre; em PC sem NVIDIA fica null. Nos dois casos não pode lançar.
        if (nvml is not null)
            Assert.NotNull(nvml.ThermalThrottle());
    }
}

[Trait("Category", "Hardware")]
public class NvmlReaderHardwareTests
{
    [Fact]
    public void Opens_WhenTheNvidiaDriverIsInstalled()
    {
        if (!File.Exists(Path.Combine(Environment.SystemDirectory, "nvml.dll")))
            return;
        using var nvml = NvmlReader.TryOpen();
        Assert.NotNull(nvml);
        Assert.NotNull(nvml!.ThermalThrottle());
    }
}
