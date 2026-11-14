namespace AfsBench.Core.Games;

public enum Bottleneck { TermicoGpu, TermicoCpu, Vram, Gpu, Cpu, Ram, FpsTravado, AcimaDoMonitor }

/// <summary>Uma leitura por segundo. Ausente = null (não entra nas médias).</summary>
/// <param name="CpuMaxCore">Uso do núcleo mais ocupado (a thread principal do jogo costuma morar nele).</param>
public sealed record BottleneckSample(
    double? Fps, double? GpuLoad, double? CpuMaxCore, double? VramPercent, double? RamPercent,
    double? GpuTemp, double? CpuTemp, double GpuLimitC, double CpuLimitC, double? CpuLoad = null);

/// <summary>O que aparece no overlay: título grande e linha de baixo.</summary>
public sealed record BottleneckVerdict(Bottleneck Kind, string Title, string Detail)
{
    public bool IsThermal => Kind is Bottleneck.TermicoGpu or Bottleneck.TermicoCpu;
}

/// <summary>
/// Gargalo por regras fixas, sem IA (tabela em docs/superpowers/plans/2026-11-14-fase5c-gargalo.md).
/// Olha os últimos 10 s; o aviso só muda depois de 3 avaliações seguidas iguais, para não piscar.
/// </summary>
public sealed class BottleneckAnalyzer(int? refreshHz, int? maxRefreshHz)
{
    public const int Window = 10;
    public const int MinSamples = 5;
    public const int StableEvaluations = 3;
    private const double SummaryShare = 0.30;

    private readonly Queue<BottleneckSample> window = new();
    private readonly Dictionary<Bottleneck, int> counts = [];
    private int evaluations;
    private BottleneckVerdict? candidate;
    private int candidateRuns;

    public BottleneckVerdict? Current { get; private set; }

    public void Add(BottleneckSample sample)
    {
        window.Enqueue(sample);
        while (window.Count > Window)
            window.Dequeue();
        if (window.Count < MinSamples)
            return;

        var verdict = Classify();
        evaluations++;
        if (verdict is not null)
            counts[verdict.Kind] = counts.GetValueOrDefault(verdict.Kind) + 1;

        if (verdict == candidate)
            candidateRuns++;
        else
        {
            candidate = verdict;
            candidateRuns = 1;
        }
        // A primeira conclusão aparece direto; trocar uma conclusão por outra pede 3 avaliações iguais.
        if (Current is null && evaluations == 1 || candidateRuns >= StableEvaluations)
            Current = candidate;
    }

    private BottleneckVerdict? Classify()
    {
        double? Avg(Func<BottleneckSample, double?> f)
        {
            var v = window.Select(f).OfType<double>().ToList();
            return v.Count == 0 ? null : v.Average();
        }

        var gpuTemp = Avg(s => s.GpuTemp);
        var cpuTemp = Avg(s => s.CpuTemp);
        var vram = Avg(s => s.VramPercent);
        var gpu = Avg(s => s.GpuLoad);
        var core = Avg(s => s.CpuMaxCore);
        var ram = Avg(s => s.RamPercent);
        var cpuTotal = Avg(s => s.CpuLoad);
        var fpsValues = window.Select(s => s.Fps).OfType<double>().ToList();
        var fps = fpsValues.Count == 0 ? (double?)null : fpsValues.Average();
        var last = window.Last();

        if (gpuTemp >= last.GpuLimitC - 5)
            return new(Bottleneck.TermicoGpu, "GPU ESQUENTANDO", "CONFIRA O COOLER");
        if (cpuTemp >= last.CpuLimitC - 5)
            return new(Bottleneck.TermicoCpu, "CPU ESQUENTANDO", "CONFIRA O COOLER");
        if (vram >= 97)
            return new(Bottleneck.Vram, "VRAM CHEIA", "BAIXE AS TEXTURAS");
        if (gpu >= 95)
            return new(Bottleneck.Gpu, "LIMITADO PELA GPU", "A PLACA ESTÁ NO MÁXIMO");
        // CPU: um núcleo quase no talo, ou o processador inteiro muito ocupado (jogos que espalham o trabalho em
        // várias threads e ports de console), com a placa de vídeo sobrando.
        if (gpu < 75 && (core >= 85 || cpuTotal >= 65))
            return new(Bottleneck.Cpu, "LIMITADO PELA CPU", "UM NÚCLEO NO MÁXIMO");
        if (ram >= 92)
            return new(Bottleneck.Ram, "RAM CHEIA", "FECHE PROGRAMAS");
        if (fps is { } f && fpsValues.Count >= MinSamples && fpsValues.Max() - fpsValues.Min() <= 3
            && gpu is null or < 90 && core is null or < 90)
        {
            var cap = (int)Math.Round(f);
            var monitor = refreshHz is { } hz && Math.Abs(f - hz) <= 2;
            return new(Bottleneck.FpsTravado, $"FPS TRAVADO EM {cap}", monitor ? "IGUAL AO MONITOR (V-SYNC)" : "LIMITE DE FPS OU V-SYNC");
        }
        if (fps is { } a && refreshHz is { } r && a > r * 1.2)
            return new(Bottleneck.AcimaDoMonitor, $"MONITOR MOSTRA SÓ {r}", $"A TELA É DE {r} HZ");
        return null;
    }

    /// <summary>Linhas para o resumo da partida, com a evidência (quanto tempo cada regra valeu).</summary>
    public IReadOnlyList<string> Summary()
    {
        var lines = new List<string>();
        if (evaluations > 0)
        {
            foreach (var (kind, n) in counts.OrderByDescending(kv => kv.Value))
            {
                var share = (double)n / evaluations;
                if (share >= SummaryShare)
                    lines.Add($"{Describe(kind)} em {share:P0} do tempo".Replace(" %", "%"));
            }
        }
        if (lines.Count == 0)
            lines.Add("Sem gargalo claro");
        if (refreshHz is { } cur && maxRefreshHz is { } max && max > cur)
            lines.Add($"Monitor em {cur} Hz, aceita {max} Hz: dá para subir nas configurações de vídeo do Windows");
        return lines;
    }

    private static string Describe(Bottleneck kind) => kind switch
    {
        Bottleneck.TermicoGpu => "GPU perto do limite de temperatura",
        Bottleneck.TermicoCpu => "CPU perto do limite de temperatura",
        Bottleneck.Vram => "VRAM cheia",
        Bottleneck.Gpu => "Limitado pela GPU",
        Bottleneck.Cpu => "Limitado pela CPU",
        Bottleneck.Ram => "RAM cheia",
        Bottleneck.FpsTravado => "FPS travado (limite ou V-Sync)",
        _ => "FPS acima do que o monitor mostra",
    };
}
