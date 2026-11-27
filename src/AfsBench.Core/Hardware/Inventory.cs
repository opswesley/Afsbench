namespace AfsBench.Core.Hardware;

// Campos anuláveis = o hardware/Windows não informou ("sem leitura"). Nunca preencher com valores inventados.

public sealed record HardwareInventory(
    DateTimeOffset CollectedAt,
    OsInfo Os,
    MotherboardInfo Board,
    IReadOnlyList<CpuInfo> Cpus,
    IReadOnlyList<MemoryModule> Memory,
    IReadOnlyList<DiskInfo> Disks,
    IReadOnlyList<GpuInfo> Gpus,
    IReadOnlyList<MonitorInfo> Monitors)
{
    /// <summary>Seções que falharam na coleta (vazias por erro, não por falta de peça).</summary>
    public IReadOnlyList<string> FailedSections { get; init; } = [];
}

/// <summary>Nomes das seções do inventário (também usados nos logs e em <see cref="HardwareInventory.FailedSections"/>).</summary>
public static class InventorySections
{
    public const string Os = "Windows";
    public const string Board = "Placa-mãe";
    public const string Cpus = "Processador";
    public const string Memory = "Memória";
    public const string Disks = "Armazenamento";
    public const string Gpus = "Placa de vídeo";
    public const string Monitors = "Monitores";
}

public sealed record OsInfo(string Name, string Version, string Build, string Architecture);

public sealed record MotherboardInfo(
    string? Manufacturer, string? Model, string? BiosVendor, string? BiosVersion, DateOnly? BiosDate);

public sealed record CpuInfo(
    string Name, string? Manufacturer, int Cores, int Threads, int? BaseClockMhz, int? MaxClockMhz,
    int? L2CacheKb, int? L3CacheKb, string? Socket, IReadOnlyList<string> InstructionSets);

public sealed record MemoryModule(
    string? Slot, long CapacityBytes, string? Type, int? SpeedMts, int? ConfiguredSpeedMts,
    string? Manufacturer, string? PartNumber, string? SerialNumber);

public sealed record DiskInfo(
    string Model, string? SerialNumber, long SizeBytes, string? MediaType, string? BusType,
    string? HealthStatus, int? TemperatureC, int? PowerOnHours, int? WearPercent)
{
    /// <summary>Vida restante do SSD em % (como o CrystalDiskInfo mostra). HD não informa.</summary>
    public int? LifePercent { get; init; }

    /// <summary>Total já gravado no disco, em GB.</summary>
    public double? DataWrittenGb { get; init; }
}

public sealed record GpuInfo(string Name, string? PnpDeviceId, long? VramBytes, string? DriverVersion, DateOnly? DriverDate);

public sealed record MonitorInfo(
    string? Manufacturer, string? Model, string? SerialNumber, int Width, int Height,
    int CurrentRefreshHz, int MaxRefreshHz, string? AdapterName)
{
    /// <summary>O monitor aceita mais Hz que o atual? O Windows dá o Hz inteiro (59,94 vira 59): até 1 Hz de diferença é a mesma taxa, e 1 Hz ou menos (sessão remota, VM) não é taxa real.</summary>
    public bool CanRaiseRefresh() => CurrentRefreshHz > 1 && MaxRefreshHz - CurrentRefreshHz > 1;
}
