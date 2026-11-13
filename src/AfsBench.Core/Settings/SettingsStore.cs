using AfsBench.Core.Storage;

namespace AfsBench.Core.Settings;

public sealed class SettingsStore(AppPaths paths)
{
    public AppSettings Load() =>
        (JsonFileStore.TryLoad(paths.SettingsFile, AfsBenchJsonContext.Default.AppSettings) ?? new AppSettings())
        .Normalize();

    public void Save(AppSettings settings) =>
        JsonFileStore.Save(paths.SettingsFile, settings.Normalize(), AfsBenchJsonContext.Default.AppSettings);
}
