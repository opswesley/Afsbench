namespace AfsBench.Core.Games;

/// <summary>De onde veio o FPS de um jogo na tela.</summary>
public enum FpsSource { Medido, Simulado, Tabela }

/// <summary>FPS medido de um jogo (média das partidas, pesada pelo tempo jogado).</summary>
public sealed record MeasuredFps(string Game, double Average, double OnePercentLow, int Sessions, int Width, int Height, bool Capped);

/// <summary>Fator do PC: quanto ele rende de verdade em relação à tabela, e em quantos jogos isso se baseia.</summary>
public sealed record PcFactor(double Value, int Games);

/// <summary>
/// Banco local de FPS real: as partidas que o AfsBench mediu. Os jogos jogados mostram o FPS medido; para os outros,
/// a estimativa da tabela é corrigida pelo "fator do PC", que sai da comparação entre o que a tabela previa e o que
/// foi medido. Jogo travado (limite de FPS, V-Sync, trava do próprio jogo) não entra no fator: ele esconde o PC.
/// </summary>
public static class FpsCalibration
{
    private static readonly int[] CommonCaps = [30, 60, 75, 120, 144, 165, 180, 240];

    /// <summary>FPS preso num limite: o máximo quase igual à média e perto de um limite comum (60, 120, 144...).</summary>
    public static bool LooksCapped(FpsSummary s) =>
        s.Max <= s.Average * 1.08 && CommonCaps.Any(c => Math.Abs(s.Max - c) <= 3);

    /// <summary>Junta as partidas por jogo (só as que têm leitura de FPS).</summary>
    public static IReadOnlyList<MeasuredFps> Measure(IEnumerable<GameSessionRecord> sessions) =>
    [
        .. sessions.Where(s => s.Fps.Measured.TotalSeconds > 0 && s.Fps.Average > 0)
            // Versões do mesmo jogo ("Minecraft* 1.21.11" e "Minecraft* Forge 1.20.1") contam juntas.
            .GroupBy(s => FpsEstimator.Find(s.Game.Name)?.Name ?? s.Game.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var secs = g.Sum(s => s.Fps.Measured.TotalSeconds);
                double W(Func<GameSessionRecord, double> f) => g.Sum(s => f(s) * s.Fps.Measured.TotalSeconds) / secs;
                // Resolução mais jogada (o jogo pode ter rodado em mais de uma).
                var res = g.GroupBy(s => (s.Game.Width ?? 1920, s.Game.Height ?? 1080)).MaxBy(r => r.Sum(s => s.Fps.Measured.TotalSeconds))!.Key;
                var capped = g.Count(s => LooksCapped(s.Fps)) * 2 >= g.Count();
                return new MeasuredFps(g.Key, W(s => s.Fps.Average), W(s => s.Fps.OnePercentLow), g.Count(), res.Item1, res.Item2, capped);
            }),
    ];

    /// <summary>"1920x1080", "2560x1440" ou "3840x2160": o degrau da tabela mais perto da resolução jogada.</summary>
    public static string ResolutionKey(int width) => width switch
    {
        >= 3000 => "3840x2160",
        >= 2200 => "2560x1440",
        _ => "1920x1080",
    };

    /// <summary>
    /// Mediana de medido ÷ previsto nos jogos da tabela que foram jogados sem trava (previsão em gráficos Alto, sem
    /// DLSS, na resolução jogada). Null sem nenhum jogo que sirva. Limitado entre 0,3× e 2× para um jogo estranho não
    /// estragar tudo.
    /// </summary>
    public static PcFactor? Factor(IReadOnlyList<MeasuredFps> measured, double gpuIdx, double cpuIdx)
    {
        var ratios = new List<double>();
        foreach (var m in measured.Where(m => !m.Capped))
        {
            if (FpsEstimator.Find(m.Game) is not { } game)
                continue;
            var e = FpsEstimator.Estimate(game, gpuIdx, cpuIdx, ResolutionKey(m.Width), "Alto", "Desligado");
            if (e.Limiter == FpsLimiter.Engine || e.Avg <= 0)
                continue;
            ratios.Add(m.Average / e.Avg);
        }
        if (ratios.Count == 0)
            return null;
        ratios.Sort();
        var median = ratios.Count % 2 == 1 ? ratios[ratios.Count / 2] : (ratios[ratios.Count / 2 - 1] + ratios[ratios.Count / 2]) / 2;
        return new PcFactor(Math.Clamp(median, 0.3, 2.0), ratios.Count);
    }
}
