// Adaptado de ResetExplode (MIT): StressTester.cs
// Mudanças: orçamento de RAM com folga mínima (RamBudget), número de threads configurável, interface ICpuRamLoad,
// modo extremo (AVX2/FMA com dados aleatórios no cache L1 e conferência de resultado) escrito para o AfsBench.
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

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
    private readonly Lock gate = new(); // Start e Stop podem vir de threads diferentes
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
        lock (gate)
            StartCore(cpu, ram, mode);
    }

    private void StartCore(bool cpu, bool ram, CpuMode mode)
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
        lock (gate)
            StopCore();
    }

    private void StopCore()
    {
        if (cts is null)
            return;
        cts.Cancel();
        // Um prazo só para todos (antes eram até 3 s por núcleo, um depois do outro).
        var deadline = Environment.TickCount64 + 3000;
        foreach (var t in threads)
            t.Join((int)Math.Max(0, deadline - Environment.TickCount64));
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
        // Soma na ordem fixa: não depende de como o JIT resolve a soma do vetor em cada nível de otimização.
        return x.GetElement(0) + x.GetElement(1) + x.GetElement(2) + x.GetElement(3);
    }

    private void ExtremeWorker(CancellationToken token, int seed)
    {
        // Processador sem AVX2/FMA (ex.: Xeon X5650, E5 v1/v2): a versão vetorial seria emulada e lenta.
        if (!Fma.IsSupported || !Vector256.IsHardwareAccelerated)
        {
            CpuWorker(token, seed);
            return;
        }

        var data = BurnData(seed, out var offset);
        var acc = new Vector256<double>[BurnChains];
        var w = Vector256.Create(0.73, -1.21, 1.07, -0.89);
        while (!token.IsCancellationRequested)
        {
            w = Burn(data, offset, acc, w, 32_768);
            if (CheckBlock() != reference)
                Interlocked.Increment(ref cpuErrors);
            Interlocked.Increment(ref cpuChecks);
        }
    }

    public const int BurnChains = 12;
    private const int BurnRows = 64;

    /// <summary>Números aleatórios que cabem no cache L1, alinhados em 32 bytes (leitura vetorial sem dividir linha de cache).</summary>
    public static double[] BurnData(int seed, out int offset)
    {
        var data = GC.AllocateUninitializedArray<double>(BurnRows * BurnChains * 4 + 4, pinned: true);
        var rng = new Random(seed + 1);
        for (var i = 0; i < data.Length; i++)
            data[i] = rng.NextDouble() * 2 - 1;
        var address = (long)Marshal.UnsafeAddrOfPinnedArrayElement(data, 0);
        offset = (int)((32 - (address & 31)) & 31) / sizeof(double);
        return data;
    }

    /// <summary>
    /// Carga extrema: 12 cadeias independentes de FMA de 256 bits (o suficiente para ocupar as duas unidades FMA
    /// mesmo com a latência de 5 ciclos), cada uma lendo números aleatórios do cache L1. Os valores mudam o tempo
    /// todo, então os transistores trocam de estado a cada conta: é isso que puxa consumo e aquece, como Linpack.
    /// (A versão anterior convergia para 1,0 e ficava fazendo a mesma conta com os mesmos bits: esquentava menos
    /// que o teste normal.) Sem chamadas dentro do laço, para o JIT manter tudo em registradores.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static Vector256<double> Burn(double[] data, int offset, Vector256<double>[] acc, Vector256<double> w, int passes)
    {
        ref var b = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(data), offset);
        var flip = Vector256.Create(-1.0, 1.0, -1.0, 1.0);
        var decay = Vector256.Create(1.0 / 1024);
        Vector256<double> a0 = acc[0], a1 = acc[1], a2 = acc[2], a3 = acc[3], a4 = acc[4], a5 = acc[5],
            a6 = acc[6], a7 = acc[7], a8 = acc[8], a9 = acc[9], a10 = acc[10], a11 = acc[11];
        for (var pass = 0; pass < passes; pass++)
        {
            for (nuint r = 0; r < BurnRows * BurnChains * 4; r += BurnChains * 4)
            {
                a0 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r), w, a0);
                a1 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 4), w, a1);
                a2 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 8), w, a2);
                a3 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 12), w, a3);
                a4 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 16), w, a4);
                a5 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 20), w, a5);
                a6 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 24), w, a6);
                a7 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 28), w, a7);
                a8 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 32), w, a8);
                a9 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 36), w, a9);
                a10 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 40), w, a10);
                a11 = Vector256.FusedMultiplyAdd(Vector256.LoadUnsafe(ref b, r + 44), w, a11);
            }
            // Gira e troca o sinal do multiplicador: as somas não se repetem de uma passada para outra.
            w = Vector256.Shuffle(w, Vector256.Create(3L, 0, 1, 2)) * flip;
        }
        // Encolhe as somas para nunca crescerem sem limite (o teste pode rodar horas).
        acc[0] = a0 * decay; acc[1] = a1 * decay; acc[2] = a2 * decay; acc[3] = a3 * decay; acc[4] = a4 * decay;
        acc[5] = a5 * decay; acc[6] = a6 * decay; acc[7] = a7 * decay; acc[8] = a8 * decay; acc[9] = a9 * decay;
        acc[10] = a10 * decay; acc[11] = a11 * decay;
        return w;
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
