namespace AfsBench.Core.Hardware;

public interface IInventoryCollector
{
    Task<HardwareInventory> CollectAsync(CancellationToken ct);
}
