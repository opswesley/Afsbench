using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests.Hardware;

public static class SampleInventory
{
    public static HardwareInventory Create() => new(
        CollectedAt: new DateTimeOffset(2026, 11, 13, 12, 0, 0, TimeSpan.Zero),
        Os: new OsInfo("Windows 11 Pro", "10.0.26200", "26200", "64 bits"),
        Board: new MotherboardInfo("Micro-Star International Co., Ltd.", "B550M PRO-VDH WIFI (MS-7C95)", "American Megatrends International, LLC.", "1.H0", new DateOnly(2024, 3, 15)),
        Cpus: [new CpuInfo("AMD Ryzen 5 5500", "AuthenticAMD", 6, 12, 3600, 4200, 3072, 16384, "AM4", ["SSE4.2", "AVX", "AVX2", "FMA"])],
        Memory:
        [
            new MemoryModule("DIMM 1", 8L << 30, "DDR4", 3200, 3200, "Kingston", "KF432C16BB/8", "AAA111"),
            new MemoryModule("DIMM 2", 8L << 30, "DDR4", 3200, 3200, "Kingston", "KF432C16BB/8", "BBB222"),
        ],
        Disks: [new DiskInfo("KINGSTON SNV2S1000G", "50026B000001", 1_000_204_886_016, "SSD", "NVMe", "Saudável", 38, 1200, 3)],
        Gpus:
        [
            new GpuInfo("NVIDIA GeForce RTX 5060", @"PCI\VEN_10DE&DEV_2D05&SUBSYS_00001462", 8L << 30, "32.0.16.1088", new DateOnly(2026, 10, 1)),
            new GpuInfo("Integrada de teste", @"PCI\VEN_1002&DEV_1638", 512L << 20, "31.0.1", null),
        ],
        Monitors:
        [
            new MonitorInfo("AOC", "24G2", "MON111", 1920, 1080, 60, 75, "NVIDIA GeForce RTX 5060"),
            new MonitorInfo("LG", "22MK400", "MON222", 1920, 1080, 60, 60, "NVIDIA GeForce RTX 5060"),
        ]);

    public static GpuInfo Gt710() => new("NVIDIA GeForce GT 710", @"PCI\VEN_10DE&DEV_128B", 2L << 30, null, null);
}
