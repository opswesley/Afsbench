using AfsBench.Core.Overview;

namespace AfsBench.Core.Hardware;

/// <summary>
/// Os valores da tela Peças que vão pintados de laranja: o que está abaixo do que a peça aceita ou quase cheio.
/// Valor que não deu para ler nunca avisa.
/// </summary>
public static class PartWarnings
{
    public const string RamSpeed = "ram.speed";
    public const string GpuPcie = "gpu.pcie";
    public const string MonitorHzPrefix = "monitor.hz:";
    public const string DiskFreePrefix = "disk.free:";

    /// <summary>Livre abaixo disto (10%) a unidade fica quase cheia.</summary>
    public const double MinFreeFraction = 0.10;

    /// <summary>
    /// Chaves dos valores em laranja:
    /// "ram.speed" (algum pente rodando abaixo da velocidade nominal), "gpu.pcie" (link PCIe mais estreito que o máximo),
    /// "monitor.hz:&lt;nome&gt;" (monitor abaixo dos Hz que aceita) e "disk.free:&lt;letra&gt;" (menos de 10% livre).
    /// Sem layout, só o que dá para ver pelo inventário (e pelas unidades, se vierem).
    /// </summary>
    public static IReadOnlyList<string> HotValues(HardwareInventory inv, MachineLayout? layout, IReadOnlyList<DriveCard>? drives = null)
    {
        var hot = new List<string>();
        if (inv.Memory.Any(IsSlow))
            hot.Add(RamSpeed);
        if (layout?.Gpu is { Current: { } now, Max: { } max } && now > 0 && now < max)
            hot.Add(GpuPcie);
        foreach (var m in HomeSummary.Monitors(inv.Monitors, layout?.Monitors))
            if (m is { NowHz: { } hz, MaxHz: { } top } && hz < top)
                hot.Add(MonitorKey(m.Name));
        foreach (var d in drives ?? [])
            if (IsAlmostFull(d))
                hot.Add(DiskKey(d.Letter));
        return hot;
    }

    /// <summary>Pente rodando abaixo do que ele aceita (2400 num pente de 3200).</summary>
    public static bool IsSlow(MemoryModule m) => m is { SpeedMts: > 0, ConfiguredSpeedMts: > 0 } && m.ConfiguredSpeedMts < m.SpeedMts;

    /// <summary>Menos de 10% livre (sem tamanho lido, não avisa).</summary>
    public static bool IsAlmostFull(DriveCard d) => d.Total > 0 && (double)d.Free / d.Total < MinFreeFraction;

    public static string MonitorKey(string name) => MonitorHzPrefix + name;

    /// <summary>"D:\" ou "D:" vira "disk.free:D".</summary>
    public static string DiskKey(string letter) => DiskFreePrefix + letter.TrimEnd('\\', ':');
}
