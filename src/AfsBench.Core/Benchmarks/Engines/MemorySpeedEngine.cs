using AfsBench.Core.Testing;

namespace AfsBench.Core.Benchmarks.Engines;

/// <summary>
/// Banda e latência da memória como benchmark: usa a mesma medição de Testes > Memória RAM (<see cref="MemorySpeed"/>).
/// Cada passada é uma medição inteira (tamanho fixo, uns 2 s), não um tempo: o tempo da definição é só a estimativa.
/// Banda: a nota é a leitura (o número que os programas de memória mostram como "banda"); escrita e cópia vão nos detalhes.
/// </summary>
public sealed class MemorySpeedEngine : IBenchmarkEngine
{
    public const string ReadKey = "Leitura (GB/s)";
    public const string WriteKey = "Escrita (GB/s)";
    public const string CopyKey = "Cópia (GB/s)";

    private readonly Func<CancellationToken, BenchmarkPass> measure;

    private MemorySpeedEngine(Func<CancellationToken, BenchmarkPass> measure) => this.measure = measure;

    /// <param name="measure">Só para testes: no lugar da medição de verdade.</param>
    public static MemorySpeedEngine Bandwidth(Func<CancellationToken, (double Read, double Write, double Copy)>? measure = null)
    {
        // A medição reserva 2 GB a cada passada: devolve logo, para não acumular entre passadas.
        measure ??= ct =>
        {
            try { return MemorySpeed.MeasureBandwidth(ct); }
            finally { GC.Collect(); }
        };
        return new(ct =>
        {
            var (read, write, copy) = measure(ct);
            ct.ThrowIfCancellationRequested();
            return new BenchmarkPass(Valid(read), new Dictionary<string, double>
            {
                [ReadKey] = read,
                [WriteKey] = Valid(write),
                [CopyKey] = Valid(copy),
            });
        });
    }

    /// <param name="measure">Só para testes: no lugar da medição de verdade.</param>
    public static MemorySpeedEngine Latency(Func<CancellationToken, double>? measure = null)
    {
        measure ??= ct => MemorySpeed.MeasureLatencyNs(ct);
        return new(ct =>
        {
            var ns = measure(ct);
            ct.ThrowIfCancellationRequested();
            return new BenchmarkPass(Valid(ns));
        });
    }

    public string? Prepare(CancellationToken ct) => null;

    public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct) => measure(ct);

    /// <summary>Devolve ao Windows a memória usada (senão o programa fica com ~2,5 GB parados).</summary>
    public void Dispose() => MemorySpeed.ReleaseMemory();

    private static double Valid(double value) => double.IsFinite(value) && value > 0
        ? value
        : throw new BenchmarkUnavailableException("A medição da memória deu um valor impossível.");
}
