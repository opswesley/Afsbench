namespace AfsBench.Core.Games;

public enum Bottleneck { TermicoGpu, TermicoCpu, Vram, Gpu, Cpu, Ram, FpsTravado, AcimaDoMonitor }

/// <summary>Uma leitura dos sensores. Ausente = null (não entra nas médias).</summary>
/// <param name="CpuMaxCore">Uso do núcleo mais ocupado (a thread principal do jogo costuma morar nele).</param>
/// <param name="At">Hora da leitura; sem hora, conta como 1 s depois da anterior.</param>
public sealed record BottleneckSample(
    double? Fps, double? GpuLoad, double? CpuMaxCore, double? VramPercent, double? RamPercent,
    double? GpuTemp, double? CpuTemp, double GpuLimitC, double CpuLimitC, double? CpuLoad = null,
    string? BusiestCore = null, bool? GpuThermalThrottle = null, DateTimeOffset? At = null, bool? GpuPowerLimited = null);

/// <summary>O que aparece no overlay: título grande e linha de baixo.</summary>
public sealed record BottleneckVerdict(Bottleneck Kind, string Title, string Detail)
{
    public bool IsThermal => Kind is Bottleneck.TermicoGpu or Bottleneck.TermicoCpu;
}

/// <summary>
/// Gargalo por regras fixas, sem IA (tabela em docs/superpowers/plans/2026-11-14-fase5c-gargalo.md).
/// Olha os últimos 10 s (pelo relógio, vale para qualquer intervalo dos sensores); o aviso só muda depois de
/// 2 s com a mesma conclusão, para não piscar.
/// </summary>
/// <param name="desktopRefreshHz">Hz escolhido no Windows; sem ele, vale o do jogo.</param>
public sealed class BottleneckAnalyzer(int? refreshHz, int? maxRefreshHz, int? desktopRefreshHz = null)
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);
    // Conclusão só com pelo menos 4 s de leituras (e 3 leituras), e troca de conclusão só depois de 2 s iguais.
    public static readonly TimeSpan MinSpan = TimeSpan.FromSeconds(4);
    public const int MinSamples = 3;
    public static readonly TimeSpan StableFor = TimeSpan.FromSeconds(2);
    // Buraco maior que isso (jogo pausado, sensores parados) não conta como tempo de gargalo no resumo.
    private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(5);
    private const double SummaryShare = 0.30;

    private readonly Queue<(DateTimeOffset At, BottleneckSample Sample)> window = new();
    private readonly Dictionary<Bottleneck, double> seconds = [];
    private double evaluatedSeconds;
    private int evaluations;
    private DateTimeOffset? lastAt;
    private BottleneckVerdict? candidate;
    private DateTimeOffset candidateSince;

    public BottleneckVerdict? Current { get; private set; }

    public void Add(BottleneckSample sample)
    {
        var now = sample.At ?? (lastAt ?? DateTimeOffset.UnixEpoch) + TimeSpan.FromSeconds(1);
        // Relógio voltou (não deveria): recomeça a janela em vez de misturar leituras fora de ordem.
        if (lastAt is { } prev && now < prev)
            window.Clear();
        var gap = lastAt is { } p ? now - p : TimeSpan.FromSeconds(1);
        lastAt = now;
        window.Enqueue((now, sample));
        while (window.Peek().At <= now - Window)
            window.Dequeue();
        if (window.Count < MinSamples || now - window.Peek().At < MinSpan)
            return;

        var verdict = Classify();
        evaluations++;
        var weight = Math.Min(gap.TotalSeconds, MaxGap.TotalSeconds);
        evaluatedSeconds += weight;
        if (verdict is not null)
            seconds[verdict.Kind] = seconds.GetValueOrDefault(verdict.Kind) + weight;

        if (verdict != candidate)
        {
            candidate = verdict;
            candidateSince = now;
        }
        // A primeira conclusão aparece direto; trocar uma conclusão por outra pede 2 s iguais.
        if (Current is null && evaluations == 1 || now - candidateSince >= StableFor)
            Current = candidate;
    }

    private BottleneckVerdict? Classify()
    {
        double? Avg(Func<BottleneckSample, double?> f)
        {
            var v = window.Select(w => f(w.Sample)).OfType<double>().ToList();
            return v.Count == 0 ? null : v.Average();
        }

        double? Median(Func<BottleneckSample, double?> f)
        {
            var v = window.Select(w => f(w.Sample)).OfType<double>().Order().ToList();
            return v.Count == 0 ? null : v[v.Count / 2];
        }

        var gpuTemp = Avg(s => s.GpuTemp);
        var cpuTemp = Avg(s => s.CpuTemp);
        var vram = Avg(s => s.VramPercent);
        // Mediana: quedas rápidas de uso (OBS gravando, troca de cena) não escondem uma GPU no limite.
        var gpu = Median(s => s.GpuLoad);
        var throttle = window.Select(w => w.Sample.GpuThermalThrottle).OfType<bool>().ToList();
        var core = Avg(s => s.CpuMaxCore);
        var ram = Avg(s => s.RamPercent);
        var cpuTotal = Avg(s => s.CpuLoad);
        var fpsValues = window.Select(w => w.Sample.Fps).OfType<double>().ToList();
        var fps = fpsValues.Count == 0 ? (double?)null : fpsValues.Average();
        var last = window.Last().Sample;

        // Placa que informa o motivo do corte de clock (NVIDIA): vale o motivo real, não a temperatura.
        if (throttle.Count > 0)
        {
            if (throttle.Count(t => t) * 2 >= throttle.Count)
                return new(Bottleneck.TermicoGpu, "GPU ESQUENTANDO", "CORTANDO CLOCK · CONFIRA O COOLER");
        }
        else if (gpuTemp >= last.GpuLimitC - 5)
            return new(Bottleneck.TermicoGpu, "GPU ESQUENTANDO", "CONFIRA O COOLER");
        if (cpuTemp >= last.CpuLimitC - 5)
            return new(Bottleneck.TermicoCpu, "CPU ESQUENTANDO", "CONFIRA O COOLER");
        if (vram >= 97)
            return new(Bottleneck.Vram, "VRAM CHEIA", "BAIXE AS TEXTURAS");
        if (gpu >= 90)
        {
            // NVIDIA: a placa também diz se está segurando o clock no limite de energia (comum em placa de 8 pinos e notebook).
            var power = window.Select(w => w.Sample.GpuPowerLimited).OfType<bool>().ToList();
            return power.Count > 0 && power.Count(p => p) * 2 >= power.Count
                ? new(Bottleneck.Gpu, "LIMITADO PELA GPU", "NO LIMITE DE ENERGIA")
                : new(Bottleneck.Gpu, "LIMITADO PELA GPU", "A PLACA ESTÁ NO MÁXIMO");
        }
        // CPU: um núcleo quase no talo, ou o processador inteiro muito ocupado (jogos que espalham o trabalho em
        // várias threads e ports de console), com a placa de vídeo sobrando.
        if (gpu < 75 && core >= 85)
            return new(Bottleneck.Cpu, "LIMITADO PELA CPU", last.BusiestCore is { } name ? $"{name} NO MÁXIMO" : "UM NÚCLEO NO MÁXIMO");
        if (gpu < 75 && cpuTotal >= 65)
            return new(Bottleneck.Cpu, "LIMITADO PELA CPU", "PROCESSADOR TODO OCUPADO");
        // Placa sem leitura de uso: só um núcleo colado no máximo com FPS baixo vira veredito de CPU, e o texto
        // avisa que a placa não pôde ser conferida (pode ser a GPU também).
        if (gpu is null && core >= 95 && fps is < 45)
            return new(Bottleneck.Cpu, "LIMITADO PELA CPU", (last.BusiestCore is { } n2 ? $"{n2} NO MÁXIMO" : "UM NÚCLEO NO MÁXIMO") + " · SEM LEITURA DA PLACA");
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
        if (evaluatedSeconds > 0)
        {
            foreach (var (kind, n) in seconds.OrderByDescending(kv => kv.Value))
            {
                var share = n / evaluatedSeconds;
                if (share >= SummaryShare)
                    lines.Add($"{Describe(kind)} em {share:P0} do tempo".Replace(" %", "%"));
            }
        }
        if (lines.Count == 0)
            lines.Add("Sem gargalo claro");
        // Compara com o Hz do Windows, não o do jogo: se o próprio jogo baixou o Hz, a dica não serve.
        if ((desktopRefreshHz ?? refreshHz) is { } cur && maxRefreshHz is { } max && max > cur)
            lines.Add($"Monitor em {cur} Hz, aceita {max} Hz: dá para subir nas configurações de vídeo do Windows");
        return lines;
    }

    // Adaptado de ResetExplode (MIT): BottleneckAnalyzer.cs (Advice)
    /// <summary>O que fazer, em linguagem simples, para a aba Jogos e o histórico (não cabe no overlay).</summary>
    public static string Advice(Bottleneck kind) => kind switch
    {
        Bottleneck.TermicoGpu => "A placa de vídeo está quente a ponto de perder clock. Confira as ventoinhas, tire a poeira, " +
                                 "melhore a ventilação do gabinete e, em placa antiga, considere trocar a pasta térmica.",
        Bottleneck.TermicoCpu => "O processador está perto do limite de temperatura. Confira o cooler e a ventilação do gabinete, " +
                                 "limpe a poeira e veja se a pasta térmica não está velha.",
        Bottleneck.Vram => "A memória da placa de vídeo encheu, o que causa travadas. Baixe a qualidade das texturas ou a " +
                           "resolução, ou ative DLSS/FSR.",
        Bottleneck.Gpu => "Normal em jogo pesado: a placa de vídeo está sendo bem aproveitada. Para ganhar FPS, baixe a " +
                          "resolução ou a qualidade gráfica, ou ative DLSS/FSR.",
        Bottleneck.Cpu => "O processador não acompanha a placa de vídeo. Subir resolução ou gráficos quase não custa FPS. Para " +
                          "ganhar FPS, baixe opções que pesam na CPU (distância de visão, multidões, física), feche programas " +
                          "em segundo plano e confira se o XMP/EXPO da RAM está ligado na BIOS.",
        Bottleneck.Ram => "A memória RAM do sistema está quase cheia. Feche navegador e programas em segundo plano; se " +
                          "acontecer sempre, vale colocar mais RAM.",
        Bottleneck.FpsTravado => "O FPS está preso num valor fixo com a placa e o processador folgados: é o limite de FPS do " +
                                 "jogo, o V-Sync ou o limite do driver. Para medir o máximo, desligue o V-Sync e o limite.",
        _ => "O jogo faz mais quadros do que a tela mostra. Ligue o limite de FPS na taxa do monitor para a placa trabalhar " +
             "menos (mais silêncio e menos calor), ou use um monitor de taxa mais alta.",
    };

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
