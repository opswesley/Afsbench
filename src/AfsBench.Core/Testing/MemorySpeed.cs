// Adaptado de ResetExplode (MIT): MemoryBench.cs (parte da RAM)
// Mudanças: banda de escrita, tamanhos configuráveis, resultado único.
using System.Diagnostics;

namespace AfsBench.Core.Testing;

public sealed record MemorySpeedResult(double LatencyNs, double ReadGBs, double WriteGBs, double CopyGBs);

/// <summary>Velocidade da RAM: latência (ida e volta à memória) e banda de leitura, escrita e cópia com todos os núcleos.</summary>
public static class MemorySpeed
{
    public const long DefaultLatencyBytes = 256L << 20;  // bem maior que qualquer cache L3
    public const long DefaultBandwidthBytes = 1L << 30;

    public static Task<MemorySpeedResult> MeasureAsync(CancellationToken ct) => MeasureAsync(ct, null);

    /// <summary>RAM que fica livre para o Windows e os outros programas durante a medição.</summary>
    public const long KeepFreeBytes = 1L << 30;

    /// <summary>
    /// Mede com o tamanho que cabe na RAM livre agora (<paramref name="availableBytes"/>): a banda usa dois blocos de
    /// 1 GB e, com pouca memória livre, os blocos encolhem (até 256 MB) em vez de empurrar o PC para o disco.
    /// </summary>
    public static Task<MemorySpeedResult> MeasureAsync(CancellationToken ct, Func<long?>? availableBytes) => Task.Run(() =>
    {
        var bandwidth = BandwidthBytesFor(availableBytes?.Invoke());
        try { return Measure(ct, bandwidthBytes: bandwidth); }
        finally { ReleaseMemory(); }
    }, CancellationToken.None);

    /// <summary>Tamanho de cada bloco da banda para a RAM livre; erro se nem o mínimo cabe.</summary>
    public static long BandwidthBytesFor(long? available)
    {
        if (available is not { } free)
            return DefaultBandwidthBytes;
        var room = (free - KeepFreeBytes - DefaultLatencyBytes) / 2;
        if (room < MinBandwidthBytes)
            throw new InvalidOperationException("pouca RAM livre para medir (feche alguns programas)");
        return Math.Min(DefaultBandwidthBytes, room / (64L << 20) * (64L << 20));
    }

    public const long MinBandwidthBytes = 256L << 20;

    /// <summary>Devolve ao Windows a memória usada na medição (senão o programa fica com ~2,5 GB parados).</summary>
    public static void ReleaseMemory() =>
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);

    public static MemorySpeedResult Measure(CancellationToken ct, long latencyBytes = DefaultLatencyBytes,
        long bandwidthBytes = DefaultBandwidthBytes, int latencySteps = 20_000_000, int repeats = 3)
    {
        var latency = MeasureLatencyNs(ct, latencyBytes, latencySteps);
        var (read, write, copy) = MeasureBandwidth(ct, bandwidthBytes, repeats);
        return new MemorySpeedResult(latency, read, write, copy);
    }

    /// <summary>
    /// Percorre uma lista encadeada em ordem aleatória (um único ciclo). Cada leitura depende da anterior,
    /// então o processador não consegue adiantar: mede o tempo de ir até a RAM.
    /// Pública para o benchmark de latência (Benchmarks) medir só ela.
    /// </summary>
    public static double MeasureLatencyNs(CancellationToken ct, long bytes = DefaultLatencyBytes, int steps = 20_000_000)
    {
        var n = (int)(bytes / sizeof(long));
        var next = new long[n];
        var lines = n / 8; // saltos de 64 bytes: uma linha de cache diferente a cada leitura
        var order = new int[lines];
        for (var i = 0; i < lines; i++)
            order[i] = i;
        var rng = new Random(42);
        for (var i = lines - 1; i > 0; i--)
        {
            var j = rng.Next(i);
            (order[i], order[j]) = (order[j], order[i]);
        }
        for (var i = 0; i < lines; i++)
            next[order[i] * 8] = order[(i + 1) % lines] * 8;

        long p = 0;
        for (var i = 0; i < Math.Min(200_000, steps); i++)
            p = next[p];
        var sw = Stopwatch.StartNew();
        var done = 0;
        for (; done < steps; done++)
        {
            p = next[p];
            if ((done & 0xFFFFF) == 0 && ct.IsCancellationRequested)
                break;
        }
        GC.KeepAlive(p);
        return sw.Elapsed.TotalMilliseconds * 1e6 / Math.Max(1, done);
    }

    /// <summary>Banda com todos os núcleos (a melhor de <paramref name="repeats"/>). Pública para o benchmark de banda.</summary>
    public static (double Read, double Write, double Copy) MeasureBandwidth(CancellationToken ct, long bytes = DefaultBandwidthBytes, int repeats = 3)
    {
        var threads = Environment.ProcessorCount;
        var n = (int)(bytes / sizeof(long));
        var per = n / threads;
        var src = new long[n];
        var dst = new long[n];
        Parallel.For(0, threads, t => Array.Fill(src, t + 1, t * per, per));

        double bestRead = 0, bestWrite = 0, bestCopy = 0;
        for (var rep = 0; rep < repeats && !ct.IsCancellationRequested; rep++)
        {
            var sw = Stopwatch.StartNew();
            long total = 0;
            Parallel.For(0, threads, () => 0L, (t, _, acc) =>
            {
                var span = new ReadOnlySpan<long>(src, t * per, per);
                long s0 = 0, s1 = 0, s2 = 0, s3 = 0;
                for (var i = 0; i + 3 < span.Length; i += 4)
                {
                    s0 += span[i]; s1 += span[i + 1]; s2 += span[i + 2]; s3 += span[i + 3];
                }
                return acc + s0 + s1 + s2 + s3;
            }, acc => Interlocked.Add(ref total, acc));
            bestRead = Math.Max(bestRead, (double)per * threads * 8 / sw.Elapsed.TotalSeconds / 1e9);

            sw.Restart();
            Parallel.For(0, threads, t => Array.Fill(dst, rep + t, t * per, per));
            bestWrite = Math.Max(bestWrite, (double)per * threads * 8 / sw.Elapsed.TotalSeconds / 1e9);

            sw.Restart();
            Parallel.For(0, threads, t => Array.Copy(src, t * per, dst, t * per, per));
            // A cópia lê e escreve: conta os dois sentidos, como os benchmarks de memória fazem.
            bestCopy = Math.Max(bestCopy, 2.0 * per * threads * 8 / sw.Elapsed.TotalSeconds / 1e9);
            GC.KeepAlive(total);
        }
        return (bestRead, bestWrite, bestCopy);
    }
}
