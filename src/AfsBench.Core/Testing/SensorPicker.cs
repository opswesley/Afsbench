using AfsBench.Core.Sensors;

namespace AfsBench.Core.Testing;

/// <summary>Escolhe, numa leitura de sensores, os valores que os testes acompanham.</summary>
public static class SensorPicker
{
    /// <summary>Temperatura mais alta entre os núcleos e o encapsulamento da CPU (a "distância até o TjMax" não é temperatura).</summary>
    public static double? CpuTemp(SensorSnapshot s) =>
        Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Temperature && !r.Name.Contains("Distance", StringComparison.Ordinal));

    /// <summary>Temperatura do núcleo da GPU. Memória e hotspot trabalham mais quentes e têm outros limites.</summary>
    public static double? GpuTemp(SensorSnapshot s) =>
        Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Temperature && r.Name == "GPU Core")
        ?? Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Temperature
                       && !r.Name.Contains("Memory", StringComparison.Ordinal) && !r.Name.Contains("Hot", StringComparison.Ordinal));

    public static double? GpuHotSpot(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Temperature && r.Name.Contains("Hot", StringComparison.Ordinal));
    public static double? CpuLoad(SensorSnapshot s) => Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Load && r.Name == "CPU Total");
    public static double? GpuLoad(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Load && r.Name == "GPU Core");
    public static double? CpuClock(SensorSnapshot s) => Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Clock && r.Name.StartsWith("CPU Core", StringComparison.Ordinal));
    public static double? GpuClock(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Clock && r.Name == "GPU Core");
    public static double? CpuPower(SensorSnapshot s) => Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Power && r.Name.Contains("Package", StringComparison.Ordinal));
    /// <summary>TDP informado pelo próprio processador (só Intel, lido do registro do chip).</summary>
    public static double? CpuTdp(SensorSnapshot s) => Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Power && r.Name == CpuTdpName);
    public const string CpuTdpName = "CPU TDP";
    public static double? GpuPower(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Power);
    public static double? RamLoad(SensorSnapshot s) => Max(s, r => r.ComponentId == "/ram" && r.Kind == SensorKind.Load);
    public static double? GpuFanRpm(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Fan);
    /// <summary>Velocidade da ventoinha em % (placas que não informam RPM; o LHM chama de "Control").</summary>
    public static double? GpuFanPercent(SensorSnapshot s) =>
        Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Other && r.Unit == "%" && r.Name.Contains("Fan", StringComparison.Ordinal));
    public static double? RamUsedGb(SensorSnapshot s) => Max(s, r => r.ComponentId == "/ram" && r.Kind == SensorKind.Data && r.Name == "Memory Used");
    public static double? VramUsedMb(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.SmallData && r.Name == "GPU Memory Used");

    private static double? Max(SensorSnapshot s, Func<SensorReading, bool> filter)
    {
        double? max = null;
        foreach (var r in s.Readings)
            if (filter(r) && r.Value is { } v && (max is null || v > max))
                max = v;
        return max;
    }
}
