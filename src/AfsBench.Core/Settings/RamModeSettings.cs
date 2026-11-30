using AfsBench.Core.RamMode;

namespace AfsBench.Core.Settings;

/// <summary>Escolhas do Modo RAM (a tela Jogos > Modo RAM).</summary>
public sealed record RamModeSettings
{
    public const int MaxExceptions = 200;

    /// <summary>Programas que nunca fecham no Modo RAM (nome do executável, sem ".exe").</summary>
    public IReadOnlyList<string> Exceptions { get; init; } = [];

    /// <summary>Ao desligar, reabre os programas que o modo fechou. Desligado por padrão.</summary>
    public bool ReopenOnOff { get; init; }

    public RamModeSettings Normalize() => this with
    {
        Exceptions = (Exceptions ?? []).Where(e => !string.IsNullOrWhiteSpace(e)).Select(RamModeRules.Normalize)
            .Where(e => e.Length is > 0 and <= 80).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxExceptions).ToList(),
    };
}
