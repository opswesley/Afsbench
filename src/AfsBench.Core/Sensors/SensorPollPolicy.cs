namespace AfsBench.Core.Sensors;

/// <summary>Decide o intervalo de leitura dos sensores: devagar só com a janela escondida e nada rodando.</summary>
public static class SensorPollPolicy
{
    /// <summary>Intervalo com a janela minimizada (ou escondida) e nenhuma atividade.</summary>
    public static readonly TimeSpan Idle = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Teste, benchmark, partida ou overlay ativos: sempre o intervalo configurado (a proteção térmica precisa de leitura
    /// rápida). Janela visível: o configurado. Escondida e parada: o maior entre o configurado e <see cref="Idle"/>.
    /// </summary>
    public static TimeSpan Decide(bool windowHidden, bool busy, TimeSpan configured) =>
        windowHidden && !busy && configured < Idle ? Idle : configured;
}
