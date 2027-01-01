using AfsBench.Windows.Apps;

namespace AfsBench.Windows.Tests.Apps;

/// <summary>Só o leitor da tabela: o winget de verdade nunca roda nos testes.</summary>
public class WingetTests
{
    [Fact]
    public void ParsesThePortugueseTable()
    {
        const string output = """
               -
            Nome                    ID                    Versão       Disponível   Origem
            --------------------------------------------------------------------------------
            Discord                 Discord.Discord       1.0.9170     1.0.9180     winget
            Mozilla Firefox (x64 pt Mozilla.Firefox       132.0.1      133.0        winget
            2 atualizações disponíveis.
            """;
        var list = Winget.ParseUpgradeTable(output);
        Assert.Equal(2, list.Count);
        Assert.Equal(new AppUpdate("Discord", "Discord.Discord", "1.0.9170", "1.0.9180"), list[0]);
        Assert.Equal("Mozilla.Firefox", list[1].Id);
        Assert.Equal("133.0", list[1].Available);
    }

    // A animação do winget (\r) vem na mesma linha do cabeçalho.
    [Fact]
    public void ProgressAnimationBeforeTheHeader_IsIgnored()
    {
        var output = "\r   - \r   \\ \rName      Id               Version Available Source\r\n"
            + "---------------------------------------------------\r\n"
            + "7-Zip     7zip.7zip        23.01   24.08     winget\r\n";
        Assert.Equal("7zip.7zip", Winget.ParseUpgradeTable(output).Single().Id);
    }

    [Fact]
    public void ParsesTheEnglishTable()
    {
        const string output = """
            Name      Id               Version Available Source
            ---------------------------------------------------
            7-Zip     7zip.7zip        23.01   24.08     winget
            1 upgrades available.
            """;
        Assert.Equal("7zip.7zip", Winget.ParseUpgradeTable(output).Single().Id);
    }

    [Fact]
    public void ParsesTheSearchTable_AndDropsOddIds()
    {
        const string output = """
            Nome            ID                     Versão   Correspondência Origem
            ----------------------------------------------------------------------
            Hollow Launcher Team.HollowLauncher    1.2.0                    winget
            Coisa estranha  bad&id                 1.0                      winget
            Minecraft Laun  9PGW18NPBZV5           Unknown                  msstore
            """;
        var list = Winget.ParseSearchTable(output);
        Assert.Equal(["Team.HollowLauncher", "9PGW18NPBZV5"], list.Select(p => p.Id));
    }

    [Fact]
    public void Catalog_HasUniqueSafeIds()
    {
        Assert.Equal(Winget.Catalog.Count, Winget.Catalog.Select(a => a.WingetId).Distinct().Count());
        Assert.All(Winget.Catalog, a => Assert.True(Winget.SafeId(a.WingetId), a.WingetId));
    }

    [Fact]
    public void Catalog_TemDevEFormatar()
    {
        var categorias = Winget.Catalog.Select(a => a.Category).Distinct().ToList();
        Assert.Contains("Dev", categorias);
        Assert.Contains("Antes e depois de formatar", categorias);
        Assert.Contains(Winget.Catalog, a => a.Name == "Firefox Developer Edition" && a.Category == "Navegador");
        Assert.Contains(Winget.Catalog, a => a.Name == "WhatsApp" && a.Category == "Conversa");
        string[] dev = ["Visual Studio Code", "Visual Studio Community", "Git", "GitHub Desktop", "GitHub CLI", "Node.js LTS", "Python 3", ".NET SDK",
            "Windows Terminal", "PowerShell 7", "Docker Desktop", "Postman", "HeidiSQL", "PuTTY", "Sublime Text", "JetBrains Toolbox"];
        Assert.All(dev, n => Assert.Contains(Winget.Catalog, a => a.Name == n && a.Category == "Dev"));
        string[] formatar = ["Rufus", "Ventoy", "DDU", "Malwarebytes", "Snappy Driver Installer"];
        Assert.All(formatar, n => Assert.Contains(Winget.Catalog, a => a.Name.StartsWith(n) && a.Category == "Antes e depois de formatar"));
    }

    [Fact]
    public void Catalog_IdsUnicos()
    {
        Assert.Equal(Winget.Catalog.Count, Winget.Catalog.Select(a => a.WingetId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(Winget.Catalog.Count, Winget.Catalog.Select(a => a.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Catalog_TodoIconKeyExiste()
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz is not null && !Directory.Exists(Path.Combine(raiz.FullName, "src", "AfsBench.App", "Assets", "AppIcons")))
            raiz = raiz.Parent;
        Assert.NotNull(raiz);
        var pasta = Path.Combine(raiz.FullName, "src", "AfsBench.App", "Assets", "AppIcons");
        Assert.True(File.Exists(Path.Combine(pasta, "LICENSE.txt")));
        foreach (var chave in Winget.Catalog.Select(a => a.IconKey).Where(k => k is not null).Distinct())
        {
            var arquivo = Path.Combine(pasta, chave + ".png");
            Assert.True(File.Exists(arquivo), $"falta {chave}.png");
            // PNG de 64x64: assinatura de 8 bytes, depois o cabeçalho IHDR com largura e altura.
            var cab = File.ReadAllBytes(arquivo).Take(24).ToArray();
            Assert.Equal([0x89, 0x50, 0x4E, 0x47], cab[..4]);
            Assert.Equal((64, 64), (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(cab.AsSpan(16)), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(cab.AsSpan(20))));
        }
        // E cada PNG da pasta é de algum programa (nada sobrando).
        var usados = Winget.Catalog.Select(a => a.IconKey).Where(k => k is not null).ToHashSet();
        Assert.All(Directory.GetFiles(pasta, "*.png"), f => Assert.Contains(Path.GetFileNameWithoutExtension(f), usados));
    }

    [Fact]
    public void IsInstalled_PrefixoComIgualPedeNomeIgual()
    {
        var git = Winget.Catalog.Single(a => a.Name == "Git");
        Assert.True(Winget.IsInstalled(git, new HashSet<string> { "Git" }));
        Assert.False(Winget.IsInstalled(git, new HashSet<string> { "GitHub Desktop" }));
    }

    [Theory]
    [InlineData(@"""C:\Windows\explorer.exe"",0", true)]
    [InlineData(@"C:\Windows\explorer.exe,0", true)]
    [InlineData(@"C:\Windows\explorer.exe", true)]
    [InlineData(@"C:\Windows\nao-existe-nada.exe,0", false)]
    [InlineData(@"C:\Windows\System32\drivers\etc\hosts", false)]
    [InlineData("", false)]
    public void IconFileOf_AceitaSoExeQueExiste(string campo, bool acha) =>
        Assert.Equal(acha, Winget.IconFileOf(campo) is not null);

    [Fact]
    public void NoTable_IsEmpty() => Assert.Empty(Winget.ParseUpgradeTable("Nenhum pacote instalado encontrado que corresponda aos critérios."));
}
