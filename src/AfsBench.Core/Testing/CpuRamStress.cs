// Adaptado de ResetExplode (MIT): StressTester.cs
// Mudanças: orçamento de RAM com folga mínima (RamBudget), número de threads configurável, interface ICpuRamLoad.
namespace AfsBench.Core.Testing;

/// <summary>
/// Carga sintética de CPU (uma thread por núcleo lógico) e/ou RAM (grava padrões e confere, contando erros).
/// </summary>
/// <param name="availableMemoryBytes">Memória física livre agora (vem do Windows).</param>
/// <param name="cpuThreads">Threads de CPU; null = todos os núcleos lógicos.</param>
public sealed class CpuRamStress(Func<long> availableMemoryBytes, int? cpuThreads = null) : ICpuRamLoad
{
    private const int ChunkLongs = 16 * 1024 * 1024; // 128 MB por bloco
    private CancellationTokenSource? cts;
    private readonly List<Thread> threads = [];
    private long memErrors;
    private long memPasses;
    private long memAllocated;

    public bool Running => cts is not null;
    public long MemoryErrors => Interlocked.Read(ref memErrors);
    public long MemoryPasses => Interlocked.Read(ref memPasses);
    public long MemoryAllocatedBytes => Interlocked.Read(ref memAllocated);

    /// <summary>Tamanho do bloco de RAM; menor nos testes automáticos.</summary>
    public int ChunkSizeLongs { get; init; } = ChunkLongs;

    public void Start(bool cpu, bool ram)
    {
        if (Running)
            return;
        cts = new CancellationTokenSource();
        var token = cts.Token;
        Interlocked.Exchange(ref memErrors, 0);
        Interlocked.Exchange(ref memPasses, 0);
        Interlocked.Exchange(ref memAllocated, 0);

        var count = cpuThreads ?? Environment.ProcessorCount;
        // Com RAM ativa, reserva uma thread para o teste de memória.
        if (cpu && ram && count > 1)
            count--;

        if (cpu)
            for (var i = 0; i < count; i++)
            {
                var seed = i;
                StartThread(() => CpuWorker(token, seed), $"Estresse CPU {seed}");
            }

        if (ram)
        {
            var bytes = RamBudget.Compute(availableMemoryBytes());
            StartThread(() => RamWorker(token, bytes), "Estresse RAM");
        }
    }

    public void Stop()
    {
        if (cts is null)
            return;
        cts.Cancel();
        foreach (var t in threads)
            t.Join(3000);
        threads.Clear();
        cts.Dispose();
        cts = null;
        GC.Collect();
    }

    private void StartThread(ThreadStart body, string name)
    {
        // BelowNormal: núcleos continuam em 100%, mas a interface e o monitoramento seguem respondendo.
        var t = new Thread(body) { IsBackground = true, Name = name, Priority = ThreadPriority.BelowNormal };
        threads.Add(t);
        t.Start();
    }

    private static void CpuWorker(CancellationToken token, int seed)
    {
        // Mistura ponto flutuante (FMA, raiz, seno) e inteiros sobre um buffer que cabe no cache L1/L2.
        var buf = new double[4096];
        for (var i = 0; i < buf.Length; i++)
            buf[i] = i + seed + 1;
        var x = (ulong)(seed + 1) * 0x9E3779B97F4A7C15UL;

        while (!token.IsCancellationRequested)
        {
            for (var rep = 0; rep < 64; rep++)
            {
                for (var i = 0; i < buf.Length; i++)
                {
                    var v = buf[i];
                    v = Math.FusedMultiplyAdd(v, 1.0000001, 0.5);
                    v = Math.Sqrt(v * v + 1.0) + Math.Sin(v) * 1e-3;
                    buf[i] = v > 1e12 ? i + 1 : v;
                    x ^= x << 13; x ^= x >> 7; x ^= x << 17;
                }
            }
            if (x == 0)
                buf[0] = 0; // impede o compilador de eliminar o cálculo
        }
    }

    private void RamWorker(CancellationToken token, long totalBytes)
    {
        var chunks = new List<long[]>();
        try
        {
            long allocated = 0;
            var chunkBytes = ChunkSizeLongs * 8L;
            try
            {
                while (allocated + chunkBytes <= totalBytes && !token.IsCancellationRequested)
                {
                    chunks.Add(new long[ChunkSizeLongs]);
                    allocated += chunkBytes;
                }
            }
            catch (OutOfMemoryException)
            {
                // Segue com o que conseguiu.
            }
            Interlocked.Exchange(ref memAllocated, allocated);
            if (chunks.Count == 0)
                return;

            ulong pass = 0;
            while (!token.IsCancellationRequested)
            {
                pass++;
                var pattern = unchecked((long)(pass * 0x9E3779B97F4A7C15UL));
                foreach (var c in chunks)
                {
                    for (var i = 0; i < c.Length; i++)
                        c[i] = pattern ^ i;
                    if (token.IsCancellationRequested)
                        return;
                }
                foreach (var c in chunks)
                {
                    long errs = 0;
                    for (var i = 0; i < c.Length; i++)
                        if (c[i] != (pattern ^ i))
                            errs++;
                    if (errs > 0)
                        Interlocked.Add(ref memErrors, errs);
                    if (token.IsCancellationRequested)
                        return;
                }
                Interlocked.Increment(ref memPasses);
            }
        }
        finally
        {
            chunks.Clear();
        }
    }
}
