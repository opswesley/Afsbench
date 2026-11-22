using System.Text.RegularExpressions;

namespace AfsBench.App.Tests;

public class ResourceTests
{
    // Ícones que o visual novo usa (dock, peças, ações e redes). Têm de existir mesmo antes das telas citarem.
    private static readonly string[] IconesObrigatorios =
    [
        "home", "cpu", "thermometer", "gauge", "gamepad", "wrench", "brush", "file-down",
        "memory", "gpu", "disk", "network", "monitor",
        "play", "stop", "save", "download", "refresh", "search", "check", "x", "alert", "shield", "power", "swap",
        "chevron-down", "external", "list", "layers", "repeat", "bolt", "fan", "clock", "hourglass",
        "twitch", "youtube", "tiktok"
    ];

    private static string RaizDoRepo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AfsBench.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Raiz do repositório não encontrada.");
    }

    private static HashSet<string> ChavesDeIcones()
    {
        var caminho = Path.Combine(RaizDoRepo(), "src", "AfsBench.App", "Theme", "Icons.axaml");
        Assert.True(File.Exists(caminho), "Theme/Icons.axaml não existe.");
        var texto = File.ReadAllText(caminho);
        return Regex.Matches(texto, @"x:Key=""(Icon\.[A-Za-z0-9-]+)""").Select(m => m.Groups[1].Value).ToHashSet();
    }

    [Fact]
    public void Icons_TodasAsChavesUsadasExistem()
    {
        var existentes = ChavesDeIcones();

        // Lista fixa do plano.
        foreach (var nome in IconesObrigatorios)
            Assert.Contains("Icon." + nome, existentes);

        // Tudo que as telas e controles citam.
        var src = Path.Combine(RaizDoRepo(), "src", "AfsBench.App");
        var usadas = new HashSet<string>();
        foreach (var pasta in new[] { "Views", "Controls" })
        {
            var dir = Path.Combine(src, pasta);
            if (!Directory.Exists(dir)) continue;
            foreach (var arq in Directory.EnumerateFiles(dir, "*.axaml", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(arq), @"Icon\.[A-Za-z0-9-]+"))
                    usadas.Add(m.Value);
        }
        foreach (var chave in usadas)
            Assert.Contains(chave, existentes);
    }
}
