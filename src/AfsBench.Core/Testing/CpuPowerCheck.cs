using AfsBench.Core.Sensors;

namespace AfsBench.Core.Testing;

/// <summary>
/// Confere se o consumo da CPU faz sentido. Com a CPU acima de 90% de uso, nenhum processador gasta menos de
/// 1/4 do TDP; se o sensor marcar menos que isso várias vezes seguidas, o contador de energia do chip está errado
/// (ex.: Xeon com BIOS modificada para destravar o turbo: 16 W em 100% num chip de 135 W).
/// Depois de detectado, fica "não confiável" até fechar o programa (o valor parado também está errado).
/// </summary>
public sealed class CpuPowerCheck
{
    public const double MinLoadPercent = 90;
    public const double MinFractionOfTdp = 0.25;
    public const int ConfirmReadings = 3;

    private int strikes;

    public bool Unreliable { get; private set; }

    public static bool IsImplausible(double? powerW, double? loadPercent, double? tdpW) =>
        powerW is { } p && loadPercent is >= MinLoadPercent && tdpW is >= 10 && p < tdpW.Value * MinFractionOfTdp;

    public bool Observe(SensorSnapshot s)
    {
        if (Unreliable)
            return true;
        var power = SensorPicker.CpuPower(s);
        var load = SensorPicker.CpuLoad(s);
        if (IsImplausible(power, load, SensorPicker.CpuTdp(s)))
            Unreliable = ++strikes >= ConfirmReadings;
        else if (power is not null && load is >= MinLoadPercent)
            strikes = 0;
        return Unreliable;
    }
}
