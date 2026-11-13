using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using static AfsBench.Core.Tests.Testing.ThermalLimitsTests;

namespace AfsBench.Core.Tests.Testing;

public sealed class CpuPowerCheckTests
{
    private static SensorSnapshot Reading(double load, double power, double? tdp = 135)
    {
        var list = new List<SensorReading>
        {
            R("c", "CPU", SensorKind.Load, "CPU Total", load),
            R("c", "CPU", SensorKind.Power, "CPU Package", power),
        };
        if (tdp is { } t)
            list.Add(R("c", "CPU", SensorKind.Power, SensorPicker.CpuTdpName, t));
        return Snap([.. list]);
    }

    [Theory]
    [InlineData(100.0, 16.6, 135.0, true)]   // Xeon E5-2667 v4 com BIOS modificada
    [InlineData(100.0, 95.0, 135.0, false)]    // leitura normal
    [InlineData(50.0, 16.6, 135.0, false)]   // carga baixa: consumo baixo é normal
    [InlineData(100.0, 16.6, null, false)] // sem TDP não dá para julgar
    [InlineData(100.0, 5.0, 6.0, false)]       // processador de 6 W gastando 5 W
    public void IsImplausible(double load, double power, double? tdp, bool expected) =>
        Assert.Equal(expected, CpuPowerCheck.IsImplausible(power, load, tdp));

    [Fact]
    public void NeedsThreeReadingsInARow_ThenStaysUnreliable()
    {
        var check = new CpuPowerCheck();
        Assert.False(check.Observe(Reading(100, 16)));
        Assert.False(check.Observe(Reading(100, 16)));
        Assert.False(check.Observe(Reading(100, 100))); // leitura boa zera a contagem
        Assert.False(check.Observe(Reading(100, 16)));
        Assert.False(check.Observe(Reading(100, 16)));
        Assert.True(check.Observe(Reading(100, 16)));
        Assert.True(check.Observe(Reading(5, 1)));      // parado também continua não confiável
    }

    [Fact]
    public void PackagePicker_IgnoresTdp() => Assert.Equal(16, SensorPicker.CpuPower(Reading(100, 16, 135)));
}
