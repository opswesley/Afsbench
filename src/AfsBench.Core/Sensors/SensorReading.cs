namespace AfsBench.Core.Sensors;

public enum SensorKind { Temperature, Load, Clock, Power, Voltage, Fan, Data, SmallData, Throughput, Other }

/// <param name="ComponentType">"CPU", "GPU", "Memória", "Placa-mãe" ou "Disco".</param>
/// <param name="Value">null = o sensor existe mas não informou valor ("sem leitura").</param>
public sealed record SensorReading(
    string Id, string ComponentName, string ComponentType, SensorKind Kind, string Name, double? Value, string Unit);

public sealed record SensorSnapshot(DateTimeOffset At, IReadOnlyList<SensorReading> Readings);
