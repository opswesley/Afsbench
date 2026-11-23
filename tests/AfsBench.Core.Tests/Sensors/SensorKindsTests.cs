using AfsBench.Core.Sensors;

namespace AfsBench.Core.Tests.Sensors;

public class SensorKindsTests
{
    [Fact]
    public void Of_Celsius_Temperatura() =>
        Assert.Equal(SensorDisplayKind.Temperatura, SensorKinds.Of("°C", "CPU Package"));

    [Theory]
    [InlineData("rpm")]
    [InlineData("RPM")]
    public void Of_Rpm_Ventoinha(string unit) =>
        Assert.Equal(SensorDisplayKind.Ventoinha, SensorKinds.Of(unit, "Fan #1"));

    [Theory]
    [InlineData("MHz", SensorDisplayKind.Clock)]
    [InlineData("GHz", SensorDisplayKind.Clock)]
    [InlineData("%", SensorDisplayKind.Uso)]
    [InlineData("GB", SensorDisplayKind.Uso)]
    [InlineData("W", SensorDisplayKind.Energia)]
    [InlineData("V", SensorDisplayKind.Tensao)]
    [InlineData("B/s", SensorDisplayKind.Uso)]
    [InlineData("", SensorDisplayKind.Uso)]
    public void Of_CadaUnidade(string unit, SensorDisplayKind esperado) =>
        Assert.Equal(esperado, SensorKinds.Of(unit, "Leitura"));

    [Fact]
    public void Of_PorcentagemDaVentoinha_Ventoinha() =>
        Assert.Equal(SensorDisplayKind.Ventoinha, SensorKinds.Of("%", "GPU Fan"));

    [Fact]
    public void Titulos_EmPortuguesSemCaixaAlta()
    {
        Assert.Equal(["Temperaturas", "Clocks", "Uso", "Energia", "Ventoinhas", "Tensões"],
            Enum.GetValues<SensorDisplayKind>().Select(SensorKinds.Title));
    }
}
