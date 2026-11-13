// Adaptado de ResetExplode (MIT): StressTester.cs
// Mudanças: orçamento de RAM com folga mínima (RamBudget), número de threads configurável, interface ICpuRamLoad,
// modo extremo (AVX2/FMA com conferência de resultado) escrito para o AfsBench.
using System.Runtime.Intrinsics;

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
    private long cpuErrors;
    private long cpuChecks;
    private double reference;

    public bool Running => cts is not null;
    public long CpuErrors => Interlocked.Read(ref cpuErrors);
    /// <summary>Quantas conferências de cálculo já rodaram (modo extremo).</summary>
    public long CpuChecks => Interlocked.Read(ref cpuChecks);
    public long MemoryErrors => Interlocked.Read(ref memErrors);
    public long MemoryPasses => Interlocked.Read(ref memPasses);
    public long MemoryAllocatedBytes => Interlocked.Read(ref memAllocated);

    /// <summary>Tamanho do bloco de RAM; menor nos testes automáticos.</summary>
    public int ChunkSizeLongs { get; init; } = ChunkLongs;

    public void Start(bool cpu, bool ram, CpuMode mode = CpuMode.Normal)
    {
        if (Running)
            return;
        cts = new CancellationTokenSource();
        var token = cts.Token;
        Interlocked.Exchange(ref memErrors, 0);
        Interlocked.Exchange(ref memPasses, 0);
        Interlocked.Exchange(ref memAllocated, 0);
        Interlocked.Exchange(ref cpuErrors, 0);
        Interlocked.Exchange(ref cpuChecks, 0);
        reference = CheckBlock();

        var count = cpuThreads ?? Environment.ProcessorCount;
        // Com RAM ativa, reserva uma thread para o teste de memória.
        if (cpu && ram && count > 1)
            count--;

        if (cpu)
            for (var i = 0; i < count; i++)
            {
                var seed = i;
                if (mode == CpuMode.Extremo)
                    StartThread(() => ExtremeWorker(token, seed), $"Estresse CPU extremo {seed}");
                else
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

    /// <summary>
    /// Conta de referência: uma cadeia fixa de FMAs vetoriais. FMA tem arredondamento exato definido pelo
    /// padrão IEEE, então o resultado é sempre o mesmo num processador estável. Se mudar sob carga, o
    /// processador errou a conta (sinal clássico de instabilidade: pouca voltagem, calor, overclock).
    /// </summary>
    public static double CheckBlock()
    {
        var x = Vector256.Create(1.0, 1.25, 1.5, 1.75);
        var m = Vector256.Create(0.999999);
        var c = Vector256.Create(1e-6);
        for (var i = 0; i < 200_000; i++)
            x = Vector256.FusedMultiplyAdd(x, m, c);
        return Vector256.Sum(x);
    }

    private void ExtremeWorker(CancellationToken token, int seed)
    {
        // 8 cadeias independentes de FMA de 256 bits deixam as unidades AVX2 ocupadas o tempo todo
        // (é o que mais aquece e puxa consumo, como Linpack/Prime95). Os valores convergem e não estouram.
        var m = Vector256.Create(0.9999999);
        var c = Vector256.Create(1e-7);
        Vector256<double> a0 = Vector256.Create(1.0 + seed), a1 = a0 + Vector256<double>.One, a2 = a1 + Vector256<double>.One,
            a3 = a2 + Vector256<double>.One, a4 = a3 + Vector256<double>.One, a5 = a4 + Vector256<double>.One,
            a6 = a5 + Vector256<double>.One, a7 = a6 + Vector256<double>.One;

        while (!token.IsCancellationRequested)
        {
            for (var i = 0; i < 2_000_000; i++)
            {
                a0 = Vector256.FusedMultiplyAdd(a0, m, c); a1 = Vector256.FusedMultiplyAdd(a1, m, c);
                a2 = Vector256.FusedMultiplyAdd(a2, m, c); a3 = Vector256.FusedMultiplyAdd(a3, m, c);
                a4 = Vector256.FusedMultiplyAdd(a4, m, c); a5 = Vector256.FusedMultiplyAdd(a5, m, c);
                a6 = Vector256.FusedMultiplyAdd(a6, m, c); a7 = Vector256.FusedMultiplyAdd(a7, m, c);
            }

            if (CheckBlock() != reference)
                Interlocked.Increment(ref cpuErrors);
            Interlocked.Increment(ref cpuChecks);
        }

        // Impede o compilador de descartar as contas.
        if (Vector256.Sum(a0 + a1 + a2 + a3 + a4 + a5 + a6 + a7) == double.MinValue)
            Interlocked.Increment(ref cpuErrors);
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
