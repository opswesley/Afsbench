namespace AfsBench.Core.Testing;

/// <summary>Quais peças o teste está carregando.</summary>
public sealed record TestLoads(bool Cpu, bool Ram, bool Gpu)
{
    /// <summary>A CPU esquenta com teste de CPU e também de RAM (o controlador de memória fica nela).</summary>
    public bool HeatsCpu => Cpu || Ram;
}

/// <param name="Enforce">false: a proteção de temperatura está desligada (só avisa, nunca para o teste por calor ou falta de leitura).</param>
public sealed record GuardLimits(double CpuC, double GpuC, bool Enforce = true);

public sealed record GuardReadings(double? CpuTempC, double? GpuTempC, long MemoryErrors, int HardwareErrors, bool GpuWindowClosed, long CpuErrors = 0);

public enum GuardLevel { Ok, Warning, Stop }

public sealed record GuardDecision(GuardLevel Level, string? Message)
{
    public static readonly GuardDecision Ok = new(GuardLevel.Ok, null);
}

/// <summary>
/// Guarda de segurança: avaliado a cada leitura de sensores durante um teste e independente da tela.
/// Diferente do ResetExplode, a falta de leitura de temperatura também para o teste.
/// </summary>
public sealed class SafetyGuard(TestLoads loads, GuardLimits limits)
{
    public const int MaxMissingReadings = 2;

    /// <summary>Motivo da parada quando a pessoa fecha a janela do teste de GPU (ou aperta Esc nela).</summary>
    public const string GpuWindowClosedMessage = "A janela do teste de GPU foi fechada.";

    private int missingCpu;
    private int missingGpu;

    public TestLoads Loads => loads;
    public GuardLimits Limits => limits;

    public GuardDecision Evaluate(GuardReadings r)
    {
        if (r.CpuErrors > 0)
            return Stop($"{r.CpuErrors} erro{(r.CpuErrors > 1 ? "s" : "")} de cálculo na CPU: o processador está instável.");
        if (r.MemoryErrors > 0)
            return Stop($"{r.MemoryErrors} erros de memória detectados.");
        if (r.HardwareErrors > 0)
            return Stop($"O Windows registrou {r.HardwareErrors} erro{(r.HardwareErrors > 1 ? "s" : "")} de hardware durante o teste.");
        if (loads.Gpu && r.GpuWindowClosed)
            return Stop(GpuWindowClosedMessage);

        var warnings = new List<string>();
        if (loads.HeatsCpu && Check("CPU", r.CpuTempC, limits.CpuC, limits.Enforce, ref missingCpu, warnings) is { } cpuStop)
            return cpuStop;
        if (loads.Gpu && Check("GPU", r.GpuTempC, limits.GpuC, limits.Enforce, ref missingGpu, warnings) is { } gpuStop)
            return gpuStop;

        return warnings.Count > 0 ? new GuardDecision(GuardLevel.Warning, string.Join(" ", warnings)) : GuardDecision.Ok;
    }

    private static GuardDecision? Check(string part, double? temp, double limit, bool enforce, ref int missing, List<string> warnings)
    {
        // Valor impossível (NaN, 0, 255) conta como sem leitura: senão ele nunca passa do limite e a proteção fica cega.
        if (temp is not { } t || !SensorPicker.PlausibleTemp(t))
        {
            missing++;
            if (!enforce)
                return null;
            if (missing >= MaxMissingReadings)
                return Stop($"Sem leitura de temperatura da {part}. Teste parado por segurança.");
            warnings.Add($"Leitura de temperatura da {part} falhou.");
            return null;
        }

        missing = 0;
        if (t >= limit)
        {
            if (enforce)
                return Stop($"{part} chegou a {t:0} °C (limite {limit:0} °C).");
            warnings.Add($"{part} em {t:0} °C, acima de {limit:0} °C (proteção desligada).");
            return null;
        }
        if (t >= limit - ThermalLimits.WarningBandC)
            warnings.Add($"{part} perto do limite: {t:0} °C de {limit:0} °C.");
        return null;
    }

    private static GuardDecision Stop(string message) => new(GuardLevel.Stop, message);
}
