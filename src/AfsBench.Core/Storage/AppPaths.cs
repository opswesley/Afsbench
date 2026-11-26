namespace AfsBench.Core.Storage;

public sealed class AppPaths(string root)
{
    public static AppPaths Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AfsBench"));

    public string Root { get; } = root;
    public string InventoryFile => Path.Combine(Root, "inventory.json");
    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string LogsDir => Path.Combine(Root, "logs");
    /// <summary>Capas dos jogos do FPS esperado, baixadas uma vez e guardadas.</summary>
    public string CoversDir => Path.Combine(Root, "capas");
}
