using AfsBench.Core.Sensors;
using LibreHardwareMonitor.Hardware;

namespace AfsBench.Windows.Sensors;

/// <summary>Tradução dos tipos do LibreHardwareMonitor para o modelo do AfsBench.</summary>
public static class LhmMapping
{
    public static SensorKind Map(SensorType type) => type switch
    {
        SensorType.Temperature => SensorKind.Temperature,
        SensorType.Load => SensorKind.Load,
        SensorType.Clock => SensorKind.Clock,
        SensorType.Power => SensorKind.Power,
        SensorType.Voltage => SensorKind.Voltage,
        SensorType.Fan => SensorKind.Fan,
        SensorType.Data => SensorKind.Data,
        SensorType.SmallData => SensorKind.SmallData,
        SensorType.Throughput => SensorKind.Throughput,
        _ => SensorKind.Other,
    };

    public static string ComponentType(HardwareType type) => type switch
    {
        HardwareType.Cpu => "CPU",
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => "GPU",
        HardwareType.Memory => "Memória",
        HardwareType.Motherboard or HardwareType.SuperIO or HardwareType.EmbeddedController => "Placa-mãe",
        HardwareType.Storage => "Disco",
        HardwareType.Network => "Rede",
        _ => "Outros",
    };

    public static string Unit(SensorType type) => type switch
    {
        SensorType.Temperature => "°C",
        SensorType.Load or SensorType.Control or SensorType.Level or SensorType.Humidity => "%",
        SensorType.Clock => "MHz",
        SensorType.Power => "W",
        SensorType.Voltage => "V",
        SensorType.Current => "A",
        SensorType.Fan => "RPM",
        SensorType.Data => "GB",
        SensorType.SmallData => "MB",
        SensorType.Throughput => "B/s",
        SensorType.Frequency => "Hz",
        SensorType.Energy => "mWh",
        SensorType.Noise => "dBA",
        SensorType.Flow => "L/h",
        SensorType.TimeSpan => "s",
        _ => "",
    };

    public static double? Value(float? value) =>
        value is { } v && float.IsFinite(v) ? v : null;
}
