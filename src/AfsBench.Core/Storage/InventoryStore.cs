using AfsBench.Core.Hardware;

namespace AfsBench.Core.Storage;

public sealed class InventoryStore(AppPaths paths)
{
    public HardwareInventory? Load() =>
        JsonFileStore.TryLoad(paths.InventoryFile, AfsBenchJsonContext.Default.HardwareInventory);

    public void Save(HardwareInventory inventory) =>
        JsonFileStore.Save(paths.InventoryFile, inventory, AfsBenchJsonContext.Default.HardwareInventory);
}
