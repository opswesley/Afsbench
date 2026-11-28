using System.Diagnostics;
using AfsBench.Core.Sensors;
using AfsBench.Windows.Sensors;
using LibreHardwareMonitor.Hardware;

namespace AfsBench.Windows.Tests.Sensors;

public class LhmMappingTests
{
    [Theory]
    [InlineData(SensorType.Temperature, SensorKind.Temperature)]
    [InlineData(SensorType.Load, SensorKind.Load)]
    [InlineData(SensorType.Clock, SensorKind.Clock)]
    [InlineData(SensorType.Power, SensorKind.Power)]
    [InlineData(SensorType.Voltage, SensorKind.Voltage)]
    [InlineData(SensorType.Fan, SensorKind.Fan)]
    public void Map_SensorType(SensorType t, SensorKind k) => Assert.Equal(k, LhmMapping.Map(t));

    [Theory]
    [InlineData(HardwareType.GpuNvidia, "GPU")]
    [InlineData(HardwareType.GpuAmd, "GPU")]
    [InlineData(HardwareType.GpuIntel, "GPU")]
    [InlineData(HardwareType.Cpu, "CPU")]
    [InlineData(HardwareType.Memory, "Memória")]
    [InlineData(HardwareType.Motherboard, "Placa-mãe")]
    [InlineData(HardwareType.SuperIO, "Placa-mãe")]
    [InlineData(HardwareType.Storage, "Disco")]
    public void ComponentType_Maps(HardwareType t, string expected) => Assert.Equal(expected, LhmMapping.ComponentType(t));

    [Fact] public void Unit_Temperature() => Assert.Equal("°C", LhmMapping.Unit(SensorType.Temperature));
    [Fact] public void Unit_Load() => Assert.Equal("%", LhmMapping.Unit(SensorType.Load));
    [Fact] public void Value_NaN_IsNull() => Assert.Null(LhmMapping.Value(float.NaN));
    [Fact] public void Value_Null_IsNull() => Assert.Null(LhmMapping.Value(null));
}

[Trait("Category", "Hardware")]
public class LhmSensorProviderHardwareTests(ITestOutputHelper output)
{
    [Fact]
    public void Poll_ReadsGpuTemperature()
    {
        using var p = new LhmSensorProvider();
        var readings = p.Poll();
        foreach (var r in readings.Where(r => r.ComponentType == "GPU")) output.WriteLine(r.ToString());
        Assert.Contains(readings, x => x.ComponentType == "GPU" && x.Kind == SensorKind.Temperature && x.Value is > 15 and < 110);
    }

    [Fact]
    public void Poll_ReadsCpuTemperature_WhenElevatedWithDriver()
    {
        Assert.SkipUnless(AdminStatus.IsElevated(), "precisa de administrador");
        Assert.SkipUnless(LhmSensorProvider.IsPawnIoInstalled(), "driver PawnIO não instalado");
        using var p = new LhmSensorProvider();
        Assert.Contains(p.Poll(), x => x.ComponentType == "CPU" && x.Kind == SensorKind.Temperature && x.Value is > 15 and < 110);
    }

    // O que pesa na máquina é tempo de CPU; a espera pelo driver da GPU (~80 ms) roda fora da interface e não custa CPU.
    [Fact]
    public void Poll_IsCheapOnCpu()
    {
        using var p = new LhmSensorProvider();
        p.Poll();
        var process = Process.GetCurrentProcess();
        var cpuBefore = process.TotalProcessorTime;
        var sw = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++) p.Poll();
        process.Refresh();
        var cpuPerPoll = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds / 10;
        // Meta do projeto: < 1% da CPU monitorando a 1 leitura por segundo.
        var cpuShare = cpuPerPoll / (1000.0 * Environment.ProcessorCount);
        output.WriteLine($"{sw.ElapsedMilliseconds / 10} ms por leitura (relógio), {cpuPerPoll:F1} ms de CPU = {cpuShare:P2} da CPU");
        Assert.True(cpuShare < 0.01);
        Assert.True(sw.ElapsedMilliseconds / 10 < 1000); // relógio: folga para PC ocupado (o que pesa é a CPU, conferida acima)
    }
}
