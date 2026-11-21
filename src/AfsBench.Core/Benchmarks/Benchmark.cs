namespace AfsBench.Core.Benchmarks;

public enum BenchmarkPart { Cpu, Gpu, Disco }

/// <summary>
/// Um benchmark com configuração fixa. O <see cref="Id"/> leva a versão do teste: se a carga mudar, o id muda e o
/// histórico antigo fica separado (nota de versões diferentes não se compara).
/// </summary>
/// <param name="Unit">Como a nota é lida ("pontos", "FPS").</param>
public sealed record BenchmarkDefinition(
    string Id, string Name, string Config, string Description, BenchmarkPart Part, string Unit,
    TimeSpan Warmup, TimeSpan Pass, int Passes = 3, bool LowerIsBetter = false)
{
    /// <summary>Testes de disco rodam na unidade escolhida (HD, SSD, externo); a comparação só junta a mesma unidade.</summary>
    public bool UsesDrive => Part == BenchmarkPart.Disco;

    public bool UsesGpu => Part == BenchmarkPart.Gpu;
    public bool HeatsCpu => Part == BenchmarkPart.Cpu;

    /// <summary>Tempo aproximado do teste inteiro (aquecimento + passadas).</summary>
    public TimeSpan Estimated => Warmup + Pass * Passes;
}

/// <summary>Os seis testes, sempre na mesma configuração (desenho: docs/superpowers/specs/2026-11-15-benchmarks-design.md).</summary>
public static class BenchmarkCatalog
{
    private static readonly TimeSpan Warm = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Pass = TimeSpan.FromSeconds(30);

    public static readonly BenchmarkDefinition CpuMulti = new("cpu-render-multi-v1", "Processador: todos os núcleos",
        "Render 960x540, todas as threads", "Desenha uma cena com raios de luz usando todos os núcleos, como o Cinebench.",
        BenchmarkPart.Cpu, "pontos", Warm, Pass);

    public static readonly BenchmarkDefinition CpuSingle = new("cpu-render-single-v1", "Processador: um núcleo",
        "Render 960x540, 1 thread", "A mesma cena com um núcleo só: mostra a força de cada núcleo, que pesa muito em jogo.",
        BenchmarkPart.Cpu, "pontos", Warm, Pass);

    public static readonly BenchmarkDefinition CpuGame = new("cpu-jogo-v1", "Processador em jogo",
        "30 mil unidades simuladas", "Simula o trabalho de processador de um jogo (física, colisão, personagens): mostra quantos quadros o processador aguenta.",
        BenchmarkPart.Cpu, "FPS", Warm, Pass);

    public static readonly BenchmarkDefinition GpuScene = new("gpu-cena-v1", "Placa de vídeo: cena de jogo",
        "1920x1080, DirectX 11", "Uma cena 3D parecida com jogo (terreno, árvores, sombras, água).",
        BenchmarkPart.Gpu, "pontos", Warm, Pass);

    public static readonly BenchmarkDefinition GpuRt = new("gpu-rt-v1", "Placa de vídeo: ray tracing",
        "1920x1080, preset Alto, DirectX 12", "Iluminação por raios (sombras, reflexos), usando os núcleos de ray tracing da placa.",
        BenchmarkPart.Gpu, "pontos", Warm, Pass);

    public static readonly BenchmarkDefinition Disk = new("disco-v1", "Disco do sistema",
        "Arquivo de 1 GB, sem cache do Windows", "Leitura e escrita em sequência (arquivos grandes) e aleatória (muitos arquivos pequenos).",
        BenchmarkPart.Disco, "pontos", TimeSpan.Zero, TimeSpan.FromSeconds(27));

    public static readonly BenchmarkDefinition MapLoad = new("carregamento-v1", "Carregamento de jogo",
        "Mapa de 512 MB e mil arquivos pequenos, sem cache do Windows",
        "Quanto tempo uma tela de carregamento leva neste disco: um pacote grande e mil arquivos pequenos (texturas, sons). Menos é melhor.",
        BenchmarkPart.Disco, "s", TimeSpan.Zero, TimeSpan.FromSeconds(20), LowerIsBetter: true);

    public static IReadOnlyList<BenchmarkDefinition> All { get; } = [CpuMulti, CpuSingle, CpuGame, GpuScene, GpuRt, Disk, MapLoad];

    public static BenchmarkDefinition? Find(string id) => All.FirstOrDefault(d => d.Id == id);
}

/// <summary>Resultado de uma passada: a nota e números extras para mostrar (ex.: "Leitura sequencial (MB/s)").</summary>
public sealed record BenchmarkPass(double Score, IReadOnlyDictionary<string, double>? Details = null);

/// <summary>
/// Um motor de benchmark. <see cref="Prepare"/> abre o que for preciso (janela da GPU, arquivo do disco) e
/// <see cref="RunPass"/> roda uma passada pelo tempo pedido. Roda numa thread própria; o cancelamento tem de ser
/// atendido em menos de 1 s (a guarda de segurança depende disso).
/// </summary>
public interface IBenchmarkEngine : IDisposable
{
    /// <summary>Prepara o teste; devolve null ou o motivo de não dar para rodar neste PC.</summary>
    string? Prepare(CancellationToken ct);

    BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct);

    /// <summary>Placa de vídeo usada (testes de GPU), para o histórico.</summary>
    string? Adapter => null;
}
