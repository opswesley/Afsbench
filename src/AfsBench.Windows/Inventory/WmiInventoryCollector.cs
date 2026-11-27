using System.Collections.Concurrent;
using System.Management;
using System.Runtime.Intrinsics.X86;
using AfsBench.Core.Hardware;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace AfsBench.Windows.Inventory;

/// <summary>
/// Inventário completo via WMI + registro. Cada seção é independente: se uma consulta falhar
/// ou demorar demais, só aquela seção fica vazia e o resto da análise segue.
/// </summary>
public sealed class WmiInventoryCollector(DisplayCollector displays, ILogger<WmiInventoryCollector> log)
    : IInventoryCollector
{
    private static readonly TimeSpan SectionTimeout = TimeSpan.FromSeconds(10);
    private const string StorageNamespace = @"root\Microsoft\Windows\Storage";
    private const string VideoClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    public async Task<HardwareInventory> CollectAsync(CancellationToken ct)
    {
        var failed = new ConcurrentBag<string>();
        var os = Section(InventorySections.Os, ReadOs, new OsInfo(Environment.OSVersion.VersionString, "", "", ""), failed, ct);
        var board = Section(InventorySections.Board, ReadBoard, new MotherboardInfo(null, null, null, null, null), failed, ct);
        var cpus = Section(InventorySections.Cpus, ReadCpus, [], failed, ct);
        var memory = Section(InventorySections.Memory, ReadMemory, [], failed, ct);
        var disks = Section(InventorySections.Disks, ReadDisks, [], failed, ct);
        var gpus = Section(InventorySections.Gpus, ReadGpus, [], failed, ct);
        var monitors = Section(InventorySections.Monitors, displays.Collect, [], failed, ct);

        await Task.WhenAll(os, board, cpus, memory, disks, gpus, monitors);
        return new HardwareInventory(DateTimeOffset.Now, os.Result, board.Result, cpus.Result, memory.Result,
            disks.Result, gpus.Result, monitors.Result) { FailedSections = failed.ToList() };
    }

    private async Task<T> Section<T>(string name, Func<T> read, T fallback, ConcurrentBag<string> failed, CancellationToken ct)
    {
        try
        {
            return await Task.Run(read, ct).WaitAsync(SectionTimeout, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Seção {Section} da análise falhou", name);
            failed.Add(name);
            return fallback;
        }
    }

    private static OsInfo ReadOs()
    {
        var mo = Query("SELECT Caption, Version, BuildNumber, OSArchitecture FROM Win32_OperatingSystem").First();
        return new OsInfo(Str(mo, "Caption") ?? "Windows", Str(mo, "Version") ?? "", Str(mo, "BuildNumber") ?? "",
            Str(mo, "OSArchitecture") ?? "");
    }

    private static MotherboardInfo ReadBoard()
    {
        var b = Query("SELECT Manufacturer, Product FROM Win32_BaseBoard").FirstOrDefault();
        var bios = Query("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS").FirstOrDefault();
        return new MotherboardInfo(
            Str(b, "Manufacturer"), Str(b, "Product"),
            Str(bios, "Manufacturer"), Str(bios, "SMBIOSBIOSVersion"),
            WmiMappings.ParseCimDate(bios?["ReleaseDate"] as string));
    }

    private static List<CpuInfo> ReadCpus()
    {
        var sets = InstructionSets();
        return Query("SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, L2CacheSize, L3CacheSize, SocketDesignation FROM Win32_Processor")
            .Select(p => new CpuInfo(
                Str(p, "Name") ?? "Processador desconhecido",
                Str(p, "Manufacturer"),
                (int)U32(p, "NumberOfCores").GetValueOrDefault(),
                (int)U32(p, "NumberOfLogicalProcessors").GetValueOrDefault(),
                (int?)U32(p, "MaxClockSpeed"), // No WMI é o clock base; o boost real vem dos sensores.
                null,
                (int?)U32(p, "L2CacheSize"),
                (int?)U32(p, "L3CacheSize"),
                Str(p, "SocketDesignation"),
                sets))
            .ToList();
    }

    private static List<string> InstructionSets()
    {
        var sets = new List<string>();
        if (Sse42.IsSupported) sets.Add("SSE4.2");
        if (Avx.IsSupported) sets.Add("AVX");
        if (Avx2.IsSupported) sets.Add("AVX2");
        if (Fma.IsSupported) sets.Add("FMA");
        if (Avx512F.IsSupported) sets.Add("AVX-512F");
        return sets;
    }

    private static List<MemoryModule> ReadMemory() =>
        Query("SELECT DeviceLocator, Capacity, SMBIOSMemoryType, Speed, ConfiguredClockSpeed, Manufacturer, PartNumber, SerialNumber FROM Win32_PhysicalMemory")
            .Select(m => new MemoryModule(
                Str(m, "DeviceLocator"),
                (long)(m["Capacity"] as ulong? ?? 0),
                WmiMappings.MemoryType(U32(m, "SMBIOSMemoryType").GetValueOrDefault()),
                (int?)U32(m, "Speed"),
                (int?)U32(m, "ConfiguredClockSpeed"),
                Str(m, "Manufacturer"),
                Str(m, "PartNumber"),
                Str(m, "SerialNumber")))
            .ToList();

    private List<DiskInfo> ReadDisks()
    {
        var reliability = ReadReliability();
        return Query("SELECT DeviceId, FriendlyName, SerialNumber, Size, MediaType, BusType, HealthStatus FROM MSFT_PhysicalDisk", StorageNamespace)
            .Select(d =>
            {
                reliability.TryGetValue(Str(d, "DeviceId") ?? "", out var r);
                var media = WmiMappings.DiskMediaType(d["MediaType"] as ushort? ?? 0);
                // Disco que não informa desgaste costuma devolver 0, o que viraria "Vida 100%": só vale 0 em SSD confirmado
                var wear = r.Wear is 0 && media != "SSD" ? null : r.Wear;
                return new DiskInfo(
                    Str(d, "FriendlyName") ?? "Disco desconhecido",
                    Str(d, "SerialNumber"),
                    (long)(d["Size"] as ulong? ?? 0),
                    media,
                    WmiMappings.DiskBusType(d["BusType"] as ushort? ?? 0),
                    WmiMappings.DiskHealth(d["HealthStatus"] as ushort? ?? ushort.MaxValue),
                    r.Temperature, r.PowerOnHours, wear);
            })
            .ToList();
    }

    // Temperatura, horas ligado e desgaste: exige administrador; sem permissão os campos ficam vazios.
    private Dictionary<string, (int? Temperature, int? PowerOnHours, int? Wear)> ReadReliability()
    {
        var map = new Dictionary<string, (int?, int?, int?)>();
        try
        {
            foreach (var r in Query("SELECT DeviceId, Temperature, PowerOnHours, Wear FROM MSFT_StorageReliabilityCounter", StorageNamespace))
            {
                var temp = r["Temperature"] as ushort?;
                map[Str(r, "DeviceId") ?? ""] = (
                    temp is > 0 ? temp : null,
                    (int?)U32(r, "PowerOnHours"),
                    r["Wear"] is byte wear ? wear : null);
            }
        }
        catch (ManagementException ex)
        {
            log.LogInformation("Contadores de confiabilidade dos discos indisponíveis: {Message}", ex.Message);
        }
        return map;
    }

    private static List<GpuInfo> ReadGpus()
    {
        var registryVram = ReadRegistryVram();
        return Query("SELECT Name, PNPDeviceID, AdapterRAM, DriverVersion, DriverDate FROM Win32_VideoController")
            .Where(g => (Str(g, "PNPDeviceID") ?? "").StartsWith("PCI", StringComparison.OrdinalIgnoreCase))
            .Select(g =>
            {
                var pnp = Str(g, "PNPDeviceID");
                var regVram = registryVram.FirstOrDefault(r => pnp?.StartsWith(r.MatchingId, StringComparison.OrdinalIgnoreCase) == true).Bytes;
                return new GpuInfo(
                    Str(g, "Name") ?? "Placa de vídeo desconhecida",
                    pnp,
                    WmiMappings.GpuVram(U32(g, "AdapterRAM"), regVram),
                    Str(g, "DriverVersion"),
                    WmiMappings.ParseCimDate(g["DriverDate"] as string));
            })
            .ToList();
    }

    private static List<(string MatchingId, long? Bytes)> ReadRegistryVram()
    {
        var list = new List<(string, long?)>();
        using var root = Registry.LocalMachine.OpenSubKey(VideoClassKey);
        if (root is null)
            return list;

        foreach (var name in root.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)))
        {
            try
            {
                using var key = root.OpenSubKey(name);
                if (key?.GetValue("MatchingDeviceId") is not string matching)
                    continue;
                long? bytes = key.GetValue("HardwareInformation.qwMemorySize") switch
                {
                    long l => l,
                    byte[] b when b.Length >= 8 => BitConverter.ToInt64(b, 0),
                    byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
                    _ => null,
                };
                list.Add((matching, bytes));
            }
            catch (System.Security.SecurityException)
            {
                // Subchave protegida: ignora só ela.
            }
        }
        return list;
    }

    private static List<ManagementBaseObject> Query(string wql, string scope = @"root\cimv2")
    {
        var options = new System.Management.EnumerationOptions { Timeout = SectionTimeout, ReturnImmediately = false };
        using var searcher = new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(wql), options);
        return searcher.Get().Cast<ManagementBaseObject>().ToList();
    }

    private static string? Str(ManagementBaseObject? mo, string prop) => WmiMappings.Clean(mo?[prop]?.ToString());

    private static uint? U32(ManagementBaseObject mo, string prop) => mo[prop] switch
    {
        uint u => u,
        ushort s => s,
        ulong l when l <= uint.MaxValue => (uint)l,
        _ => null,
    };
}
