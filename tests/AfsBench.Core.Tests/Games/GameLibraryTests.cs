using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

public sealed class GameLibraryTests
{
    private const string Manifest = """
        "AppState"
        {
            "appid"     "1245620"
            "name"      "ELDEN RING"
            "StateFlags"        "4"
            "installdir"        "ELDEN RING"
        }
        """;

    [Fact]
    public void Vdf_ReadsNestedValues()
    {
        var root = VdfReader.Parse(Manifest);
        Assert.Equal("ELDEN RING", root.Child("AppState")?.Get("name"));
        Assert.Equal("1245620", root.Child("appstate")?.Get("APPID"));
    }

    [Fact]
    public void Vdf_TooDeep_StopsWithoutCrashing()
    {
        var text = string.Concat(Enumerable.Repeat("\"a\" { ", 500)) + string.Concat(Enumerable.Repeat("} ", 500));
        var root = VdfReader.Parse(text);
        Assert.NotNull(root);
    }

    [Fact]
    public void SteamManifest_InstalledGame()
    {
        var g = SteamManifest.Read(Manifest);
        Assert.Equal(("ELDEN RING", "ELDEN RING"), g);
    }

    [Fact]
    public void SteamManifest_NotFullyInstalled_IsNull() =>
        Assert.Null(SteamManifest.Read(Manifest.Replace("\"4\"", "\"2\"")));

    [Fact]
    public void SteamManifest_Tools_AreSkipped() =>
        Assert.Null(SteamManifest.Read(Manifest.Replace("ELDEN RING\"\n", "Steamworks Common Redistributables\"\n")
            .Replace("\"name\"      \"ELDEN RING\"", "\"name\"      \"Steamworks Common Redistributables\"")));

    [Fact]
    public void Index_LongestFolderWins()
    {
        var index = new GameLibraryIndex(
        [
            new LibraryGame(@"D:\Games", "Pasta de jogos", "Outro"),
            new LibraryGame(@"D:\Games\Elden Ring", "ELDEN RING", "Steam"),
        ]);
        Assert.Equal("ELDEN RING", index.NameFor(@"D:\Games\Elden Ring\Game\eldenring.exe"));
        Assert.Equal("Pasta de jogos", index.NameFor(@"D:\Games\Outro\x.exe"));
        Assert.Null(index.NameFor(@"C:\Windows\notepad.exe"));
    }

    [Fact]
    public void Index_DoesNotMatchSiblingFolderWithSamePrefix()
    {
        var index = new GameLibraryIndex([new LibraryGame(@"D:\Games\Doom", "DOOM", "Steam")]);
        Assert.Null(index.NameFor(@"D:\Games\DoomEternal\doom.exe"));
    }

    [Fact]
    public void RiotManifest_ReadsInstallPath()
    {
        const string yaml = """
            auto_patching_enabled_by_player: false
            product_install_full_path: "Z:/Riot Games/VALORANT/live"
            product_install_root: "Z:/Riot Games"
            """;
        Assert.Equal(@"Z:\Riot Games\VALORANT\live", RiotManifest.InstallPath(yaml));
        Assert.Null(RiotManifest.InstallPath("outra: coisa"));
    }
}
