using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using Avalonia;
using Avalonia.Media;

namespace AfsBench.App.Tests;

/// <summary>Capas do FPS esperado: Biblioteca, depois o cache, depois a letra com o download em segundo plano (sem rede).</summary>
[Collection("Headless")]
public sealed class GameCoverProviderTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "afsbench-capas-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, true);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 7, 7, 7];

    private sealed class FakeImage : IImage
    {
        public Size Size => new(60, 90);
        public void Draw(DrawingContext context, Rect sourceRect, Rect destRect) { }
    }

    /// <summary>Baixador falso: conta os pedidos e devolve o que mandarem (null = sem internet).</summary>
    private sealed class FakeDownloader(Func<CatalogGame, byte[]?> answer) : ICoverDownloader
    {
        public List<string> Asked { get; } = [];
        public Task<byte[]?> DownloadAsync(CatalogGame game, CancellationToken ct = default)
        {
            lock (Asked)
                Asked.Add(game.Name);
            return Task.FromResult(answer(game));
        }
    }

    // "Decodifica" só o que começa como JPEG.
    private static GameArtImage? Decode(Stream s) => s.ReadByte() == 0xFF ? new GameArtImage(new FakeImage(), true) : null;

    private GameCoverProvider Provider(Func<string, GameArtImage?> library, ICoverDownloader dl) => new(library, new CoverCache(dir), dl, Decode);

    [Fact]
    public async Task Order_LibraryThenCacheThenNothing()
    {
        var daBiblioteca = new GameArtImage(new FakeImage(), false);
        var dl = new FakeDownloader(_ => Jpeg);
        var p = Provider(n => n == "Elden Ring" ? daBiblioteca : null, dl);

        // Biblioteca primeiro: nem baixa.
        Assert.Same(daBiblioteca, p.Find("Elden Ring"));
        Assert.False(await p.FetchAsync("Elden Ring", Ct));
        Assert.Empty(dl.Asked);

        // Sem nada: letra (null) e o download guarda no cache.
        Assert.Null(p.Find("Starfield"));
        Assert.True(await p.FetchAsync("Starfield", Ct));
        Assert.Equal(["Starfield"], dl.Asked);
        Assert.True(File.Exists(Path.Combine(dir, "starfield.jpg")));
        Assert.True(p.Find("Starfield") is { IsCover: true });

        // Outra abertura do app: vem do cache, sem rede.
        var dl2 = new FakeDownloader(_ => throw new InvalidOperationException("não pode baixar"));
        var p2 = Provider(_ => null, dl2);
        Assert.True(p2.Find("Starfield") is { IsCover: true });
        Assert.False(await p2.FetchAsync("Starfield", Ct));
        Assert.Empty(dl2.Asked);
    }

    [Fact]
    public async Task NoInternet_KeepsTheLetter_NoLoop_TriesAgainNextTime()
    {
        var offline = new FakeDownloader(_ => null);
        var p = Provider(_ => null, offline);
        Assert.False(await p.FetchAsync("VALORANT", Ct));
        Assert.False(await p.FetchAsync("VALORANT", Ct));
        Assert.Single(offline.Asked);
        Assert.Null(p.Find("VALORANT"));
        Assert.False(Directory.Exists(dir) && Directory.EnumerateFiles(dir).Any());

        // Próxima abertura, agora com internet.
        var online = new FakeDownloader(_ => Jpeg);
        var p2 = Provider(_ => null, online);
        Assert.True(await p2.FetchAsync("VALORANT", Ct));
        Assert.NotNull(p2.Find("VALORANT"));
    }

    [Fact]
    public async Task NotAnImage_IsNotSaved()
    {
        var p = Provider(_ => null, new FakeDownloader(_ => "<html>erro</html>"u8.ToArray()));
        Assert.False(await p.FetchAsync("Minecraft", Ct));
        Assert.False(Directory.Exists(dir) && Directory.EnumerateFiles(dir).Any());
    }

    [Fact]
    public async Task BrokenCacheFile_IsDeletedAndDownloadedAgain()
    {
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "helldivers-2.img"), [1, 2, 3]);
        var dl = new FakeDownloader(_ => Jpeg);
        var p = Provider(_ => null, dl);
        Assert.Null(p.Find("Helldivers 2"));
        Assert.False(File.Exists(Path.Combine(dir, "helldivers-2.img")));
        Assert.True(await p.FetchAsync("Helldivers 2", Ct));
        Assert.True(File.Exists(Path.Combine(dir, "helldivers-2.jpg")));
    }

    [Fact]
    public async Task SaveFails_CoverStillShowsInThisSession()
    {
        // A "pasta" do cache é um arquivo: gravar falha.
        File.WriteAllText(dir, "não é pasta");
        try
        {
            var p = new GameCoverProvider(_ => null, new CoverCache(dir), new FakeDownloader(_ => Jpeg), Decode);
            Assert.True(await p.FetchAsync("Cyberpunk 2077", Ct));
            Assert.True(p.Find("Cyberpunk 2077") is { IsCover: true });
        }
        finally { File.Delete(dir); }
    }

    [Fact]
    public async Task CanceledBeforeTheSlot_DoesNotThrow()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var p = Provider(_ => null, new FakeDownloader(_ => Jpeg));
        Assert.False(await p.FetchAsync("Rocket League", cts.Token));
        // A vaga não sobrou nem faltou: outro jogo ainda baixa.
        Assert.True(await p.FetchAsync("Dota 2", Ct));
    }

    [Fact]
    public async Task GameOutsideTheCatalog_IsNeverDownloaded()
    {
        var dl = new FakeDownloader(_ => Jpeg);
        Assert.False(await Provider(_ => null, dl).FetchAsync("Hollow Knight", Ct));
        Assert.Empty(dl.Asked);
    }

    [Fact]
    public void EstimateScreen_SemInternet_NaoTentaDeNovoACadaFiltro()
    {
        var pedidos = 0;
        var vm = new EstimateViewModel(() => null, () => [], () => [])
        {
            LoadArt = _ => null,
            FetchArt = _ => { pedidos++; return Task.FromResult(false); },
        };
        vm.Refresh();
        var first = pedidos;
        Assert.True(first > 0);
        vm.RefreshArt();
        Assert.Equal(first, pedidos); // falhou há pouco: espera a pausa
    }

    [Fact]
    public async Task EstimateScreen_ShowsTheLetterThenTheCover()
    {
        var gate = new TaskCompletionSource<bool>();
        var arrived = new HashSet<string>();
        var pedidos = new List<string>();
        var vm = new EstimateViewModel(() => null, () => [], () => [])
        {
            LoadArt = n => arrived.Contains(n) ? new GameArtImage(new FakeImage(), true) : null,
            FetchArt = async n =>
            {
                pedidos.Add(n);
                if (n != "Starfield")
                    return false;
                await gate.Task;
                arrived.Add(n);
                return true;
            },
        };
        vm.Refresh();
        Assert.Equal(FpsEstimator.Games.Count, pedidos.Count);
        Assert.True(vm.Rows.Single(r => r.Name == "Starfield").NoArt);

        // Refazer a tela enquanto baixa não pede o mesmo jogo de novo (quem não repete os que falharam é o GameCoverProvider).
        vm.RefreshArt();
        Assert.Single(pedidos, "Starfield");

        gate.SetResult(true);
        await Task.Yield();
        for (var i = 0; i < 50 && !vm.Shown.Single(r => r.Name == "Starfield").HasCover; i++)
            await Task.Delay(10, Ct);
        Assert.True(vm.Rows.Single(r => r.Name == "Starfield").HasCover);
        Assert.True(vm.Shown.Single(r => r.Name == "Starfield").HasCover);
        Assert.True(vm.Rows.Single(r => r.Name == "Elden Ring").NoArt);
    }
}
