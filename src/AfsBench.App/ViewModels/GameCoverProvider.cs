using System.Collections.Concurrent;
using AfsBench.Core.Games;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Capas do FPS esperado, nesta ordem: a arte da Biblioteca; a capa já guardada no PC; senão nada (o cartão mostra a
/// letra) e <see cref="FetchAsync"/> baixa a capa oficial em segundo plano e guarda. Cada jogo é tentado uma vez por
/// abertura do app: sem internet fica a letra e tenta de novo na próxima vez.
/// </summary>
public sealed class GameCoverProvider
{
    private readonly Func<string, GameArtImage?> library;
    private readonly CoverCache cache;
    private readonly ICoverDownloader downloader;
    private readonly Func<Stream, GameArtImage?> decode;
    private readonly ConcurrentDictionary<string, GameArtImage> loaded = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> tried = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim slots = new(4);

    /// <param name="decode">Abre a imagem (null ou exceção = não é imagem); o padrão decodifica com 240 px de largura.</param>
    public GameCoverProvider(Func<string, GameArtImage?> library, CoverCache cache, ICoverDownloader downloader, Func<Stream, GameArtImage?>? decode = null)
    {
        this.library = library;
        this.cache = cache;
        this.downloader = downloader;
        this.decode = decode ?? DecodeBitmap;
    }

    private static GameArtImage DecodeBitmap(Stream s) =>
        new(Avalonia.Media.Imaging.Bitmap.DecodeToWidth(s, 240, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality), true);

    /// <summary>A imagem que já dá para mostrar agora (Biblioteca ou cache), sem rede.</summary>
    public GameArtImage? Find(string name)
    {
        if (library(name) is { } art)
            return art;
        if (loaded.TryGetValue(name, out var cached))
            return cached;
        if (cache.Find(name) is not { } file)
            return null;
        GameArtImage? img;
        try
        {
            using var fs = File.OpenRead(file);
            img = TryDecode(fs);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        if (img is null)
        {
            // Arquivo estragado: apaga para baixar de novo.
            cache.Delete(name);
            return null;
        }
        loaded[name] = img;
        return img;
    }

    /// <summary>
    /// Baixa e guarda a capa de um jogo do catálogo que ainda não tem imagem. True quando a capa nova já dá para mostrar
    /// (aí <see cref="Find"/> devolve ela; se não deu para gravar, vale só nesta abertura). Nunca lança exceção; cada
    /// jogo só é tentado uma vez.
    /// </summary>
    public async Task<bool> FetchAsync(string name, CancellationToken ct = default)
    {
        if (FpsEstimator.Games.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)) is not { } game
            || game.SteamAppId is null && game.MsStoreId is null
            || !tried.TryAdd(game.Name, 0))
            return false;
        if (library(name) is not null || cache.Find(name) is not null)
            return false;
        var gotSlot = false;
        try
        {
            await slots.WaitAsync(ct).ConfigureAwait(false);
            gotSlot = true;
            // Fora da thread da tela: rede, decodificação e disco.
            return await Task.Run(async () =>
            {
                var data = await downloader.DownloadAsync(game, ct).ConfigureAwait(false);
                if (data is not { Length: > 0 } || data.Length > GameCovers.MaxBytes)
                    return false;
                using (var ms = new MemoryStream(data, writable: false))
                {
                    if (TryDecode(ms) is not { } img)
                        return false;
                    // Mesmo sem conseguir gravar, a capa já decodificada aparece nesta abertura (na próxima, baixa de novo).
                    loaded[game.Name] = img;
                    cache.Save(game.Name, data);
                }
                return true;
            }, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or UnauthorizedAccessException or InvalidOperationException) { return false; }
        finally
        {
            if (gotSlot)
                slots.Release();
        }
    }

    private GameArtImage? TryDecode(Stream s)
    {
        try { return decode(s); }
        catch (Exception) { return null; }
    }
}
