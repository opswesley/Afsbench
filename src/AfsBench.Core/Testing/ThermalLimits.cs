using AfsBench.Core.Sensors;

namespace AfsBench.Core.Testing;

/// <summary>
/// Limites de temperatura dos testes. Partem do que a peça informa, com folga. O usuário pode baixar,
/// nunca subir acima do calculado. Os valores estão em docs/superpowers/plans/2026-11-13-fase2-estresse.md.
/// </summary>
public static class ThermalLimits
{
    public const double CpuMarginC = 15;
    public const double CpuFallbackC = 85;
    public const double FloorC = 50;
    public const double GpuDefaultC = 83;
    public const double WarningBandC = 5;

    /// <summary>TjMax que dá para acreditar (processadores reais ficam entre uns 85 e 110 °C).</summary>
    public const double MinTjMaxC = 70;
    public const double MaxTjMaxC = 115;

    private const string DistanceSuffix = " Distance to TjMax";

    /// <summary>TjMax da CPU (Intel): temperatura de um núcleo + a distância dele até o TjMax. null se a CPU não informa.</summary>
    public static double? DetectCpuTjMax(SensorSnapshot snapshot)
    {
        var cpu = snapshot.Readings.Where(r => r.ComponentType == "CPU" && r.Kind == SensorKind.Temperature).ToList();
        foreach (var distance in cpu.Where(r => r.Name.EndsWith(DistanceSuffix, StringComparison.Ordinal) && r.Value is not null))
        {
            var core = cpu.FirstOrDefault(r => r.Name == distance.Name[..^DistanceSuffix.Length] && r.Value is not null);
            if (core is null)
                continue;
            // Valor fora do que existe (sensor maluco) desligaria a proteção: vale o limite padrão.
            var tj = Math.Round(core.Value!.Value + distance.Value!.Value);
            return tj is >= MinTjMaxC and <= MaxTjMaxC ? tj : null;
        }
        return null;
    }

    public static double CpuLimit(double? tjMax, double? userLimit) =>
        Apply(tjMax is { } t ? t - CpuMarginC : CpuFallbackC, userLimit);

    public static double GpuLimit(double? userLimit) => Apply(GpuDefaultC, userLimit);

    private static double Apply(double hardwareLimit, double? userLimit) =>
        Math.Max(FloorC, Math.Min(hardwareLimit, userLimit ?? hardwareLimit));
}
