using AfsBench.Core.Settings;

namespace AfsBench.Core.Games;

/// <summary>
/// Giro das ventoinhas desenhadas: acelera e freia aos poucos (uns 2 a 3 s), como a ventoinha de verdade.
/// Com a placa em 0 RPM (modo silencioso) para de vez. Mesmos números do mockup aprovado.
/// </summary>
public sealed class FanAnimator
{
    private const double Inertia = 1.6;
    private const double DegreesPerRpmSecond = 0.25;
    private const double FullSpeedRpm = 3000; // 100% de ventoinha no desenho

    public double Rpm { get; private set; }
    public double Angle { get; private set; }
    public bool Stopped => Rpm == 0;

    /// <summary>Para de vez e volta ao ângulo inicial (modo leve: ventoinha desenhada parada).</summary>
    public void Reset()
    {
        Rpm = 0;
        Angle = 0;
    }

    public void Step(double dtSeconds, double targetRpm)
    {
        var dt = Math.Clamp(dtSeconds, 0, 0.1);
        Rpm += (targetRpm - Rpm) * Math.Min(1, dt * Inertia);
        if (targetRpm == 0 && Math.Abs(Rpm) < 5)
            Rpm = 0;
        Angle = (Angle + Rpm * DegreesPerRpmSecond * dt) % 360;
    }

    public static bool HasSensor(double? rpm, double? percent) => rpm is not null || percent is not null;

    /// <summary>RPM que o desenho deve buscar. Automático sem sensor nenhum se comporta como Manual.</summary>
    public static double Target(FanMode mode, double? rpm, double? percent, int manualPercent) => mode switch
    {
        FanMode.Desligado => 0,
        FanMode.Automatico when rpm is { } r => Math.Max(0, r),
        FanMode.Automatico when percent is { } p => Math.Clamp(p, 0, 100) / 100 * FullSpeedRpm,
        _ => Math.Clamp(manualPercent, 0, 100) / 100.0 * FullSpeedRpm,
    };
}
