using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

/// <summary>Capas do FPS esperado: endereços da Steam e da Microsoft Store, ids do catálogo e o cache (sem rede).</summary>
public sealed class GameCoversTests
{
    private const string SteamJson = """
        {"response":{"store_items":[
          {"item_type":0,"id":2807960,"success":1,"appid":2807960,"name":"Battlefield 6",
           "assets":{"asset_url_format":"steam/apps/2807960/${FILENAME}?t=1794834044",
                     "header":"d7ae/header.jpg","library_capsule":"5efba891507f611d94ef6685cc2af7cd0640f55d/library_capsule.jpg"}},
          {"item_type":0,"id":1962663,"success":1,"appid":1962663,
           "assets":{"asset_url_format":"steam/apps/1962663/${FILENAME}?t=1","header":"c5be/header.jpg","hero_capsule":"737f9f/hero_capsule.jpg"}},
          {"item_type":0,"id":570,"success":1,"appid":570,
           "assets":{"asset_url_format":"steam/apps/570/${FILENAME}?t=2","header":"6cdd/header.jpg"}},
          {"item_type":0,"id":999,"success":2}
        ]}}
        """;

    [Fact]
    public void Steam_BuildsTheLibraryCapsuleUrl()
    {
        var urls = GameCovers.SteamCoverUrls(SteamJson);
        Assert.Equal("https://shared.steamstatic.com/store_item_assets/steam/apps/2807960/5efba891507f611d94ef6685cc2af7cd0640f55d/library_capsule.jpg?t=1794834044", urls[2807960]);
        // Sem capa da biblioteca: a hero_capsule (também vertical); sem as duas, o cabeçalho. Sem assets: fica de fora.
        Assert.Equal("https://shared.steamstatic.com/store_item_assets/steam/apps/1962663/737f9f/hero_capsule.jpg?t=1", urls[1962663]);
        Assert.Equal("https://shared.steamstatic.com/store_item_assets/steam/apps/570/6cdd/header.jpg?t=2", urls[570]);
        Assert.False(urls.ContainsKey(999));
    }

    [Fact]
    public void Steam_RequestCarriesTheIdsEncoded()
    {
        var url = GameCovers.SteamRequestUrl([730, 570]);
        Assert.StartsWith("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=", url);
        var input = Uri.UnescapeDataString(url[(url.IndexOf('=') + 1)..]);
        Assert.Equal("""{"ids":[{"appid":730},{"appid":570}],"context":{"language":"english","country_code":"US"},"data_request":{"include_assets":true}}""", input);
        Assert.DoesNotContain("{", url[(url.IndexOf('=') + 1)..]);
    }

    [Fact]
    public void Steam_EmptyOrStrangeAnswer_GivesNothing()
    {
        Assert.Empty(GameCovers.SteamCoverUrls("{}"));
        Assert.Empty(GameCovers.SteamCoverUrls("""{"response":{}}"""));
        Assert.Empty(GameCovers.SteamCoverUrls("[]"));
        Assert.Empty(GameCovers.SteamCoverUrls("""{"response":5}"""));
    }

    [Fact]
    public void Microsoft_FindsThePoster()
    {
        const string json = """
            {"Products":[{"LocalizedProperties":[{"Images":[
              {"ImagePurpose":"Logo","Uri":"//store-images.s-microsoft.com/image/apps.1.logo"},
              {"ImagePurpose":"Poster","Uri":"//store-images.s-microsoft.com/image/apps.43432.poster","Width":1440},
              {"ImagePurpose":"BoxArt","Uri":"//store-images.s-microsoft.com/image/apps.1.box"}]}]}]}
            """;
        Assert.Equal("https://store-images.s-microsoft.com/image/apps.43432.poster?w=600", GameCovers.MsPosterUrl(json));
        Assert.Null(GameCovers.MsPosterUrl("""{"Products":[{"LocalizedProperties":[{"Images":[{"ImagePurpose":"Logo","Uri":"//x/y"}]}]}]}"""));
        Assert.Null(GameCovers.MsPosterUrl("""{"Products":[]}"""));
        // Itens que não são objeto são pulados, sem exceção.
        Assert.Equal("https://store-images.s-microsoft.com/image/apps.9.poster?w=600", GameCovers.MsPosterUrl("""
            {"Products":[7,"x",{"LocalizedProperties":[null,{"Images":[1,"y",{"ImagePurpose":"Poster","Uri":"//store-images.s-microsoft.com/image/apps.9.poster"}]}]}]}
            """));
        Assert.Null(GameCovers.MsPosterUrl("[]"));
        Assert.Null(GameCovers.MsPosterUrl("""{"Products":[{"LocalizedProperties":"z"}]}"""));
        Assert.EndsWith("bigIds=9N1NLJK9SKRN&market=US&languages=en-US", GameCovers.MsRequestUrl("9N1NLJK9SKRN"));
    }

    [Fact]
    public void EveryCatalogGame_HasACoverId()
    {
        foreach (var g in FpsEstimator.Games.Where(g => !g.Estimated))
            Assert.True(g.SteamAppId is > 0 || !string.IsNullOrWhiteSpace(g.MsStoreId), $"{g.Name} sem id de capa");
        Assert.Equal(730, FpsEstimator.Games.Single(g => g.Name == "Counter-Strike 2").SteamAppId);
        Assert.Equal("9PNZH065X7PV", FpsEstimator.Games.Single(g => g.Name == "Alan Wake 2").MsStoreId);
        Assert.Equal(FpsEstimator.Games.Count(g => g.Estimated) + FpsEstimator.Games.Count(g => g.SteamAppId is not null) + 5, FpsEstimator.Games.Count);
        Assert.Equal(5, FpsEstimator.Games.Count(g => g.MsStoreId is not null));
    }

    [Theory]
    [InlineData("God of War Ragnarök", "god-of-war-ragnarok")]
    [InlineData("Baldur's Gate 3", "baldur-s-gate-3")]
    [InlineData("The Witcher 3: Wild Hunt", "the-witcher-3-wild-hunt")]
    [InlineData(@"..\..\Windows\system32", "windows-system32")]
    [InlineData("CON", "con")]
    [InlineData("::", "jogo")]
    public void FileName_IsSafe(string game, string file) => Assert.Equal(file, GameCovers.FileName(game));

    [Fact]
    public void FileName_IsUniqueAndValidForTheWholeCatalog()
    {
        var names = FpsEstimator.Games.Select(g => GameCovers.FileName(g.Name)).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.All(names, n => Assert.True(n.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !n.Contains('.')));
    }

    [Fact]
    public void Cache_SavesWholeFileAndFindsIt()
    {
        var dir = Path.Combine(Path.GetTempPath(), "afsbench-capas-" + Guid.NewGuid().ToString("N"));
        try
        {
            var cache = new CoverCache(dir);
            Assert.Null(cache.Find("Elden Ring"));
            byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
            Assert.True(cache.Save("Elden Ring", jpeg));
            Assert.Equal(Path.Combine(dir, "elden-ring.jpg"), cache.Find("elden ring"));
            Assert.Equal(jpeg, File.ReadAllBytes(cache.Find("Elden Ring")!));
            Assert.Empty(Directory.GetFiles(dir, "*.baixando"));
            Assert.False(cache.Save("Starfield", []));
            Assert.False(cache.Save("Starfield", new byte[GameCovers.MaxBytes + 1]));
            Assert.Null(cache.Find("Starfield"));
            cache.Delete("Elden Ring");
            Assert.Null(cache.Find("Elden Ring"));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Extension_ComesFromTheBytes()
    {
        Assert.Equal(".jpg", GameCovers.Extension([0xFF, 0xD8, 0xFF, 0xDB]));
        Assert.Equal(".png", GameCovers.Extension([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A]));
        Assert.Equal(".webp", GameCovers.Extension("RIFF\0\0\0\0WEBPVP8 "u8));
        Assert.Equal(".img", GameCovers.Extension([1, 2, 3]));
    }

    // O servidor devolveu uma página de erro (HTML) no lugar da imagem: não vira capa guardada.
    [Fact]
    public void Save_RefusesWhatIsNotAnImage()
    {
        var dir = Path.Combine(Path.GetTempPath(), "afsbench-capas", Guid.NewGuid().ToString("N"));
        try
        {
            var cache = new CoverCache(dir);
            Assert.False(cache.Save("Elden Ring", "<html>erro</html>"u8.ToArray()));
            Assert.Null(cache.Find("Elden Ring"));
            Assert.True(GameCovers.IsImage([0x89, 0x50, 0x4E, 0x47, 1]));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }
}
