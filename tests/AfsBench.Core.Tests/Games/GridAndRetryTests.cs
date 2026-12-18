using System.Text;
using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

/// <summary>SteamGridDB (chave opcional) e a nova tentativa de "sem resultado" a cada 14 dias: rede e arquivos falsos.</summary>
public sealed class GridAndRetryTests
{
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];

    private sealed class Files : ICoverFiles
    {
        public Dictionary<string, byte[]> Disk { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool Exists(string path) => Disk.ContainsKey(path);
        public byte[]? ReadAllBytes(string path) => Disk.GetValueOrDefault(path);
        public bool WriteAllBytes(string path, byte[] data) { Disk[path] = data; return true; }
        public void Delete(string path) => Disk.Remove(path);
    }

    private sealed class Http : ICoverHttp
    {
        public List<(string Url, string? Bearer)> Calls { get; } = [];
        public Dictionary<string, CoverHttpReply> Replies { get; } = [];
        public Task<CoverHttpReply> GetAsync(string url, CancellationToken ct = default, string? bearer = null)
        {
            Calls.Add((url, bearer));
            return Task.FromResult(Replies.GetValueOrDefault(url) ?? new CoverHttpReply(404, null));
        }
    }

    private static CoverHttpReply Json(string s) => new(200, Encoding.UTF8.GetBytes(s));

    private const string EmptySteam = "{\"total\":0,\"items\":[]}";

    [Fact]
    public async Task WithKey_GamesSteamDoesNotKnow_UseSteamGridDb_WithBearer()
    {
        var http = new Http();
        http.Replies[StoreCoverService.SearchUrl("League of Legends")] = Json(EmptySteam);
        http.Replies[StoreCoverService.GridSearchUrl("League of Legends")] = Json("{\"success\":true,\"data\":[{\"id\":77,\"name\":\"League of Legends\"}]}");
        http.Replies[StoreCoverService.GridImagesUrl(77)] = Json("{\"data\":[{\"url\":\"https://cdn2.steamgriddb.com/grid/a.jpg\"}]}");
        http.Replies["https://cdn2.steamgriddb.com/grid/a.jpg"] = new CoverHttpReply(200, Jpg);
        var files = new Files();
        var svc = new StoreCoverService(http, files, @"C:\c", () => "SEGREDO");
        var got = await svc.ResolveAsync(new CoverRequest("lol", "League of Legends", null));
        Assert.NotNull(got);
        Assert.True(files.Exists(got!));
        Assert.Contains(http.Calls, c => c.Url == StoreCoverService.GridImagesUrl(77) && c.Bearer == "SEGREDO");
        // A imagem vem de um CDN: a chave não vai junto.
        Assert.Contains(http.Calls, c => c.Url.Contains("cdn2.") && c.Bearer is null);
        // Steam (loja) nunca recebe a chave.
        Assert.All(http.Calls.Where(c => c.Url.Contains("steampowered")), c => Assert.Null(c.Bearer));
        Assert.Contains("dimensions=600x900", StoreCoverService.GridImagesUrl(77));
        Assert.Contains("nsfw=false", StoreCoverService.GridImagesUrl(77));
    }

    [Fact]
    public async Task WithoutKey_SteamGridDbIsNeverCalled()
    {
        var http = new Http();
        http.Replies[StoreCoverService.SearchUrl("League of Legends")] = Json(EmptySteam);
        var svc = new StoreCoverService(http, new Files(), @"C:\c", () => "  ");
        Assert.Null(await svc.ResolveAsync(new CoverRequest("lol", "League of Legends", null)));
        Assert.DoesNotContain(http.Calls, c => c.Url.Contains("steamgriddb"));
    }

    [Fact]
    public void GridParsing_PicksExactNameAndOnlyHttpsImages()
    {
        Assert.Equal(5, StoreCoverService.GridBestMatch("Hades", "{\"data\":[{\"id\":4,\"name\":\"Hades II\"},{\"id\":5,\"name\":\"Hades\"}]}"));
        Assert.Null(StoreCoverService.GridBestMatch("Hades", "{\"data\":[{\"id\":4,\"name\":\"Outro\"}]}"));
        Assert.Null(StoreCoverService.GridBestMatch("Hades", "lixo"));
        Assert.Equal(["https://x/a.png"], StoreCoverService.GridImageUrls("{\"data\":[{\"url\":\"http://x/b.png\"},{\"url\":\"https://x/a.png\"}]}"));
    }

    [Fact]
    public async Task NoMatch_IsRememberedFor14Days_ThenTriedAgain()
    {
        var now = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var http = new Http();
        http.Replies[StoreCoverService.SearchUrl("Jogo Raro")] = Json(EmptySteam);
        var svc = new StoreCoverService(http, new Files(), @"C:\c", null, () => now);
        var req = new CoverRequest("raro", "Jogo Raro", null);
        Assert.Null(await svc.ResolveAsync(req));
        Assert.Single(http.Calls);
        Assert.True(svc.IsNoMatch("raro"));
        now = now.AddDays(13);
        Assert.Null(await svc.ResolveAsync(req));
        Assert.Single(http.Calls); // ainda lembrando
        now = now.AddDays(2);
        Assert.False(svc.IsNoMatch("raro"));
        Assert.Null(await svc.ResolveAsync(req));
        Assert.Equal(2, http.Calls.Count); // venceu: perguntou de novo
    }
}
