using System.Reflection;
using AfsBench.Core.Sensors;
using AfsBench.Windows.Sensors;
using LibreHardwareMonitor.Hardware;

namespace AfsBench.Windows.Tests.Sensors;

// Um dispositivo que falha (driver da GPU reiniciando) não pode derrubar a leitura dos outros,
// e os sensores dele aparecem como "sem leitura" em vez de repetir o último valor.
public class LhmFailingDeviceTests
{
    [Fact]
    public void ReadHardware_UpdateThrows_SensorsBecomeNull_OthersKeepReading()
    {
        var failing = FakeHardware.Create("/gpu-nvidia/0", "RTX 5060", HardwareType.GpuNvidia, throwOnUpdate: true, sensorValue: 70f);
        var healthy = FakeHardware.Create("/intelcpu/0", "Xeon", HardwareType.Cpu, throwOnUpdate: false, sensorValue: 40f);
        var readings = new List<SensorReading>();

        LhmSensorProvider.ReadHardware(failing, readings);
        LhmSensorProvider.ReadHardware(healthy, readings);

        Assert.Null(Assert.Single(readings, r => r.ComponentType == "GPU").Value);
        Assert.Equal(40, Assert.Single(readings, r => r.ComponentType == "CPU").Value);
        Assert.Equal("/gpu-nvidia/0", readings.First(r => r.ComponentType == "GPU").ComponentId);
    }
}

public class FakeHardware : DispatchProxy
{
    private string id = "", name = "";
    private HardwareType type;
    private bool throwOnUpdate;
    private ISensor[] sensors = [];

    public static IHardware Create(string id, string name, HardwareType type, bool throwOnUpdate, float sensorValue)
    {
        var hw = Create<IHardware, FakeHardware>();
        var fake = (FakeHardware)(object)hw;
        fake.id = id;
        fake.name = name;
        fake.type = type;
        fake.throwOnUpdate = throwOnUpdate;
        fake.sensors = [FakeSensor.Create(id + "/temperature/0", sensorValue)];
        return hw;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "Update" => throwOnUpdate ? throw new InvalidOperationException("driver reiniciando") : null,
        "get_Identifier" => new Identifier(id.Trim('/').Split('/')),
        "get_Name" => name,
        "get_HardwareType" => type,
        "get_Sensors" => sensors,
        "get_SubHardware" => Array.Empty<IHardware>(),
        _ => null,
    };
}

public class FakeSensor : DispatchProxy
{
    private string id = "";
    private float value;

    public static ISensor Create(string id, float value)
    {
        var s = Create<ISensor, FakeSensor>();
        var fake = (FakeSensor)(object)s;
        fake.id = id;
        fake.value = value;
        return s;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_Identifier" => new Identifier(id.Trim('/').Split('/')),
        "get_Name" => "Temperatura",
        "get_SensorType" => SensorType.Temperature,
        "get_Value" => (float?)value,
        _ => null,
    };
}
