using AfsBench.Core.Benchmarks;

namespace AfsBench.Windows.Benchmarks;

/// <summary>
/// Placa de vídeo, cena de jogo (DirectX 11) numa janela própria. Cada passada abre a cena do zero e roda a câmera
/// no mesmo trajeto, então o trabalho é igual toda vez. ESC ou fechar a janela interrompe.
/// </summary>
public sealed class GpuSceneEngine(string? adapterName, int width = 1920, int height = 1080) : IBenchmarkEngine
{
    public string? Adapter { get; private set; }

    public string? Prepare(CancellationToken ct) => null;

    public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct)
    {
        var bench = new GpuScene { Width = width, Height = height, Duration = duration, AdapterName = adapterName ?? "" };
        using var stop = ct.Register(bench.Cancel);
        var r = bench.Run();
        if (r is null)
            throw bench.Error is { } error ? new InvalidOperationException(error) : new OperationCanceledException();
        Adapter = r.Adapter;
        return new BenchmarkPass(r.Score, new Dictionary<string, double>
        {
            ["FPS médio"] = r.AvgFps,
            ["FPS nos piores momentos"] = r.Low1Fps,
        });
    }

    public void Dispose() { }
}

/// <summary>Placa de vídeo, ray tracing (DirectX 12, DXR 1.1), preset Alto. Placa sem RT por hardware: não roda.</summary>
public sealed class GpuRaytraceEngine(string? adapterName, int width = 1920, int height = 1080) : IBenchmarkEngine
{
    public string? Adapter { get; private set; }

    public string? Prepare(CancellationToken ct) => GpuRaytrace.CheckSupport(adapterName ?? "");

    public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct)
    {
        // Aquecimento e as 3 passadas ficam com o BenchmarkRunner; aqui é uma passada por vez.
        var bench = new GpuRaytrace
        {
            Width = width, Height = height, Preset = "alta", Passes = 1, Warmup = TimeSpan.Zero, PassDuration = duration,
            AdapterName = adapterName ?? "",
        };
        using var stop = ct.Register(bench.Cancel);
        var r = bench.Run();
        if (r is null || r.Passes.Count == 0)
            throw bench.Error is { } error ? new InvalidOperationException(error) : new OperationCanceledException();
        Adapter = r.Adapter;
        var pass = r.Passes[0];
        return new BenchmarkPass(pass.AvgFps * 10, new Dictionary<string, double>
        {
            ["FPS médio"] = pass.AvgFps,
            ["FPS nos piores momentos"] = pass.Low1Fps,
            ["Bilhões de raios por segundo"] = r.GigaRaysPerSec,
        });
    }

    public void Dispose() { }
}
