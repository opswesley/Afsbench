using System.Text.RegularExpressions;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Games;

/// <summary>Tudo o que o overlay mostra, já escolhido dos sensores. Ausente = null (a tela mostra "-").</summary>
public sealed record OverlayData(
    string GpuName, string CpuName, double? Fps, double? FrameTimeMs, FpsSummary? Stats, TimeSpan? Recording,
    double? GpuTemp, double? GpuLoad, double? GpuPower, double? GpuClock, double? FanRpm, double? FanPercent,
    double? CpuTemp, double? CpuLoad, double? CpuClockGhz, double? RamUsedGb, double? VramUsedGb, double? RamLoad = null,
    GameInfo? Game = null, BottleneckVerdict? Warning = null, IReadOnlyList<double>? FrameTimes = null, IReadOnlyList<double>? CoreLoads = null,
    double? GpuHotspot = null, double? VramTotalGb = null);

public static partial class OverlayDataBuilder
{
    public static OverlayData Build(SensorSnapshot? s, LiveGameState live, string? gpuName, string? cpuName)
    {
        double? Pick(Func<SensorSnapshot, double?> f) => s is null ? null : f(s);
        return new OverlayData(ShortGpu(gpuName), ShortCpu(cpuName), live.CurrentFps, live.FrameTimeMs,
            live.Capture ?? live.Session, live.CaptureElapsed,
            Pick(SensorPicker.GpuTemp), Pick(SensorPicker.GpuLoad), Pick(SensorPicker.GpuPower), Pick(SensorPicker.GpuClock),
            Pick(SensorPicker.GpuFanRpm), Pick(SensorPicker.GpuFanPercent),
            Pick(SensorPicker.CpuTemp), Pick(SensorPicker.CpuLoad), Pick(SensorPicker.CpuClock) / 1000,
            Pick(SensorPicker.RamUsedGb), Pick(SensorPicker.VramUsedMb) / 1024, Pick(SensorPicker.RamLoad), live.Game,
            live.Warning, live.FrameTimes, s is null ? null : SensorPicker.CpuCoreLoads(s),
            Pick(SensorPicker.GpuHotSpot), Pick(SensorPicker.VramTotalMb) / 1024);
    }

    /// <summary>Números do mockup aprovado, para a prévia.</summary>
    public static OverlayData Sample { get; } = new("RTX 5060", "XEON E5-2667 V4", 142, 7.0,
        new FpsSummary(97, 131, 168, 88, 70, TimeSpan.FromSeconds(42)), null,
        74, 98, 145, 2580, 1450, null, 58, 41, 3.6, 9.8, 5.1, 61, new GameInfo("jogo", "Jogo de exemplo", 1920, 1080, 144),
        new BottleneckVerdict(Bottleneck.Gpu, "LIMITADO PELA GPU", "A PLACA ESTÁ NO MÁXIMO"),
        [.. Enumerable.Range(0, 120).Select(i => i == 40 ? 22.0 : i == 41 ? 3.0 : i == 90 ? 12.0 : 7.0 + Math.Sin(i * 0.7) * 0.4)],
        [62, 80, 45, 70, 35, 55, 30, 48, 40, 66, 28, 52, 38, 74, 44, 58], 86, 8);

    /// <summary>"NVIDIA GeForce RTX 5060" vira "RTX 5060".</summary>
    public static string ShortGpu(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "GPU";
        var n = Clean(name);
        foreach (var brand in new[] { "NVIDIA", "GEFORCE", "AMD", "RADEON", "INTEL", "ARC(?= [AB]\\d)" })
            n = Regex.Replace(n, $@"\b{brand}\b\s*", "");
        n = Regex.Replace(n, @"\s*(SERIES|GRAPHICS)\b", "");
        return Squash(n, "GPU");
    }

    /// <summary>"Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz" vira "XEON E5-2667 V4".</summary>
    public static string ShortCpu(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "CPU";
        var n = Clean(name);
        n = Regex.Replace(n, @"@.*$", "");
        n = Regex.Replace(n, @"\b(INTEL|AMD|CPU|PROCESSOR)\b", "");
        n = Regex.Replace(n, @"\b\d+-CORE\b", "");
        return Squash(n, "CPU");
    }

    private static string Clean(string name) =>
        name.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", "").Replace("®", "").Replace("™", "").ToUpperInvariant();

    private static string Squash(string s, string fallback)
    {
        s = Regex.Replace(s, @"\s+", " ").Trim();
        return s.Length == 0 ? fallback : s;
    }
}
