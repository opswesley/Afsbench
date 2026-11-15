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
