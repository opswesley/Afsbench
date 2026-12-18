using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

/// <summary>Procura de jogos pelas pastas, num sistema de arquivos falso.</summary>
public sealed class GameFolderScannerTests
{
    private sealed class Fs : IGameFiles
    {
        private readonly Dictionary<string, long> files = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> text = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> dirs = new(StringComparer.OrdinalIgnoreCase);

        public Fs Add(string path, long size = 1000, string? content = null)
        {
            files[path] = size;
            if (content is not null)
                text[path] = content;
            for (var d = Path.GetDirectoryName(path); !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d))
                dirs.Add(d);
            return this;
        }

        public bool DirectoryExists(string dir) => dirs.Contains(dir.TrimEnd('\\')) || dirs.Contains(dir);
        public IReadOnlyList<string> Directories(string dir) =>
            [.. dirs.Where(d => string.Equals((Path.GetDirectoryName(d) ?? "").TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).OrderBy(d => d)];
        public IReadOnlyList<GameFile> Files(string dir) =>
            [.. files.Where(f => string.Equals((Path.GetDirectoryName(f.Key) ?? "").TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).Select(f => new GameFile(f.Key, f.Value))];
        public string? ReadText(string path) => text.GetValueOrDefault(path);
    }

    private static IReadOnlyList<LibraryGame> Run(Fs fs, string root = @"D:\Games", params LibraryGame[] known) =>
        new GameFolderScanner(fs).Scan([root], known);

    [Fact]
    public void Unity_Unreal_Godot_Crack_AreFound_WithMainExe()
    {
        var fs = new Fs()
            .Add(@"D:\Games\Hollow Knight\hollow_knight.exe", 600_000).Add(@"D:\Games\Hollow Knight\UnityPlayer.dll")
            .Add(@"D:\Games\Hollow Knight\hollow_knight_Data\globalgamemanagers")
            .Add(@"D:\Games\Fortnite Like\Launcher.exe", 100).Add(@"D:\Games\Fortnite Like\Engine\Binaries\ThirdParty\x.dll")
            .Add(@"D:\Games\Fortnite Like\Game\Binaries\Win64\Game-Win64-Shipping.exe", 90_000_000)
            .Add(@"D:\Games\Brotato\Brotato.exe", 90_000_000).Add(@"D:\Games\Brotato\Brotato.pck", 1)
            .Add(@"D:\Games\Cracked_Game_v1.2.3-CODEX\game.exe", 5_000_000).Add(@"D:\Games\Cracked_Game_v1.2.3-CODEX\steam_api64.dll").Add(@"D:\Games\Cracked_Game_v1.2.3-CODEX\CODEX.ini");
        var found = Run(fs);
        Assert.Equal(4, found.Count);
        Assert.Equal(@"D:\Games\Hollow Knight\hollow_knight.exe", found.Single(g => g.Name == "Hollow Knight").LaunchUri);
        Assert.Equal(@"D:\Games\Fortnite Like\Game\Binaries\Win64\Game-Win64-Shipping.exe", found.Single(g => g.Name == "Fortnite Like").LaunchUri);
        Assert.Contains(found, g => g.Name == "Brotato");
        Assert.Contains(found, g => g.Name == "Cracked Game");
        Assert.All(found, g => Assert.Equal("Pasta", g.Store));
    }

    [Fact]
    public void ToolsInstallersAndSmallFolders_AreIgnored()
    {
        var fs = new Fs()
            .Add(@"D:\Games\Redist\vcredist_x64.exe", 30_000_000).Add(@"D:\Games\Redist\steam_api.dll")
            .Add(@"D:\Games\Notepad Clone\notepad.exe", 2_000_000)
            .Add(@"D:\Games\Doom\Doom.exe", 20_000_000).Add(@"D:\Games\Doom\unins000.exe", 3_000_000).Add(@"D:\Games\Doom\steam_appid.txt")
            .Add(@"D:\Games\Doom\EasyAntiCheat\EasyAntiCheat_Setup.exe", 9_000_000);
        var found = Run(fs);
        Assert.Equal(["Doom"], found.Select(g => g.Name));
        Assert.EndsWith("Doom.exe", found[0].LaunchUri);
    }

    [Fact]
    public void VeryBigFolderWithGameLikeName_CountsWithoutEngineMarkers()
    {
        var fs = new Fs().Add(@"D:\Games\Grande Jogo\jogo.exe", 40_000_000).Add(@"D:\Games\Grande Jogo\dados.bin", 200_000_000)
            .Add(@"D:\Games\Tools\tool.exe", 5_000_000).Add(@"D:\Games\Tools\dados.bin", 200_000_000);
        Assert.Equal(["Grande Jogo"], Run(fs).Select(g => g.Name));
    }

    [Fact]
    public void PublisherFolders_AreOpened_OneLevel_AndGogInfoNamesTheGame()
    {
        var fs = new Fs()
            .Add(@"D:\Games\Editora\Jogo X\jogox.exe", 1000).Add(@"D:\Games\Editora\Jogo X\steam_api.dll")
            .Add(@"D:\Games\GOG Pasta\g.exe", 1000).Add(@"D:\Games\GOG Pasta\goggame-123.info", 10, "{\"name\":\"The Witcher\"}");
        var found = Run(fs);
        Assert.Contains(found, g => g.Name == "Jogo X");
        Assert.Contains(found, g => g.Name == "The Witcher");
    }

    [Fact]
    public void KnownStoreGames_AreNotDuplicated_ByFolderOrName()
    {
        var fs = new Fs().Add(@"D:\Games\Doom\Doom.exe", 1000).Add(@"D:\Games\Doom\steam_appid.txt")
            .Add(@"D:\Games\Outra Pasta\x.exe", 1000).Add(@"D:\Games\Outra Pasta\steam_api.dll");
        var known = new[] { new LibraryGame(@"D:\Games\Doom", "DOOM", "Steam"), new LibraryGame(@"E:\Steam\common\Zed", "Outra Pasta", "Steam") };
        Assert.Empty(Run(fs, known: known));
    }

    [Fact]
    public void Cancellation_StopsTheScan()
    {
        var fs = new Fs().Add(@"D:\Games\A\a.exe", 1).Add(@"D:\Games\A\steam_api.dll");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => new GameFolderScanner(fs).Scan([@"D:\Games"], [], cts.Token));
    }

    [Theory]
    [InlineData("Games", true)]
    [InlineData("Jogos", true)]
    [InlineData("SteamLibrary", true)]
    [InlineData("Epic Games", true)]
    [InlineData("GOG Games", true)]
    [InlineData("Windows", false)]
    [InlineData("Users", false)]
    public void DefaultRootNames(string name, bool expected) => Assert.Equal(expected, GameFolderScanner.IsDefaultRootName(name));

    [Fact]
    public void DefaultRoots_FindsGameFoldersPerDrive_AndProgramFilesGames()
    {
        var fs = new Fs().Add(@"D:\Jogos\x.txt").Add(@"D:\Docs\y.txt").Add(@"C:\Program Files\Foo Games\a.txt").Add(@"C:\Program Files\Bar\b.txt").Add(@"C:\SteamLibrary\z.txt");
        var roots = new GameFolderScanner(fs).DefaultRoots([@"C:\", @"D:\"]);
        Assert.Equivalent(new[] { @"D:\Jogos", @"C:\Program Files\Foo Games", @"C:\SteamLibrary" }, roots);
    }

    [Theory]
    [InlineData("Hollow_Knight_v1.4.3.2", "Hollow Knight")]
    [InlineData("Game Name [FitGirl Repack]", "Game Name")]
    [InlineData("CoolGame-GOG", "Cool Game")]
    public void CleanFolderName(string raw, string expected) => Assert.Equal(expected, GameFolderScanner.CleanFolderName(raw));

    [Fact]
    public void UninstallList_MapsPublishersToStores_AndSkipsLaunchers()
    {
        var picked = UninstallGames.Pick([
            new UninstallEntry("Diablo IV", "Blizzard Entertainment", @"D:\Diablo IV"),
            new UninstallEntry("Battle.net", "Blizzard Entertainment", @"C:\Battle.net"),
            new UninstallEntry("FC 25", "Electronic Arts", @"D:\EA\FC25"),
            new UninstallEntry("7-Zip", "Igor Pavlov", @"C:\7z")]).ToList();
        Assert.Equal([("Diablo IV", "Battle.net"), ("FC 25", "EA")], picked.Select(p => (p.Name, p.Store)));
    }
}
