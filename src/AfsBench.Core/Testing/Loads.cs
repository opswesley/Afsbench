namespace AfsBench.Core.Testing;

/// <summary>Normal: contas variadas (esquenta bem). Extremo: AVX2/FMA pesado, conferindo resultados (estilo Prime95/Linpack).</summary>
public enum CpuMode { Normal, Extremo }

/// <summary>Carga de CPU e/ou RAM (com verificação de erros de memória e, no modo extremo, de cálculo).</summary>
public interface ICpuRamLoad
{
    bool Running { get; }
    long CpuErrors { get; }
    long MemoryErrors { get; }
    long MemoryPasses { get; }
    long MemoryAllocatedBytes { get; }
    void Start(bool cpu, bool ram, CpuMode mode = CpuMode.Normal);
    void Stop();
}

/// <summary>Carga de GPU (janela DirectX própria).</summary>
public interface IGpuLoad
{
    bool Running { get; }
    bool ClosedByUser { get; }
    string? Error { get; }
    string? AdapterUsed { get; }
    double Fps { get; }
    void Start(GpuIntensity intensity, string? adapterName);
    void Stop();
    /// <summary>Tempos de quadro (ms) desde a última chamada.</summary>
    IReadOnlyList<double> DrainFrameTimes();
}

/// <summary>Erros de hardware registrados pelo Windows (WHEA, driver de vídeo reiniciado).</summary>
public interface IHardwareErrorSource
{
    int CountSince(DateTimeOffset since);
}

/// <summary>Quanto de RAM o teste pode usar sem atrapalhar o Windows e o programa de live.</summary>
public static class RamBudget
{
    public const double MaxFractionOfAvailable = 0.6;
    public const long MinimumLeftFreeBytes = 3L << 30;

    public static long Compute(long availableBytes) =>
        Math.Max(0, Math.Min((long)(availableBytes * MaxFractionOfAvailable), availableBytes - MinimumLeftFreeBytes));
}
