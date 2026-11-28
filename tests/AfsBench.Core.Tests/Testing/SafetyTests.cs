using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Testing;

public class ThermalLimitsTests
{
    [Fact] public void Cpu_FromTjMax_MinusMargin() => Assert.Equal(87, ThermalLimits.CpuLimit(tjMax: 102, userLimit: null));
    [Fact] public void Cpu_UnknownTjMax_Fallback() => Assert.Equal(85, ThermalLimits.CpuLimit(null, null));
    [Fact] public void Cpu_UserCanLower() => Assert.Equal(75, ThermalLimits.CpuLimit(102, 75));
    [Fact] public void Cpu_UserCannotRaise() => Assert.Equal(87, ThermalLimits.CpuLimit(102, 100));
    [Fact] public void Cpu_NeverBelowFloor() => Assert.Equal(50, ThermalLimits.CpuLimit(102, 20));
    [Fact] public void Gpu_Default() => Assert.Equal(83, ThermalLimits.GpuLimit(null));
    [Fact] public void Gpu_UserCannotRaise() => Assert.Equal(83, ThermalLimits.GpuLimit(95));
    [Fact] public void Gpu_UserCanLower() => Assert.Equal(70, ThermalLimits.GpuLimit(70));

    [Fact]
    public void DetectTjMax_FromCoreAndDistance()
    {
        var s = Snap(
            R("/intelcpu/0/temperature/0", "CPU", SensorKind.Temperature, "CPU Core #1", 30),
            R("/intelcpu/0/temperature/9", "CPU", SensorKind.Temperature, "CPU Core #1 Distance to TjMax", 72));
        Assert.Equal(102, ThermalLimits.DetectCpuTjMax(s));
    }

    [Fact]
    public void DetectTjMax_NotAvailable_IsNull() =>
        Assert.Null(ThermalLimits.DetectCpuTjMax(Snap(R("a", "CPU", SensorKind.Temperature, "Core (Tctl/Tdie)", 50))));

    internal static SensorReading R(string id, string type, SensorKind kind, string name, double? value, string unit = "") =>
        new(id, "/" + type, type + " teste", type, kind, name, value, unit);

    internal static SensorSnapshot Snap(params SensorReading[] r) => new(DateTimeOffset.Now, r);
}

public class SensorPickerTests
{
    private static SensorReading R(string type, SensorKind kind, string name, double? v) =>
        ThermalLimitsTests.R(type + name, type, kind, name, v);

    [Fact]
    public void CpuTemp_IsHottestCoreOrPackage_IgnoringDistance()
    {
        var s = ThermalLimitsTests.Snap(
            R("CPU", SensorKind.Temperature, "CPU Core #1", 60),
            R("CPU", SensorKind.Temperature, "CPU Package", 66),
            R("CPU", SensorKind.Temperature, "CPU Core #1 Distance to TjMax", 42));
        Assert.Equal(66, SensorPicker.CpuTemp(s));
    }

    [Fact]
    public void CpuTemp_AllNull_IsNull() =>
        Assert.Null(SensorPicker.CpuTemp(ThermalLimitsTests.Snap(R("CPU", SensorKind.Temperature, "CPU Package", null))));

    // A memória da GPU (GDDR6) trabalha bem mais quente que o núcleo; o guarda olha o núcleo.
    [Fact]
    public void GpuTemp_UsesCoreNotMemoryJunction()
    {
        var s = ThermalLimitsTests.Snap(
            R("GPU", SensorKind.Temperature, "GPU Core", 70),
            R("GPU", SensorKind.Temperature, "GPU Memory Junction", 90));
        Assert.Equal(70, SensorPicker.GpuTemp(s));
    }
}

public class SafetyGuardTests
{
    private static readonly GuardLimits Limits = new(CpuC: 85, GpuC: 83);
    private static GuardReadings Read(double? cpu = 60, double? gpu = 60, long memErrors = 0, int hwErrors = 0, bool gpuClosed = false) =>
        new(cpu, gpu, memErrors, hwErrors, gpuClosed);

    private static SafetyGuard Guard(bool cpu = true, bool ram = false, bool gpu = false) => new(new TestLoads(cpu, ram, gpu), Limits);

    [Fact] public void Normal_IsOk() => Assert.Equal(GuardLevel.Ok, Guard().Evaluate(Read()).Level);

    [Fact]
    public void CpuAtLimit_Stops()
    {
        var d = Guard().Evaluate(Read(cpu: 85));
        Assert.Equal(GuardLevel.Stop, d.Level);
        Assert.Equal("CPU chegou a 85 °C (limite 85 °C).", d.Message);
    }

    [Fact]
    public void NearLimit_Warns()
    {
        var d = Guard().Evaluate(Read(cpu: 81));
        Assert.Equal(GuardLevel.Warning, d.Level);
        Assert.Equal("CPU perto do limite: 81 °C de 85 °C.", d.Message);
    }

    [Fact] public void GpuAtLimit_StopsOnlyWhenGpuUnderTest() => Assert.Equal(GuardLevel.Ok, Guard(cpu: true).Evaluate(Read(gpu: 90)).Level);
    [Fact] public void GpuAtLimit_Stops() => Assert.Equal(GuardLevel.Stop, Guard(cpu: false, gpu: true).Evaluate(Read(gpu: 83)).Level);

    // A falha do ResetExplode: sem leitura ele continuava. Aqui, 2 leituras seguidas sem temperatura param.
    [Fact]
    public void MissingCpuTemp_TwiceInARow_Stops()
    {
        var g = Guard();
        Assert.Equal(GuardLevel.Warning, g.Evaluate(Read(cpu: null)).Level);
        var d = g.Evaluate(Read(cpu: null));
        Assert.Equal(GuardLevel.Stop, d.Level);
        Assert.Equal("Sem leitura de temperatura da CPU. Teste parado por segurança.", d.Message);
    }

    [Fact]
    public void MissingTemp_ThenBack_ResetsCount()
    {
        var g = Guard();
        g.Evaluate(Read(cpu: null));
        g.Evaluate(Read(cpu: 60));
        Assert.NotEqual(GuardLevel.Stop, g.Evaluate(Read(cpu: null)).Level);
    }

    [Fact]
    public void MissingGpuTemp_Stops()
    {
        var g = Guard(cpu: false, gpu: true);
        g.Evaluate(Read(gpu: null));
        Assert.Equal(GuardLevel.Stop, g.Evaluate(Read(gpu: null)).Level);
    }

    // Teste só de RAM também esquenta a CPU (controlador de memória fica nela).
    [Fact] public void RamOnly_WatchesCpuTemp() => Assert.Equal(GuardLevel.Stop, Guard(cpu: false, ram: true).Evaluate(Read(cpu: 90)).Level);

    [Fact]
    public void MemoryErrors_Stop()
    {
        var d = Guard(ram: true).Evaluate(Read(memErrors: 3));
        Assert.Equal(GuardLevel.Stop, d.Level);
        Assert.Equal("3 erros de memória detectados.", d.Message);
    }

    [Fact]
    public void HardwareErrors_Stop() =>
        Assert.Equal("O Windows registrou 1 erro de hardware durante o teste.", Guard().Evaluate(Read(hwErrors: 1)).Message);

    [Fact] public void GpuWindowClosed_Stops() => Assert.Equal(GuardLevel.Stop, Guard(gpu: true).Evaluate(Read(gpuClosed: true)).Level);

    // Sensor com defeito (NaN, 0, 255): antes NaN nunca passava do limite e o teste seguia sem proteção.
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(0.0)]
    [InlineData(-128.0)]
    [InlineData(255.0)]
    public void AbsurdReading_CountsAsMissing_AndStopsOnSecond(double absurd)
    {
        var g = Guard();
        Assert.Equal(GuardLevel.Warning, g.Evaluate(Read(cpu: absurd)).Level);
        Assert.Equal(GuardLevel.Stop, g.Evaluate(Read(cpu: absurd)).Level);
    }

    // Um núcleo com defeito não esconde a leitura boa dos outros.
    [Fact]
    public void OneBrokenCore_DoesNotHideTheOthers()
    {
        var s = ThermalLimitsTests.Snap(
            ThermalLimitsTests.R("a", "CPU", SensorKind.Temperature, "CPU Core #1", double.NaN),
            ThermalLimitsTests.R("b", "CPU", SensorKind.Temperature, "CPU Core #2", 255),
            ThermalLimitsTests.R("c", "CPU", SensorKind.Temperature, "CPU Core #3", 78));
        Assert.Equal(78, SensorPicker.CpuTemp(s));
    }
}
