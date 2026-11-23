namespace AfsBench.Core.Sensors;

public enum SensorKind { Temperature, Load, Clock, Power, Voltage, Fan, Data, SmallData, Throughput, Other }

/// <param name="ComponentId">Identifica o dispositivo (duas peças iguais têm o mesmo nome, mas não o mesmo id).</param>
/// <param name="ComponentType">"CPU", "GPU", "Memória", "Placa-mãe", "Disco" ou "Rede".</param>
/// <param name="Value">null = o sensor existe mas não informou valor ("sem leitura").</param>
public sealed record SensorReading(
    string Id, string ComponentId, string ComponentName, string ComponentType, SensorKind Kind, string Name, double? Value, string Unit);

public sealed record SensorSnapshot(DateTimeOffset At, IReadOnlyList<SensorReading> Readings);
