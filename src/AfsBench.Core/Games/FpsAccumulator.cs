namespace AfsBench.Core.Games;

public sealed record FpsSummary(double Min, double Average, double Max, double OnePercentLow, double PointOnePercentLow, TimeSpan Measured);

/// <summary>
/// Estatísticas de FPS de uma partida ou captura, a partir dos instantes em que cada quadro foi entregue.
/// Mínimo e máximo são a pior e a melhor média de 1 s (um soluço sozinho não vira o mínimo).
/// Os tempos de quadro ficam num histograma de tamanho fixo: uma partida de horas não cresce na memória
/// e o 1% low sai sem ordenar milhões de quadros.
/// </summary>
public sealed class FpsAccumulator(TimeSpan ignoreFirst)
{
    private const double BinMs = 0.05;
    private const int Bins = 40_000; // até 2 s por quadro; acima disso cai no último

    private readonly int[] binCount = new int[Bins];
    private readonly double[] binSum = new double[Bins];
    private readonly List<int> perSecond = [];
    private double? firstSeen;
    private double? start;
    private double last;
    private int frames;
    private double paused;

    /// <summary>Intervalo a partir do qual a falta de quadros é pausa (jogo minimizado ou carregando), não travada.</summary>
    public const double PauseMs = 1000;

    public TimeSpan Measured => start is { } s ? TimeSpan.FromMilliseconds(last - s - paused) : TimeSpan.Zero;

    public void AddPresent(double timestampMs)
    {
        firstSeen ??= timestampMs;
        if (timestampMs < firstSeen.Value + ignoreFirst.TotalMilliseconds)
            return;
        if (start is not { } s)
        {
            start = last = timestampMs;
            return;
        }
        if (timestampMs <= last)
            return;

        var frameMs = timestampMs - last;
        // Mais de 1 s sem quadro: o jogo parou de desenhar (Alt+Tab, carregamento). É pausa, não travada:
        // não entra no mínimo, no 1%/0,1% low nem no tempo medido.
        if (frameMs > PauseMs)
        {
            paused += frameMs;
            last = timestampMs;
            return;
        }
        var bin = Math.Min(Bins - 1, (int)(frameMs / BinMs));
        binCount[bin]++;
        binSum[bin] += frameMs;
        frames++;
        last = timestampMs;

        // Quadro conta no segundo em que terminou: (k s, k+1 s].
        var second = Math.Max(0, (int)Math.Ceiling((timestampMs - s - paused) / 1000 - 1e-9) - 1);
        while (perSecond.Count <= second)
            perSecond.Add(0);
        perSecond[second]++;
    }

    /// <summary>Resumo, ou null se ainda não há 1 s completo medido.</summary>
    public FpsSummary? Summary()
    {
        if (start is not { } s || last - s - paused < 1000)
            return null;
        var elapsed = last - s - paused;
        var complete = (int)(elapsed / 1000);
        var seconds = perSecond.Take(complete).ToList();
        return new FpsSummary(seconds.Min(), frames * 1000 / elapsed, seconds.Max(),
            LowFps(0.01), LowFps(0.001), TimeSpan.FromMilliseconds(elapsed));
    }

    /// <summary>FPS equivalente à média da fração de quadros mais lentos (mesma fórmula do SessionStats).</summary>
    private double LowFps(double fraction)
    {
        var take = Math.Max(1, (int)Math.Round(frames * fraction));
        double sum = 0;
        var left = take;
        for (var b = Bins - 1; b >= 0 && left > 0; b--)
        {
            if (binCount[b] == 0)
                continue;
            var n = Math.Min(left, binCount[b]);
            sum += binSum[b] / binCount[b] * n;
            left -= n;
        }
        return 1000 / (sum / take);
    }

    /// <summary>FPS dos quadros do último meio segundo; null com menos de 2 quadros.</summary>
    public static double? CurrentFps(IReadOnlyList<double> recentTimestampsMs, double nowMs)
    {
        var from = nowMs - 500;
        int first = -1, n = 0;
        for (var i = 0; i < recentTimestampsMs.Count; i++)
        {
            var t = recentTimestampsMs[i];
            if (t <= from || t > nowMs)
                continue;
            if (first < 0)
                first = i;
            n++;
        }
        if (n < 2)
            return null;
        var span = recentTimestampsMs[first + n - 1] - recentTimestampsMs[first];
        return span > 0 ? (n - 1) * 1000 / span : null;
    }
}
