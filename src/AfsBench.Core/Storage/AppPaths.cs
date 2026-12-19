namespace AfsBench.Core.Storage;

public sealed class AppPaths(string root, string? documentsRoot = null)
{
    public static AppPaths Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AfsBench"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AfsBench"));

    /// <summary>Pasta do usuário em Documentos\AfsBench, onde ficam os arquivos que ele vai querer achar (relatórios etc.). Nos testes fica dentro da pasta de teste.</summary>
    public string DocumentsRoot { get; } = documentsRoot ?? Path.Combine(root, "documentos");

    /// <summary>Documentos\AfsBench\Relatórios: cada relatório ganha a sua própria pasta, com data e hora.</summary>
    public string ReportsDir => Path.Combine(DocumentsRoot, "Relatórios");

    public string Root { get; } = root;
    public string InventoryFile => Path.Combine(Root, "inventory.json");
    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string LogsDir => Path.Combine(Root, "logs");
    /// <summary>Capas dos jogos do FPS esperado, baixadas uma vez e guardadas.</summary>
    public string CoversDir => Path.Combine(Root, "capas");
}
