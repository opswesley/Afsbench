using System.Text;
using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

/// <summary>Capas da loja Steam: rede e arquivos são falsos, nada sai do teste.</summary>
public sealed class StoreCoversTests
{
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 9, 9, 9];

    private sealed class FakeFiles : ICoverFiles
    {
        public Dictionary<string, byte[]> Disk { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool Exists(string path) => Disk.ContainsKey(path);
        public byte[]? ReadAllBytes(string path) => Disk.GetValueOrDefault(path);
        public bool WriteAllBytes(string path, byte[] data) { Disk[path] = data; return true; }
        public void Delete(string path) => Disk.Remove(path);
    }

    private sealed class FakeHttp : ICoverHttp
    {
        public List<string> Urls { get; } = [];
        public Dictionary<string, CoverHttpReply> Replies { get; } = [];
        public bool Offline { get; set; }
        public List<string?> Bearers { get; } = [];
        public Task<CoverHttpReply> GetAsync(string url, CancellationToken ct = default, string? bearer = null)
        {
            Urls.Add(url);
            Bearers.Add(bearer);
            if (Offline)
                return Task.FromResult(new CoverHttpReply(0, null));
            return Task.FromResult(Replies.GetValueOrDefault(url) ?? new CoverHttpReply(404, null));
        }
    }

    private static CoverHttpReply Search(params (string Type, string Name, int Id)[] items) => new(200, Encoding.UTF8.GetBytes(
        "{\"total\":" + items.Length + ",\"items\":[" + string.Join(",", items.Select(i => $"{{\"type\":\"{i.Type}\",\"name\":\"{i.Name}\",\"id\":{i.Id}}}")) + "]}"));

    private static (StoreCoverService Svc, FakeHttp Http, FakeFiles Files) Make()
    {
        var http = new FakeHttp();
        var files = new FakeFiles();
        return (new StoreCoverService(http, files, @"C:\capas"), http, files);
    }

    [Theory]
    [InlineData("Black Myth: Wukong", "black myth wukong")]
    [InlineData("  CYBERPUNK 2077™ ", "cyberpunk 2077")]
    [InlineData("Dragon's Dogma 2", "dragons dogma 2")]
    [InlineData("Ragnarök", "ragnarok")]
    [InlineData("Tom & Jerry", "tom and jerry")]
    public void NormalizeName_RemovesPunctuationAccentsAndCase(string raw, string expected) =>
        Assert.Equal(expected, StoreCoverService.NormalizeName(raw));

    [Fact]
    public void BestMatch_ExactNormalizedName_Wins()
    {
        var json = Encoding.UTF8.GetString(Search(("app", "Cyberpunk 2077: Phantom Liberty", 2138330), ("app", "Cyberpunk 2077", 1091500)).Body!);
        Assert.Equal(1091500, StoreCoverService.BestMatch("cyberpunk 2077", json));
    }

    [Fact]
    public void BestMatch_StartsWithAndSimilarLength_Accepted_ButFarLengthRejected()
    {
        // "red dead redemption 2" (21) vs "red dead redemption 2 ultimate edition" é bem mais longo: não é certeza.
        var longer = Encoding.UTF8.GetString(Search(("app", "Red Dead Redemption 2 Ultimate Edition", 1)).Body!);
        Assert.Null(StoreCoverService.BestMatch("Red Dead Redemption 2", longer));
        var far = Encoding.UTF8.GetString(Search(("app", "Phantom Blade Zero Deluxe", 7)).Body!);
        Assert.Null(StoreCoverService.BestMatch("Phantom Blade Zero", far)); // 18/25 = 0,72
        var near = Encoding.UTF8.GetString(Search(("app", "Sea of Thieves 2", 9)).Body!);
        Assert.Equal(9, StoreCoverService.BestMatch("Sea of Thieves", near)); // 14/16 = 0,87
    }

    [Fact]
    public void BestMatch_NoConfidentMatch_ReturnsNull_AndIgnoresSoundtracksAndBadJson()
    {
        var json = Encoding.UTF8.GetString(Search(("app", "Cyberpunk 2077 Soundtrack", 5), ("sub", "Cyberpunk 2077", 6), ("app", "Outro Jogo", 8)).Body!);
        Assert.Null(StoreCoverService.BestMatch("Cyberpunk 2077", json));
        Assert.Null(StoreCoverService.BestMatch("Cyberpunk 2077", "isso não é json"));
        Assert.Null(StoreCoverService.BestMatch("", json));
    }

    [Fact]
    public void SteamAppIdOf_ReadsOnlySteamUris()
    {
        Assert.Equal(1091500, StoreCoverService.SteamAppIdOf(new LibraryGame(@"C:\x", "Cyberpunk 2077", "Steam", "steam://rungameid/1091500")));
        Assert.Null(StoreCoverService.SteamAppIdOf(new LibraryGame(@"C:\x", "Fortnite", "Epic", "com.epicgames.launcher://apps/x")));
        Assert.Null(StoreCoverService.SteamAppIdOf(new LibraryGame(@"C:\x", "Manual", "Portátil", @"C:\x\a.exe", true)));
    }

    [Fact]
    public void FileId_IsStableSafeAndDistinct()
    {
        var a = StoreCoverService.FileId(@"D:\Jogos\GTA VI\gta6.exe");
        Assert.Equal(a, StoreCoverService.FileId(@"D:\Jogos\GTA VI\gta6.exe"));
        Assert.NotEqual(a, StoreCoverService.FileId(@"D:\Jogos\GTA VI\gta7.exe"));
        Assert.DoesNotContain('\\', a);
        Assert.DoesNotContain(':', a);
    }

    [Fact]
    public async Task SteamGame_DownloadsPortrait_SavesIt_AndNeverDownloadsAgain()
    {
        var (svc, http, files) = Make();
        http.Replies[StoreCoverService.PortraitUrl(1091500)] = new CoverHttpReply(200, Jpg);
        var req = new CoverRequest("steam://rungameid/1091500", "Cyberpunk 2077", 1091500);

        var file = await svc.ResolveAsync(req);
        Assert.NotNull(file);
        Assert.EndsWith(".jpg", file);
        Assert.Contains(file!, files.Disk.Keys);
        Assert.Equal([StoreCoverService.PortraitUrl(1091500)], http.Urls); // com o id, nem busca por nome
        Assert.Equal(file, svc.Find(req.Key));

        http.Urls.Clear();
        Assert.Equal(file, await svc.ResolveAsync(req)); // cache: nenhuma chamada de rede
        Assert.Empty(http.Urls);
    }

    [Fact]
    public async Task SteamGame_FallsBackToHeader_WhenPortraitMissing()
    {
        var (svc, http, _) = Make();
        http.Replies[StoreCoverService.HeaderUrl(7)] = new CoverHttpReply(200, Png);
        var file = await svc.ResolveAsync(new CoverRequest("k", "X", 7));
        Assert.EndsWith(".png", file);
        Assert.Equal([StoreCoverService.PortraitUrl(7), GameCovers.SteamRequestUrl([7]), StoreCoverService.HeaderUrl(7)], http.Urls);
    }

    [Fact]
    public async Task NewSteamGame_PortraitGives404_UsesTheAddressFromTheStoreApi()
    {
        // Jogos novos da Steam (FC 27, Forza Horizon 6...) não têm mais o endereço antigo: o certo vem da API, com um código no caminho.
        var (svc, http, _) = Make();
        http.Replies[GameCovers.SteamRequestUrl([4080220])] = new CoverHttpReply(200, Encoding.UTF8.GetBytes(
            """{"response":{"store_items":[{"appid":4080220,"assets":{"asset_url_format":"steam/apps/4080220/${FILENAME}?t=1","library_capsule":"abc123/library_600x900.jpg"}}]}}"""));
        http.Replies["https://shared.steamstatic.com/store_item_assets/steam/apps/4080220/abc123/library_600x900.jpg?t=1"] = new CoverHttpReply(200, Jpg);
        var file = await svc.ResolveAsync(new CoverRequest("k", "EA SPORTS FC 27", 4080220));
        Assert.EndsWith(".jpg", file);
        Assert.Equal(3, http.Urls.Count); // retrato antigo (404), API e a capa certa; o cabeçalho nem é pedido
    }

    [Fact]
    public async Task NonSteamGame_FoundByName_UsesThatAppsArt()
    {
        var (svc, http, _) = Make();
        http.Replies[StoreCoverService.SearchUrl("Red Dead Redemption 2")] = Search(("app", "Red Dead Redemption 2", 1174180));
        http.Replies[StoreCoverService.PortraitUrl(1174180)] = new CoverHttpReply(200, Jpg);
        var file = await svc.ResolveAsync(new CoverRequest(@"D:\Jogos\RDR2\RDR2.exe", "Red Dead Redemption 2", null));
        Assert.NotNull(file);
        Assert.Contains("term=Red%20Dead%20Redemption%202", http.Urls[0]);
        Assert.Contains("cc=br&l=portuguese", http.Urls[0]);
        Assert.StartsWith("https://store.steampowered.com/api/storesearch/", http.Urls[0]);
        Assert.All(http.Urls, u => Assert.True(u.StartsWith("https://store.steampowered.com/") || u.StartsWith("https://cdn.cloudflare.steamstatic.com/")));
    }

    [Fact]
    public async Task NoMatch_IsRemembered_AndOnlyManualRefreshTriesAgain()
    {
        var (svc, http, _) = Make();
        http.Replies[StoreCoverService.SearchUrl("GTA VI")] = Search(("app", "Outra coisa", 1));
        var req = new CoverRequest(@"D:\x\gta6.exe", "GTA VI", null);
        Assert.Null(await svc.ResolveAsync(req));
        Assert.True(svc.IsNoMatch(req.Key));
        Assert.Single(http.Urls);

        Assert.Null(await svc.ResolveAsync(req)); // não repete sozinho
        Assert.Single(http.Urls);

        // "Atualizar capa" (force) tenta de novo, e agora a loja tem o jogo.
        http.Replies[StoreCoverService.SearchUrl("GTA VI")] = Search(("app", "GTA VI", 99));
        http.Replies[StoreCoverService.PortraitUrl(99)] = new CoverHttpReply(200, Jpg);
        var file = await svc.ResolveAsync(req, force: true);
        Assert.NotNull(file);
        Assert.False(svc.IsNoMatch(req.Key));
    }

    [Fact]
    public async Task Offline_FailsQuietly_AndIsNotRemembered()
    {
        var (svc, http, files) = Make();
        http.Offline = true;
        var req = new CoverRequest("k", "Cyberpunk 2077", null);
        Assert.Null(await svc.ResolveAsync(req));
        Assert.False(svc.IsNoMatch(req.Key));
        Assert.Empty(files.Disk);

        // Voltou a internet: tenta de novo e acha.
        http.Offline = false;
        http.Replies[StoreCoverService.SearchUrl("Cyberpunk 2077")] = Search(("app", "Cyberpunk 2077", 1091500));
        http.Replies[StoreCoverService.PortraitUrl(1091500)] = new CoverHttpReply(200, Jpg);
        Assert.NotNull(await svc.ResolveAsync(req));
    }

    [Fact]
    public async Task OfflineWithKnownAppId_DoesNotMarkNoMatch()
    {
        var (svc, http, _) = Make();
        http.Offline = true;
        Assert.Null(await svc.ResolveAsync(new CoverRequest("k", "X", 5)));
        Assert.False(svc.IsNoMatch("k"));
    }

    [Fact]
    public async Task UserImage_BeatsEverything_AndRemoveGoesBack()
    {
        var (svc, http, files) = Make();
        http.Replies[StoreCoverService.PortraitUrl(5)] = new CoverHttpReply(200, Jpg);
        var req = new CoverRequest("k", "X", 5);
        var store = await svc.ResolveAsync(req);
        files.Disk[@"D:\fotos\minha.png"] = Png;

        Assert.True(svc.SetLocal("k", @"D:\fotos\minha.png"));
        var mine = svc.FindLocal("k");
        Assert.EndsWith(".png", mine);
        Assert.Equal(mine, svc.Find("k"));
        http.Urls.Clear();
        Assert.Equal(mine, await svc.ResolveAsync(req, force: true)); // nem "atualizar" passa por cima da escolha dele
        Assert.Empty(http.Urls);

        svc.RemoveLocal("k");
        Assert.Null(svc.FindLocal("k"));
        Assert.Equal(store, svc.Find("k")); // volta a da loja, que ficou guardada
    }

    [Fact]
    public void SetLocal_RejectsNonImagesAndMissingFiles()
    {
        var (svc, _, files) = Make();
        files.Disk[@"D:\x\nota.txt"] = Encoding.UTF8.GetBytes("não sou imagem");
        Assert.False(svc.SetLocal("k", @"D:\x\nota.txt"));
        Assert.False(svc.SetLocal("k", @"D:\x\nao-existe.png"));
        Assert.Null(svc.FindLocal("k"));
    }

    [Fact]
    public async Task HtmlInsteadOfImage_IsNotSaved()
    {
        var (svc, http, files) = Make();
        http.Replies[StoreCoverService.PortraitUrl(5)] = new CoverHttpReply(200, Encoding.UTF8.GetBytes("<html>erro</html>"));
        http.Replies[StoreCoverService.HeaderUrl(5)] = new CoverHttpReply(200, Encoding.UTF8.GetBytes("<html>erro</html>"));
        Assert.Null(await svc.ResolveAsync(new CoverRequest("k", "X", 5)));
        Assert.Empty(files.Disk);
    }
}
