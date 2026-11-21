namespace AfsBench.Core.Benchmarks.Engines;

/// <summary>Processador estilo Cinebench: <paramref name="threads"/> = todas (multi) ou 1 (single).</summary>
public sealed class CpuRenderEngine(int threads) : IBenchmarkEngine
{
    public string? Prepare(CancellationToken ct) => null;

    public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct)
    {
        var r = new CpuRenderer().Run(threads, duration, ct);
        return new BenchmarkPass(r.Score, new Dictionary<string, double> { ["Threads"] = r.Threads, ["Imagens completas"] = r.Passes });
    }

    public void Dispose() { }
}

/// <summary>Processador em jogo: FPS da simulação de 30 mil unidades.</summary>
public sealed class CpuGameEngine : IBenchmarkEngine
{
    public string? Prepare(CancellationToken ct) => null;

    public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct)
    {
        var r = new GameSim().Run(duration, ct);
        return new BenchmarkPass(r.Score, new Dictionary<string, double>
        {
            ["FPS nos piores momentos"] = r.Low1Fps,
            ["Thread principal (ms por quadro)"] = r.MainThreadMs,
            ["Trabalho em paralelo (ms por quadro)"] = r.ParallelMs,
        });
    }

    public void Dispose() { }
}

/// <summary>
/// Disco do sistema: arquivo de teste em %LocalAppData%\AfsBench\bench-disco, apagado no fim de cada passada.
/// <paramref name="fileMb"/> menor só nos testes automáticos.
/// </summary>
public sealed class DiskEngine(string dir, long fileMb = 1024) : IBenchmarkEngine
{
    public string? Prepare(CancellationToken ct)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(dir));
            if (root is null || new DriveInfo(root).TotalFreeSpace < (fileMb << 20) + DiskBench.SpareBytes)
                return $"Pouco espaço livre no disco do sistema: o teste precisa de {fileMb + (DiskBench.SpareBytes >> 20)} MB.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return "Não foi possível ler o espaço livre do disco: " + ex.Message;
        }
        return null;
    }

    /// <summary>Descanso antes de cada passada depois da primeira: o SSD esvazia o cache e a passada não sai pela metade.</summary>
    public TimeSpan Rest { get; init; } = TimeSpan.FromSeconds(10);

    private int passes;

    public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct)
    {
        if (passes++ > 0 && ct.WaitHandle.WaitOne(Rest))
            ct.ThrowIfCancellationRequested();
        var r = DiskBench.Run(dir, fileMb, (_, _) => { }, ct);
        return new BenchmarkPass(r.Score, new Dictionary<string, double>
        {
            ["Leitura sequencial (MB/s)"] = r.SeqReadMBs,
            ["Escrita sequencial (MB/s)"] = r.SeqWriteMBs,
            ["Leitura 4K (operações/s)"] = r.ReadIopsQ1,
            ["Escrita 4K (operações/s)"] = r.WriteIopsQ1,
            ["Leitura 4K em paralelo (operações/s)"] = r.ReadIopsQ8,
        });
    }

    public void Dispose()
    {
        try
        {
            // Só o arquivo do teste e a pasta vazia: nunca apaga nada além do que o próprio teste criou.
            File.Delete(Path.Combine(dir, "bench.tmp"));
            if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                Directory.Delete(dir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* fica para a próxima */ }
    }
}
