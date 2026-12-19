namespace AfsBench.Core.Games;

/// <param name="Excluded">
/// Tempo que ficou de fora por não ser jogo de verdade (menu a mil FPS, tela de carregamento a 5 FPS).
/// null em partidas salvas antes desse filtro existir: os números delas podem incluir menus e carregamentos.
/// </param>
public sealed record FpsSummary(double Min, double Average, double Max, double OnePercentLow, double PointOnePercentLow, TimeSpan Measured,
    TimeSpan? Excluded = null);

/// <summary>
/// Estatísticas de FPS de uma partida ou captura, a partir dos instantes em que cada quadro foi entregue.
/// Mínimo e máximo são a pior e a melhor média de 1 s (um soluço sozinho não vira o mínimo).
/// Segundos muito acima do normal (menu sem limite de FPS) ficam de fora de todos os números; segundos muito abaixo
/// (carregamento) só ficam de fora nos primeiros LoadingWindowSeconds. Travadas contam, inclusive congelamentos
/// de 1 a 8 s com o jogo em primeiro plano; só buracos com o jogo em segundo plano ou acima de 8 s são pausa.
/// </summary>
public sealed class FpsAccumulator(TimeSpan ignoreFirst)
{
    private const double BinMs = 0.05;
    private const int Bins = 40_000; // até 2 s por quadro; acima disso cai no último

    /// <summary>Com menos segundos que isso não dá para saber o que é normal: nada é excluído.</summary>
    public const int MinSecondsToFilter = 10;

    /// <summary>Segundo abaixo de 30% do FPS típico da partida: tela de carregamento ou vídeo travado, não jogo.</summary>
    public const double LoadingShare = 0.30;

    /// <summary>Segundo acima de 2,5 vezes o FPS típico: menu ou tela de carregamento desenhando sem limite.</summary>
    public const double MenuShare = 2.5;

    private readonly List<float> frameMs = [];
    private readonly List<int> perSecond = [];
    // Histograma reaproveitado a cada resumo: o 1% low sai sem ordenar milhões de quadros.
    private readonly int[] binCount = new int[Bins];
    private readonly double[] binSum = new double[Bins];
    private double? firstSeen;
    private double? start;
    private double last;
    private double paused;
    // Quadro anterior ao último, e se o último foi um quadro normal (não pausa): usados p/ aceitar quadro fora de ordem.
    private double prev;
    private bool lastIsFrame;
    private int lastSecond;
    private int cachedSeconds = -1;
    private FpsSummary? cached;

    /// <summary>Intervalo a partir do qual a falta de quadros é pausa (jogo minimizado ou carregando), não travada.</summary>
    public const double PauseMs = 1000;

    /// <summary>Buraco sem quadros maior que isso é sempre pausa, mesmo com o jogo em primeiro plano.</summary>
    public const double LongPauseMs = 8000;

    /// <summary>Só os primeiros segundos da partida podem ser descartados como carregamento (queda a menos de 30% do típico).</summary>
    public const int LoadingWindowSeconds = 60;

    private bool backgroundSinceLast;

    /// <summary>Avisa que o jogo não está em primeiro plano agora (minimizado, Alt+Tab): o próximo buraco sem quadros vira pausa.</summary>
    public void NoteBackground() => backgroundSinceLast = true;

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
        {
            // Quadro fora de ordem (o ETW pode entregar um pouco atrás): divide o último intervalo em dois,
            // desde que caia dentro dele e no mesmo segundo. Senão descarta, para não bagunçar as estatísticas.
            if (lastIsFrame && timestampMs > prev && frameMs.Count > 0 && SecondOf(timestampMs, s) == lastSecond)
            {
                frameMs[^1] = (float)(timestampMs - prev);
                frameMs.Add((float)(last - timestampMs));
                perSecond[lastSecond]++;
                prev = timestampMs;
            }
            return;
        }

        var ms = timestampMs - last;
        // Pausa (fora do mínimo, do 1%/0,1% low e do tempo medido) só quando o jogo saiu do primeiro plano
        // desde o último quadro (NoteBackground) ou o buraco é longo demais para ser travada (carregamento,
        // suspensão). Um congelamento de 1 s a 8 s com o jogo em primeiro plano é travada de verdade e conta.
        var wasBackground = backgroundSinceLast;
        backgroundSinceLast = false;
        if (ms > PauseMs && (wasBackground || ms > LongPauseMs))
        {
            paused += ms;
            last = timestampMs;
            lastIsFrame = false;
            return;
        }
        frameMs.Add((float)ms);
        prev = last;
        last = timestampMs;
        lastIsFrame = true;

        // Quadro conta no segundo em que terminou: (k s, k+1 s]. Os quadros ficam em ordem, então os de cada
        // segundo são um trecho contínuo de frameMs.
        var second = SecondOf(timestampMs, s);
        while (perSecond.Count <= second)
            perSecond.Add(0);
        perSecond[second]++;
        lastSecond = second;
    }

    private int SecondOf(double timestampMs, double s) =>
        Math.Max(0, (int)Math.Ceiling((timestampMs - s - paused) / 1000 - 1e-9) - 1);

    /// <summary>A tela recalcula a partida inteira no máximo a cada (segundos medidos / isto) segundos.</summary>
    public const int LiveRefreshDivisor = 300;

    /// <summary>
    /// Resumo, ou null se ainda não há 1 s completo de jogo medido. Para a tela (exact = false), em partida longa o
    /// resumo é refeito de tempos em tempos (1 s nos primeiros 5 min, 12 s com 1 h, 60 s com 5 h): refazer a partida
    /// inteira a cada segundo pesava cada vez mais. Para salvar (exact = true), é sempre o de agora.
    /// </summary>
    public FpsSummary? Summary(bool exact = false)
    {
        if (start is not { } s || last - s - paused < 1000)
            return null;
        var complete = Math.Min(perSecond.Count, (int)((last - s - paused) / 1000));
        // Só muda quando fecha um segundo novo; o rastreador pede o resumo duas vezes por segundo.
        if (complete == cachedSeconds)
            return cached;
        if (!exact && cached is not null && complete - cachedSeconds < Math.Max(1, complete / LiveRefreshDivisor))
            return cached;
        cachedSeconds = complete;
        return cached = Compute(complete, last - s - paused);
    }

    private FpsSummary? Compute(int complete, double elapsedMs)
    {
        var (low, high) = TypicalRange(complete);
        Array.Clear(binCount);
        Array.Clear(binSum);
        int frames = 0, keptSeconds = 0, min = int.MaxValue, max = 0;
        double totalMs = 0;
        var offset = 0;
        for (var k = 0; k < complete; k++)
        {
            var n = perSecond[k];
            // Segundo sem nenhum quadro: congelamento real em primeiro plano (as pausas já saíram do tempo).
            if (n == 0)
            {
                keptSeconds++;
                min = 0;
                continue;
            }
            // O corte por "carregamento" (queda forte) só vale no começo da partida; depois, queda é queda de verdade.
            var tooLow = k < LoadingWindowSeconds && n < low && !HasLongFrame(offset, n);
            if (!tooLow && n <= high)
            {
                keptSeconds++;
                min = Math.Min(min, n);
                max = Math.Max(max, n);
                for (var i = offset; i < offset + n; i++)
                {
                    var ms = frameMs[i];
                    var bin = Math.Min(Bins - 1, (int)(ms / BinMs));
                    binCount[bin]++;
                    binSum[bin] += ms;
                    totalMs += ms;
                }
                frames += n;
            }
            offset += n;
        }
        if (keptSeconds == 0 || frames == 0)
            return null;
        return new FpsSummary(min, frames * 1000.0 / totalMs, max, LowFps(frames, 0.01), LowFps(frames, 0.001),
            TimeSpan.FromMilliseconds(elapsedMs) - TimeSpan.FromSeconds(complete - keptSeconds), TimeSpan.FromSeconds(complete - keptSeconds));
    }

    /// <summary>Tem quadro de 1 s ou mais no trecho: é congelamento do jogo, não tela de carregamento.</summary>
    private bool HasLongFrame(int offset, int n)
    {
        for (var i = offset; i < offset + n; i++)
            if (frameMs[i] >= PauseMs)
                return true;
        return false;
    }

    /// <summary>Faixa de quadros por segundo que conta como jogo, a partir da mediana dos segundos da partida.</summary>
    private (double Low, double High) TypicalRange(int complete)
    {
        if (complete < MinSecondsToFilter)
            return (0, double.MaxValue);
        var counts = perSecond.Take(complete).Where(n => n > 0).Order().ToList();
        if (counts.Count == 0)
            return (0, double.MaxValue);
        double median = counts[counts.Count / 2];
        return (median * LoadingShare, median * MenuShare);
    }

    /// <summary>FPS equivalente à média da fração de quadros mais lentos (mesma fórmula do SessionStats).</summary>
    private double LowFps(int frames, double fraction)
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
