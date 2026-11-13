using AfsBench.Core.Sensors;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace AfsBench.Windows.Sensors;

/// <summary>
/// Sensores via LibreHardwareMonitor. Temperatura de CPU e sensores da placa-mãe dependem de
/// administrador e do driver PawnIO; sem eles, esses sensores simplesmente não aparecem.
/// </summary>
public sealed class LhmSensorProvider : ISensorProvider
{
    private readonly Computer computer;
    private readonly Lock gate = new();

    public LhmSensorProvider()
    {
        computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsStorageEnabled = true,
        };
        computer.Open();
    }

    public static bool IsPawnIoInstalled()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
        return key is not null;
    }

    public IReadOnlyList<SensorReading> Poll()
    {
        var readings = new List<SensorReading>(128);
        lock (gate)
        {
            foreach (var hardware in computer.Hardware)
                Collect(hardware, LhmMapping.ComponentType(hardware.HardwareType), hardware.Name, readings);
        }
        return readings;
    }

    private static void Collect(IHardware hardware, string componentType, string componentName, List<SensorReading> into)
    {
        hardware.Update();
        foreach (var sensor in hardware.Sensors)
        {
            into.Add(new SensorReading(
                sensor.Identifier.ToString(),
                componentName,
                componentType,
                LhmMapping.Map(sensor.SensorType),
                sensor.Name,
                LhmMapping.Value(sensor.Value),
                LhmMapping.Unit(sensor.SensorType)));
        }

        // Sub-componentes (ex.: chip Super I/O da placa-mãe) entram como parte do componente pai.
        foreach (var sub in hardware.SubHardware)
            Collect(sub, componentType, componentName, into);
    }

    public void Dispose()
    {
        lock (gate)
            computer.Close();
    }
}
