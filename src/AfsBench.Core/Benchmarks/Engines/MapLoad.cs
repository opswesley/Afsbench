// Adaptado de ResetExplode (MIT): MemoryBench.cs (MeasureLoading, o "carregamento de mapa").
// Mudanças: pasta escolhida pelo AfsBench (não a temporária), só apaga os próprios arquivos, motor de benchmark com
// passadas, tamanhos trocáveis nos testes.
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AfsBench.Core.Benchmarks.Engines;

public sealed record MapLoadResult(double PackMBs, double SmallFilesMBs, double FilesPerSec, double Seconds);

/// <summary>
/// "Tela de carregamento": um pacote de 512 MB (o mapa) e mil arquivos de 64 KB (texturas, sons, scripts), lidos sem
/// o cache do Windows. O pacote em sequência e os arquivos pequenos com 8 threads, como as engines modernas. Antes de
/// medir os pequenos, uma leitura que não conta: o antivírus verifica cada arquivo novo na primeira vez, coisa que num
/// jogo instalado já aconteceu. A nota é o tempo total, em segundos (menos é melhor).
/// </summary>
public static class MapLoad
{
    private const int NoBuffering = 0x20000000; // FILE_FLAG_NO_BUFFERING (Windows); em outro sistema é ignorado

    public static unsafe MapLoadResult Run(string dir, long packBytes, int assetCount, int assetBytes, CancellationToken ct)
    {
        Directory.CreateDirectory(dir);
        var pack = Path.Combine(dir, "mapa.pak");
        var assets = Enumerable.Range(0, assetCount).Select(i => Path.Combine(dir, $"asset{i:D4}.dat")).ToArray();
        try
        {
            // 1) Preparação (escrita): não conta na nota.
            var block = new byte[4 << 20];
            new Random(7).NextBytes(block); // dados que não comprimem
            using (var fs = new FileStream(pack, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.WriteThrough))
                for (long w = 0; w < packBytes && !ct.IsCancellationRequested; w += block.Length)
                    fs.Write(block, 0, (int)Math.Min(block.Length, packBytes - w));
            foreach (var a in assets)
            {
                ct.ThrowIfCancellationRequested();
                File.WriteAllBytes(a, block.AsSpan(0, assetBytes).ToArray());
            }
            ct.ThrowIfCancellationRequested();

            // 2) Pacote em sequência, sem cache (o buffer precisa ser alinhado).
            const int chunk = 4 << 20;
            var mem = NativeMemory.AlignedAlloc(chunk, 4096);
            double packSeconds;
            try
            {
                var buf = new Span<byte>(mem, chunk);
                var sw = Stopwatch.StartNew();
                using (var h = File.OpenHandle(pack, FileMode.Open, FileAccess.Read, FileShare.Read, (FileOptions)NoBuffering))
                    for (long off = 0; off < packBytes && !ct.IsCancellationRequested; off += chunk)
                        RandomAccess.Read(h, buf, off);
                packSeconds = sw.Elapsed.TotalSeconds;
            }
            finally
            {
                NativeMemory.AlignedFree(mem);
            }
            ct.ThrowIfCancellationRequested();

            // 3) Arquivos pequenos: uma passada que não conta (antivírus) e a que conta.
            ReadAssets(assets, assetBytes, 8, ct);
            var small = Stopwatch.StartNew();
            ReadAssets(assets, assetBytes, 8, ct);
            var smallSeconds = small.Elapsed.TotalSeconds;
            ct.ThrowIfCancellationRequested();

            return new MapLoadResult(packBytes / 1048576.0 / packSeconds, (double)assetCount * assetBytes / 1048576.0 / smallSeconds,
                assetCount / smallSeconds, packSeconds + smallSeconds);
        }
        finally
        {
            // Só o que o teste criou: nunca apaga outra coisa na pasta.
            TryDelete(pack);
            foreach (var a in assets)
                TryDelete(a);
            try
            {
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                    Directory.Delete(dir);
            }
            catch (IOException) { }
        }
    }

    private static unsafe void ReadAssets(string[] files, int bytes, int threads, CancellationToken ct) =>
        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, t =>
        {
            var mem = NativeMemory.AlignedAlloc((nuint)bytes, 4096);
            try
            {
                var buf = new Span<byte>(mem, bytes);
                for (var i = t; i < files.Length && !ct.IsCancellationRequested; i += threads)
                {
                    using var h = File.OpenHandle(files[i], FileMode.Open, FileAccess.Read, FileShare.Read, (FileOptions)NoBuffering);
                    RandomAccess.Read(h, buf, 0);
                }
            }
            finally
            {
                NativeMemory.AlignedFree(mem);
            }
        });

    private static void TryDelete(string file)
    {
        try { File.Delete(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Motor do benchmark de carregamento. Espaço livre conferido antes; descanso entre passadas como no disco.</summary>
public sealed class MapLoadEngine(string dir, long packBytes = 512L << 20, int assetCount = 1000, int assetBytes = 64 << 10) : IBenchmarkEngine
{
    private int passes;

    public TimeSpan Rest { get; init; } = TimeSpan.FromSeconds(10);

    public string? Prepare(CancellationToken ct)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(dir));
            var need = packBytes + (long)assetCount * assetBytes + (512L << 20);
            if (root is null || new DriveInfo(root).TotalFreeSpace < need)
                return $"Pouco espaço livre nessa unidade: o teste precisa de {need >> 20} MB.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return "Não foi possível ler o espaço livre: " + ex.Message;
        }
        return null;
    }

    public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct)
    {
        if (passes++ > 0 && ct.WaitHandle.WaitOne(Rest))
            ct.ThrowIfCancellationRequested();
        var r = MapLoad.Run(dir, packBytes, assetCount, assetBytes, ct);
        return new BenchmarkPass(r.Seconds, new Dictionary<string, double>
        {
            ["Pacote do mapa (MB/s)"] = r.PackMBs,
            ["Arquivos pequenos (MB/s)"] = r.SmallFilesMBs,
            ["Arquivos por segundo"] = r.FilesPerSec,
        });
    }

    public void Dispose() { }
}
