using System.Diagnostics;

namespace AfsBench.Core.Testing;

public sealed record MemoryCheckProgress(int Pass, int TotalPasses, string PatternName, double Fraction, long Errors, long TestedBytes)
{
    /// <summary>Número do padrão de agora, de 1 a 5.</summary>
    public int Pattern { get; init; }

    /// <summary>Quanto do padrão de agora já foi gravado e relido, de 0 a 1.</summary>
    public double PatternFraction { get; init; } = 1;

    /// <summary>Bytes já gravados e relidos desde o começo (todos os padrões e passadas somados).</summary>
    public long CheckedBytes { get; init; }

    /// <summary>Tempo desde que a memória foi reservada (sem contar a reserva).</summary>
    public TimeSpan Elapsed { get; init; }
}

public sealed record MemoryErrorInfo(int Pass, string Pattern, long Offset, long Expected, long Actual);

public sealed record MemoryCheckResult(
    long TestedBytes, int PassesDone, int TotalPasses, long Errors, IReadOnlyList<MemoryErrorInfo> FirstErrors, bool Cancelled, TimeSpan Duration);

/// <summary>
/// Teste completo de RAM (estilo MemTest, dentro do Windows): grava padrões na maior parte da memória livre,
/// relê e confere. Feito para conferir memória nova ou usada, não para live (é longo).
/// Limitação: só testa a memória que o Windows deixa livre; para 100% use um MemTest86 em pendrive.
/// </summary>
public sealed class MemoryCheck(Func<long> availableMemoryBytes)
{
    /// <summary>Sempre deixa esta memória para o Windows não travar.</summary>
    public const long LeaveFreeBytes = 2L << 30;
    public const int MaxRecordedErrors = 20;

    public static readonly IReadOnlyList<string> PatternNames =
        ["Zeros e uns", "Xadrez", "Bits andando", "Endereço", "Aleatório"];

    /// <summary>O que cada padrão faz, em palavras simples (na mesma ordem de <see cref="PatternNames"/>).</summary>
    public static readonly IReadOnlyList<string> PatternDescriptions =
    [
        "grava tudo 0 e depois tudo 1",
        "bits alternados, vizinhos diferentes",
        "um 1 que passa por cada posição",
        "cada pedaço guarda o próprio endereço",
        "números sorteados e conferidos",
    ];

    /// <summary>De quanto em quanto tempo avisa o andamento dentro de um padrão (o fim de cada padrão sempre avisa).</summary>
    public TimeSpan ReportEvery { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Tamanho de cada bloco testado (menor nos testes automáticos).</summary>
    public long ChunkBytes { get; init; } = 64L << 20;

    /// <summary>Só para testes: altera o bloco depois de gravado (simula defeito).</summary>
    public Action<long[], int>? AfterWrite { get; init; }

    public static long Budget(long availableBytes) => Math.Max(0, availableBytes - LeaveFreeBytes);

    public Task<MemoryCheckResult> RunAsync(int passes, IProgress<MemoryCheckProgress>? progress, CancellationToken ct, long? bytesOverride = null) =>
        Task.Run(() => Run(passes, progress, ct, bytesOverride), CancellationToken.None);

    private MemoryCheckResult Run(int passes, IProgress<MemoryCheckProgress>? progress, CancellationToken ct, long? bytesOverride)
    {
        var started = DateTime.UtcNow;
        var budget = bytesOverride ?? Budget(availableMemoryBytes());
        var chunkLongs = (int)(ChunkBytes / 8);
        var chunks = new List<long[]>();
        long errors = 0;
        var recorded = new List<MemoryErrorInfo>();
        var passesDone = 0;

        try
        {
            try
            {
                while ((chunks.Count + 1) * ChunkBytes <= budget && !ct.IsCancellationRequested)
                    chunks.Add(GC.AllocateUninitializedArray<long>(chunkLongs));
            }
            catch (OutOfMemoryException)
            {
                // Testa o que conseguiu alocar.
            }
            var tested = chunks.Count * ChunkBytes;
            var clock = Stopwatch.StartNew();
            var every = (long)ReportEvery.TotalMilliseconds;
            long lastReport = 0;
            long steps = 0; // blocos gravados + blocos relidos, desde o começo
            var stepsPerPattern = Math.Max(1, 2L * chunks.Count);
            var total = passes * PatternNames.Count;
            MemoryCheckProgress Progress(int pass, int p, long done) => new(pass, passes, PatternNames[p],
                ((pass - 1) * PatternNames.Count + p + done / (double)stepsPerPattern) / total, Interlocked.Read(ref errors), tested)
            {
                Pattern = p + 1,
                PatternFraction = done / (double)stepsPerPattern,
                CheckedBytes = Interlocked.Read(ref steps) * ChunkBytes / 2,
                Elapsed = clock.Elapsed,
            };
            progress?.Report(Progress(1, 0, 0));

            for (var pass = 1; pass <= passes && !ct.IsCancellationRequested; pass++)
            {
                for (var p = 0; p < PatternNames.Count && !ct.IsCancellationRequested; p++)
                {
                    var pattern = p;
                    var currentPass = pass;
                    var salt = (ulong)pass * 0x9E3779B97F4A7C15UL;
                    long patternSteps = 0;
                    // Aviso no meio do padrão, no máximo um a cada ReportEvery (só uma das threads ganha a vez).
                    void Step()
                    {
                        Interlocked.Increment(ref steps);
                        var done = Interlocked.Increment(ref patternSteps);
                        if (progress is null || done >= stepsPerPattern)
                            return;
                        var now = clock.ElapsedMilliseconds;
                        var last = Interlocked.Read(ref lastReport);
                        if (now - last >= every && Interlocked.CompareExchange(ref lastReport, now, last) == last)
                            progress.Report(Progress(currentPass, pattern, done));
                    }

                    Parallel.For(0, chunks.Count, new ParallelOptions { CancellationToken = CancellationToken.None }, (c, state) =>
                    {
                        if (ct.IsCancellationRequested) { state.Stop(); return; }
                        var chunk = chunks[c];
                        for (var i = 0; i < chunk.Length; i++)
                            chunk[i] = Value(pattern, salt, c, i, chunk.Length);
                        AfterWrite?.Invoke(chunk, pattern);
                        Step();
                    });

                    Parallel.For(0, chunks.Count, new ParallelOptions { CancellationToken = CancellationToken.None }, (c, state) =>
                    {
                        if (ct.IsCancellationRequested) { state.Stop(); return; }
                        var chunk = chunks[c];
                        long local = 0;
                        for (var i = 0; i < chunk.Length; i++)
                        {
                            var expected = Value(pattern, salt, c, i, chunk.Length);
                            if (chunk[i] == expected)
                                continue;
                            local++;
                            lock (recorded)
                                if (recorded.Count < MaxRecordedErrors)
                                    recorded.Add(new MemoryErrorInfo(pass, PatternNames[pattern], ((long)c * chunk.Length + i) * 8, expected, chunk[i]));
                        }
                        if (local > 0)
                            Interlocked.Add(ref errors, local);
                        Step();
                    });

                    if (!ct.IsCancellationRequested)
                        progress?.Report(Progress(pass, pattern, stepsPerPattern));
                }
                if (!ct.IsCancellationRequested)
                    passesDone = pass;
            }

            return new MemoryCheckResult(tested, passesDone, passes, errors, recorded.OrderBy(e => e.Offset).ToList(),
                ct.IsCancellationRequested, DateTime.UtcNow - started);
        }
        finally
        {
            chunks.Clear();
            MemorySpeed.ReleaseMemory();
        }
    }

    private static long Value(int pattern, ulong salt, int chunk, int index, int chunkLength)
    {
        var global = (long)chunk * chunkLength + index;
        return pattern switch
        {
            0 => (salt & 1) == 0 ? (index & 1) == 0 ? 0L : -1L : (index & 1) == 0 ? -1L : 0L,
            1 => (index & 1) == 0 ? unchecked((long)0xAAAAAAAAAAAAAAAAUL) : 0x5555555555555555L,
            2 => 1L << (int)((global + (long)(salt & 63)) & 63),
            3 => global ^ (long)salt,
            _ => Mix((ulong)global ^ salt),
        };
    }

    private static long Mix(ulong x)
    {
        x ^= x >> 33; x *= 0xFF51AFD7ED558CCDUL;
        x ^= x >> 33; x *= 0xC4CEB9FE1A85EC53UL;
        x ^= x >> 33;
        return unchecked((long)x);
    }
}
