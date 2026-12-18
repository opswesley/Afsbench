using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Testing;

/// <summary>Clock da CPU na página inicial: Intel e AMD (Ryzen) dão nomes diferentes aos sensores.</summary>
public class CpuClockPickerTests
{
    private static SensorReading Clock(string name, double? v, string type = "CPU") =>
        ThermalLimitsTests.R("/c/" + name, type, SensorKind.Clock, name, v, "MHz");

    [Fact]
    public void Intel_CpuCoreN() =>
        Assert.Equal(4200, SensorPicker.CpuClock(ThermalLimitsTests.Snap(Clock("CPU Core #1", 4200), Clock("CPU Core #2", 3900))));

    [Fact]
    public void Ryzen_CoreN_EEfetivo_PegaOMaior() =>
        Assert.Equal(4650, SensorPicker.CpuClock(ThermalLimitsTests.Snap(
            Clock("Core #1", 4500), Clock("Core #2", 4650), Clock("Core #1 (Effective)", 4400), Clock("Bus Speed", 100))));

    [Fact]
    public void Ryzen_SoMediaEfetiva() =>
        Assert.Equal(4300, SensorPicker.CpuClock(ThermalLimitsTests.Snap(Clock("Cores (Average Effective)", 4300), Clock("Bus Speed", 100))));

    [Fact]
    public void NomeDesconhecido_UsaOutroClockDaCpu_MasNaoOBarramento() =>
        Assert.Equal(3800, SensorPicker.CpuClock(ThermalLimitsTests.Snap(Clock("Qualquer coisa", 3800), Clock("Bus Speed", 100))));

    [Fact]
    public void SoBarramentoOuGpu_SemLeitura()
    {
        Assert.Null(SensorPicker.CpuClock(ThermalLimitsTests.Snap(Clock("Bus Speed", 100))));
        Assert.Null(SensorPicker.CpuClock(ThermalLimitsTests.Snap(Clock("GPU Core", 2500, "GPU"))));
    }
}
