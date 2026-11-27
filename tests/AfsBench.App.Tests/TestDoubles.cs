using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;

namespace AfsBench.App.Tests;

internal sealed class FakeCollector : IInventoryCollector
{
    public HardwareInventory? Next { get; set; }
    public bool Throw { get; set; }

    public int Calls { get; private set; }
    /// <summary>Se definido, a coleta só termina quando ele for liberado.</summary>
    public TaskCompletionSource? Gate { get; set; }

    public async Task<HardwareInventory> CollectAsync(CancellationToken ct)
    {
        Calls++;
        if (Gate is not null)
            await Gate.Task;
        return Throw ? throw new InvalidOperationException("WMI fora do ar")
                     : Next ?? throw new InvalidOperationException("Next não definido");
    }
}

internal sealed class FakeDriverInstaller : AfsBench.Core.Drivers.IDriverInstaller
{
    public bool Installed { get; set; }
    public AfsBench.Core.Drivers.DriverInstallResult Result { get; set; }

    public bool IsInstalled() => Installed;

    public Task<AfsBench.Core.Drivers.DriverInstallResult> InstallAsync(CancellationToken ct) => Task.FromResult(Result);
}

internal sealed class TempPaths : IDisposable
{
    public AppPaths Paths { get; } = new(Path.Combine(Path.GetTempPath(), "afsbench-app-tests", Guid.NewGuid().ToString("N")));

    public void Dispose()
    {
        if (Directory.Exists(Paths.Root))
            Directory.Delete(Paths.Root, recursive: true);
    }
}

internal static class Samples
{
    public static HardwareInventory Inventory() => new(
        new DateTimeOffset(2026, 11, 13, 12, 0, 0, TimeSpan.Zero),
        new OsInfo("Microsoft Windows 11 Pro", "10.0.26200", "26200", "64 bits"),
        new MotherboardInfo("INTEL", "X99-H9S", "American Megatrends Inc.", "5.11", new DateOnly(2024, 11, 26)),
        [new CpuInfo("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "GenuineIntel", 8, 16, 3201, null, 2048, 25600, "SOCKET 0", ["SSE4.2", "AVX", "AVX2", "FMA"])],
        [new MemoryModule("DIMM_B1", 8L << 30, "DDR4", 2400, 2400, null, "TEAMGROUP-UD4-3200", "01A2DFB2")],
        [new DiskInfo("GIGABYTE GP-GSTFS31480GNTD", "SN224408910509", 480_103_981_056, "SSD", "SATA", "Saudável", null, null, null)],
        [new GpuInfo("NVIDIA GeForce RTX 5060", "PCI-VEN_10DE-DEV_2D05", 8L << 30, "32.0.16.1088", new DateOnly(2026, 7, 22))],
        [new MonitorInfo("AOC", "24B1W1G5", "AVRM4XA002064", 1920, 1080, 60, 75, "NVIDIA GeForce RTX 5060")]);

    public static GpuInfo Gt710() => new("NVIDIA GeForce GT 710", "PCI-VEN_10DE-DEV_128B", 2L << 30, null, null);

    public static SensorReading Reading(string id, double? value, string component = "NVIDIA GeForce RTX 5060",
        SensorKind kind = SensorKind.Temperature, string unit = "°C", string? componentId = null) =>
        new(id, componentId ?? "/" + component, component, "GPU", kind, id, value, unit);

    public static SensorSnapshot Snapshot(params SensorReading[] readings) => new(DateTimeOffset.Now, readings);
}
