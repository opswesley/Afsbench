using AfsBench.Core.Storage;

namespace AfsBench.Core.Settings;

public sealed class SettingsStore(AppPaths paths)
{
    private AppSettings? lastGood;

    /// <summary>Lê as configurações. Se o arquivo está em uso (outra tela salvando), devolve a última leitura boa.</summary>
    public AppSettings Load()
    {
        var raw = JsonFileStore.TryLoad(paths.SettingsFile, AfsBenchJsonContext.Default.AppSettings);
        if (raw is null)
            return File.Exists(paths.SettingsFile) && lastGood is { } known ? known : new AppSettings().Normalize();
        return lastGood = raw.Normalize();
    }

    public void Save(AppSettings settings) =>
        JsonFileStore.Save(paths.SettingsFile, settings.Normalize(), AfsBenchJsonContext.Default.AppSettings);
}
