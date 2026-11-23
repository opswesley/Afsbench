namespace AfsBench.Core.Sensors;

/// <summary>
/// Tipo da leitura do jeito que a tela de Sensores separa dentro de cada cartão. Não é o mesmo que
/// <see cref="SensorKind"/> (que vem do LibreHardwareMonitor): aqui só existem os seis grupos que a pessoa vê.
/// A ordem do enum é a ordem dos grupos na tela.
/// </summary>
public enum SensorDisplayKind { Temperatura, Clock, Uso, Energia, Ventoinha, Tensao }

public static class SensorKinds
{
    /// <summary>
    /// Decide o grupo pela unidade. O nome só desempata a porcentagem: "GPU Fan" em % é a ventoinha, não uso.
    /// Unidade que não se encaixa em nada (B/s, GB, MB, vazio) fica em Uso.
    /// </summary>
    public static SensorDisplayKind Of(string unit, string name)
    {
        var u = (unit ?? "").Trim();
        if (u == "°C")
            return SensorDisplayKind.Temperatura;
        if (u.Equals("MHz", StringComparison.OrdinalIgnoreCase) || u.Equals("GHz", StringComparison.OrdinalIgnoreCase)
            || u.Equals("Hz", StringComparison.OrdinalIgnoreCase))
            return SensorDisplayKind.Clock;
        if (u.Equals("rpm", StringComparison.OrdinalIgnoreCase))
            return SensorDisplayKind.Ventoinha;
        if (u is "W" or "A" or "mWh")
            return SensorDisplayKind.Energia;
        if (u == "V")
            return SensorDisplayKind.Tensao;
        if (u == "%" && name is not null
            && (name.Contains("fan", StringComparison.OrdinalIgnoreCase) || name.Contains("ventoinha", StringComparison.OrdinalIgnoreCase)))
            return SensorDisplayKind.Ventoinha;
        return SensorDisplayKind.Uso;
    }

    /// <summary>Título do grupo dentro do cartão.</summary>
    public static string Title(SensorDisplayKind kind) => kind switch
    {
        SensorDisplayKind.Temperatura => "Temperaturas",
        SensorDisplayKind.Clock => "Clocks",
        SensorDisplayKind.Uso => "Uso",
        SensorDisplayKind.Energia => "Energia",
        SensorDisplayKind.Ventoinha => "Ventoinhas",
        _ => "Tensões",
    };
}
