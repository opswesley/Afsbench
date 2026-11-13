namespace AfsBench.Core.Sensors;

public interface ISensorProvider : IDisposable
{
    IReadOnlyList<SensorReading> Poll();
}
