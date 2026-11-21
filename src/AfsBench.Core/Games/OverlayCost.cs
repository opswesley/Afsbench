namespace AfsBench.Core.Games;

/// <summary>Resultado: FPS médio com e sem overlay, o custo e o quanto o jogo variou sozinho entre as rodadas.</summary>
public sealed record OverlayCostResult(double OnAvg, double OffAvg, double CostFps, double CostPct, double NoisePct)
{
    /// <summary>O jogo variou demais sozinho (mais de 8%): nem dá para dizer um limite para o custo.</summary>
    public bool Unreliable => NoisePct > 8;

    /// <summary>A diferença medida cabe na variação natural do jogo: o custo é no máximo essa variação.</summary>
    public bool WithinNoise => Math.Abs(CostPct) <= NoisePct;
}

/// <summary>
/// Mede quanto FPS o overlay custa: 4 rodadas (ligado, desligado, ligado, desligado) do mesmo tamanho, jogando parado no
/// mesmo lugar. Os primeiros segundos de cada rodada não contam (o jogo se ajusta à troca). Comparar duas vezes cada
/// estado mostra se o jogo variou sozinho, o que esconderia o custo de verdade.
/// </summary>
public sealed class OverlayCostMeter(TimeSpan round, TimeSpan settle)
{
    public const int Rounds = 4;
    private readonly List<double>[] samples = [[], [], [], []];
    private DateTimeOffset roundStart;
    private bool started;

    /// <summary>Rodada atual (0 a 3); 4 = terminou.</summary>
    public int Round { get; private set; }
    public bool Done => Round >= Rounds;
    /// <summary>Overlay ligado nesta rodada (as pares: 0 e 2).</summary>
    public bool OverlayOn => Round % 2 == 0;
    public TimeSpan RoundLength => round;

    public TimeSpan Remaining(DateTimeOffset now) => started && !Done ? round - (now - roundStart) : round;

    /// <summary>Começa a contar a primeira rodada.</summary>
    public void Start(DateTimeOffset now)
    {
        roundStart = now;
        started = true;
    }

    /// <summary>Uma leitura de FPS; true quando a rodada mudou (aí o overlay deve ligar ou desligar).</summary>
    public bool Add(DateTimeOffset now, double? fps)
    {
        if (!started || Done)
            return false;
        if (now - roundStart >= round)
        {
            Round++;
            roundStart = now;
            return true;
        }
        if (now - roundStart >= settle && fps is { } f && f > 0 && double.IsFinite(f))
            samples[Round].Add(f);
        return false;
    }

    /// <summary>null se alguma rodada ficou sem leitura (jogo fechou, menu, tela de carregamento).</summary>
    public OverlayCostResult? Result()
    {
        if (!Done || samples.Any(s => s.Count == 0))
            return null;
        double Avg(int i) => samples[i].Average();
        var on = (Avg(0) + Avg(2)) / 2;
        var off = (Avg(1) + Avg(3)) / 2;
        var cost = off - on;
        var noise = Math.Max(Math.Abs(Avg(0) - Avg(2)) / on, Math.Abs(Avg(1) - Avg(3)) / off) * 100;
        return new OverlayCostResult(on, off, cost, off > 0 ? cost / off * 100 : 0, noise);
    }
}
