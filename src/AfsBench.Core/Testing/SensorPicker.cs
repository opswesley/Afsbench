using AfsBench.Core.Sensors;

namespace AfsBench.Core.Testing;

/// <summary>Escolhe, numa leitura de sensores, os valores que os testes acompanham.</summary>
public static class SensorPicker
{
    /// <summary>Temperatura mais alta entre os núcleos e o encapsulamento da CPU (a "distância até o TjMax" não é temperatura).</summary>
    public static double? CpuTemp(SensorSnapshot s) =>
        Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Temperature && !r.Name.Contains("Distance", StringComparison.Ordinal) && PlausibleTemp(r.Value));

    /// <summary>Temperatura do núcleo da GPU. Memória e hotspot trabalham mais quentes e têm outros limites.</summary>
    public static double? GpuTemp(SensorSnapshot s) => GpuTemp(s, null);

    /// <summary>
    /// Temperatura do núcleo da placa <paramref name="gpuName"/> (a que está sendo testada). Com duas placas, a
    /// leitura da outra não pode esconder a falta da leitura desta. Se nenhum sensor tem esse nome, usa todas.
    /// </summary>
    public static double? GpuTemp(SensorSnapshot s, string? gpuName)
    {
        var only = !string.IsNullOrWhiteSpace(gpuName) && s.Readings.Any(r => r.ComponentType == "GPU" && SameGpu(r.ComponentName, gpuName!));
        bool Of(SensorReading r) => r.ComponentType == "GPU" && r.Kind == SensorKind.Temperature && PlausibleTemp(r.Value) && (!only || SameGpu(r.ComponentName, gpuName!));
        return Max(s, r => Of(r) && r.Name == "GPU Core")
            ?? Max(s, r => Of(r) && !r.Name.Contains("Memory", StringComparison.Ordinal) && !r.Name.Contains("Hot", StringComparison.Ordinal));
    }

    private static bool SameGpu(string component, string gpuName) =>
        component.Length > 0 && (component.Contains(gpuName, StringComparison.OrdinalIgnoreCase) || gpuName.Contains(component, StringComparison.OrdinalIgnoreCase));

    /// <summary>Hotspot (ponto mais quente do chip). As RTX 50 não informam mais: a NVIDIA tirou esse sensor.</summary>
    public static double? GpuHotSpot(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Temperature && r.Name.Contains("Hot", StringComparison.Ordinal));

    /// <summary>Temperatura da memória de vídeo (GDDR6/GDDR7, "GPU Memory Junction").</summary>
    public static double? GpuMemoryTemp(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Temperature && r.Name.Contains("Memory", StringComparison.Ordinal));
    public static double? CpuLoad(SensorSnapshot s) => Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Load && r.Name == "CPU Total");
    public static double? GpuLoad(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Load && r.Name == "GPU Core");
    /// <summary>Clock da CPU: o maior entre os núcleos. Intel chama de "CPU Core #n"; a AMD (Ryzen) de "Core #n", "Core #n (Effective)" e "Cores (Average Effective)".</summary>
    public static double? CpuClock(SensorSnapshot s) =>
        Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Clock && IsCoreClock(r.Name))
        // Qualquer outro sensor de clock da CPU (menos o do barramento), para nomes que ainda não conhecemos.
        ?? Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Clock && !r.Name.Contains("Bus", StringComparison.OrdinalIgnoreCase));

    private static bool IsCoreClock(string name) =>
        name.StartsWith("CPU Core", StringComparison.Ordinal) || name.StartsWith("Core #", StringComparison.Ordinal)
        || name.StartsWith("Cores (", StringComparison.Ordinal);
    public static double? GpuClock(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Clock && r.Name == "GPU Core");
    public static double? CpuPower(SensorSnapshot s) => Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Power && r.Name.Contains("Package", StringComparison.Ordinal));
    /// <summary>TDP informado pelo próprio processador (só Intel, lido do registro do chip).</summary>
    public static double? CpuTdp(SensorSnapshot s) => Max(s, r => r.ComponentType == "CPU" && r.Kind == SensorKind.Power && r.Name == CpuTdpName);
    public const string CpuTdpName = "CPU TDP";
    public static double? GpuPower(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Power);
    public static double? RamLoad(SensorSnapshot s) => Max(s, r => r.ComponentId == "/ram" && r.Kind == SensorKind.Load);
    /// <summary>Uso de cada núcleo (sem as threads; se o sensor só tiver threads, usa elas), na ordem do sensor.</summary>
    public static IReadOnlyList<double> CpuCoreLoads(SensorSnapshot s)
    {
        static bool Core(SensorReading r) => r.ComponentType == "CPU" && r.Kind == SensorKind.Load && r.Value is not null && r.Name.StartsWith("CPU Core #", StringComparison.Ordinal);
        var cores = s.Readings.Where(r => Core(r) && !r.Name.Contains("Thread", StringComparison.Ordinal)).ToList();
        if (cores.Count == 0)
            cores = s.Readings.Where(Core).ToList();
        return cores.Select(r => r.Value!.Value).ToList();
    }

    public static double? CpuMaxCoreLoad(SensorSnapshot s) => CpuCoreLoads(s) is { Count: > 0 } c ? c.Max() : null;

    /// <summary>Nome da placa de vídeo que está trabalhando (maior uso do núcleo), para PCs com integrada + dedicada.</summary>
    public static string? MainGpuName(SensorSnapshot s) =>
        s.Readings.Where(r => r.ComponentType == "GPU" && r.Kind == SensorKind.Load && r.Name == "GPU Core" && r.Value is not null)
            .MaxBy(r => r.Value)?.ComponentName;

    /// <summary>Núcleo mais ocupado em texto curto ("NÚCLEO 3"), ou null.</summary>
    public static string? CpuBusiestCore(SensorSnapshot s)
    {
        var core = s.Readings.Where(r => r.ComponentType == "CPU" && r.Kind == SensorKind.Load && r.Value is not null
                                         && r.Name.StartsWith("CPU Core #", StringComparison.Ordinal) && !r.Name.Contains("Thread", StringComparison.Ordinal))
            .MaxBy(r => r.Value);
        return core is null ? null : "NÚCLEO " + core.Name["CPU Core #".Length..].Trim();
    }
    public static double? VramTotalMb(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.SmallData && r.Name == "GPU Memory Total");
    public static double? GpuFanRpm(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Fan);
    /// <summary>Velocidade da ventoinha em % (placas que não informam RPM; o LHM chama de "Control").</summary>
    public static double? GpuFanPercent(SensorSnapshot s) =>
        Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.Other && r.Unit == "%" && r.Name.Contains("Fan", StringComparison.Ordinal));
    public static double? RamUsedGb(SensorSnapshot s) => Max(s, r => r.ComponentId == "/ram" && r.Kind == SensorKind.Data && r.Name == "Memory Used");
    public static double? VramUsedMb(SensorSnapshot s) => Max(s, r => r.ComponentType == "GPU" && r.Kind == SensorKind.SmallData && r.Name == "GPU Memory Used");

    /// <summary>
    /// Temperatura que pode ser de verdade num chip ligado (acima de 0 °C e até 150 °C). Sensor com defeito manda 0,
    /// -128, 255 ou NaN: esses ficam de fora, para não esconder a leitura boa dos outros núcleos nem enganar a proteção.
    /// </summary>
    public static bool PlausibleTemp(double? v) => v is { } t && double.IsFinite(t) && t > 0 && t <= 150;

    private static double? Max(SensorSnapshot s, Func<SensorReading, bool> filter)
    {
        double? max = null;
        foreach (var r in s.Readings)
            if (filter(r) && r.Value is { } v && double.IsFinite(v) && (max is null || v > max))
                max = v;
        return max;
    }
}
