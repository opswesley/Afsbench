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
    public void NoTable_IsEmpty() => Assert.Empty(Winget.ParseUpgradeTable("Nenhum pacote instalado encontrado que corresponda aos critérios."));
}
