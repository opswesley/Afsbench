using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AfsBench.Core.Games;

/// <summary>Baixa a capa vertical de um jogo do catálogo; null quando não deu (sem internet, sem id, resposta ruim).</summary>
public interface ICoverDownloader
{
    Task<byte[]?> DownloadAsync(CatalogGame game, CancellationToken ct = default);
}

/// <summary>
/// Capas oficiais dos jogos do FPS esperado: monta os endereços da Steam e da Microsoft Store (APIs públicas, sem chave),
/// lê as respostas e dá o nome do arquivo no cache local.
/// </summary>
public static class GameCovers
{
    /// <summary>Maior capa aceita (o download para antes disso).</summary>
    public const long MaxBytes = 8L * 1024 * 1024;

    private const string SteamAssets = "https://shared.steamstatic.com/store_item_assets/";

    /// <summary>Pedido à Steam dos dados (com as imagens) de um ou mais jogos.</summary>
    public static string SteamRequestUrl(IEnumerable<int> appIds)
    {
        var ids = string.Join(",", appIds.Select(id => "{\"appid\":" + id.ToString(CultureInfo.InvariantCulture) + "}"));
        var input = "{\"ids\":[" + ids + "],\"context\":{\"language\":\"english\",\"country_code\":\"US\"},\"data_request\":{\"include_assets\":true}}";
        return "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(input);
    }

    /// <summary>
    /// Endereço da capa de cada jogo na resposta da Steam: o formato dos arquivos com ${FILENAME} trocado pela capa da
    /// biblioteca (600x900); sem ela, a capa vertical menor (hero_capsule); sem as duas, o cabeçalho horizontal.
    /// </summary>
    public static IReadOnlyDictionary<int, string> SteamCoverUrls(string json)
    {
        var urls = new Dictionary<int, string>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("response", out var response)
            || response.ValueKind != JsonValueKind.Object || !response.TryGetProperty("store_items", out var items) || items.ValueKind != JsonValueKind.Array)
            return urls;
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Object)
                continue;
            var id = Int(item, "appid") ?? Int(item, "id");
            var format = Text(assets, "asset_url_format");
            var file = Text(assets, "library_capsule") ?? Text(assets, "hero_capsule") ?? Text(assets, "header");
            if (id is { } appId && format is not null && format.Contains("${FILENAME}") && file is not null)
                urls[appId] = SteamAssets + format.Replace("${FILENAME}", file);
        }
        return urls;
    }

    /// <summary>Pedido à Microsoft Store dos dados de um produto.</summary>
    public static string MsRequestUrl(string productId) =>
        "https://displaycatalog.mp.microsoft.com/v7.0/products?bigIds=" + Uri.EscapeDataString(productId) + "&market=US&languages=en-US";

    /// <summary>Endereço do pôster (capa vertical) na resposta da Microsoft Store, pedido com 600 px de largura.</summary>
    public static string? MsPosterUrl(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object
            || !doc.RootElement.TryGetProperty("Products", out var products) || products.ValueKind != JsonValueKind.Array)
            return null;
        foreach (var product in products.EnumerateArray())
        {
            if (product.ValueKind != JsonValueKind.Object
                || !product.TryGetProperty("LocalizedProperties", out var locs) || locs.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var loc in locs.EnumerateArray())
            {
                if (loc.ValueKind != JsonValueKind.Object
                    || !loc.TryGetProperty("Images", out var images) || images.ValueKind != JsonValueKind.Array)
                    continue;
                foreach (var img in images.EnumerateArray())
                {
                    if (img.ValueKind != JsonValueKind.Object
                        || !string.Equals(Text(img, "ImagePurpose"), "Poster", StringComparison.OrdinalIgnoreCase) || Text(img, "Uri") is not { } uri)
                        continue;
                    if (uri.StartsWith("//", StringComparison.Ordinal))
                        uri = "https:" + uri;
                    if (!uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        continue;
                    return uri + (uri.Contains('?') ? "&" : "?") + "w=600";
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Nome do arquivo da capa sem a extensão: só letras sem acento, números e "-" ("God of War Ragnarök" vira
    /// "god-of-war-ragnarok"). Nada de barra, ponto ou dois-pontos: não sai da pasta do cache.
    /// </summary>
    public static string FileName(string gameName)
    {
        var sb = new StringBuilder();
        foreach (var ch in (gameName ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            var c = char.ToLowerInvariant(ch);
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
                sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != '-')
                sb.Append('-');
        }
        var name = sb.ToString().Trim('-');
        if (name.Length > 80)
            name = name[..80].TrimEnd('-');
        return name.Length == 0 ? "jogo" : name;
    }

    /// <summary>O arquivo começa como JPEG, PNG ou WebP? (Página de erro, HTML ou lixo do servidor não é capa.)</summary>
    public static bool IsImage(ReadOnlySpan<byte> data) => Extension(data) != ".img";

    /// <summary>Extensão pelo começo do arquivo (JPEG, PNG, WebP); o resto vira ".img".</summary>
    public static string Extension(ReadOnlySpan<byte> data) => data switch
    {
        [0xFF, 0xD8, 0xFF, ..] => ".jpg",
        [0x89, 0x50, 0x4E, 0x47, ..] => ".png",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => ".webp",
        _ => ".img",
    };

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;

    private static int? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;
}

/// <summary>Pasta das capas baixadas: um arquivo por jogo, gravado inteiro ou nada (nunca fica meio arquivo).</summary>
public sealed class CoverCache(string dir)
{
    private static readonly string[] Extensions = [".jpg", ".png", ".webp", ".img"];

    public string Dir { get; } = dir;

    /// <summary>Arquivo guardado da capa do jogo, ou null quando ainda não tem.</summary>
    public string? Find(string gameName)
    {
        var name = GameCovers.FileName(gameName);
        foreach (var ext in Extensions)
        {
            var file = Path.Combine(Dir, name + ext);
            if (File.Exists(file))
                return file;
        }
        return null;
    }

    /// <summary>Guarda a capa (já conferida como imagem); false quando não deu para gravar.</summary>
    public bool Save(string gameName, byte[] data)
    {
        if (data.Length == 0 || data.Length > GameCovers.MaxBytes || !GameCovers.IsImage(data))
            return false;
        var file = Path.Combine(Dir, GameCovers.FileName(gameName) + GameCovers.Extension(data));
        var temp = file + ".baixando";
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(temp, data);
            File.Move(temp, file, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }

    /// <summary>Apaga a capa guardada (quando ela não abre mais como imagem, para baixar de novo).</summary>
    public void Delete(string gameName)
    {
        if (Find(gameName) is not { } file)
            return;
        try { File.Delete(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Baixa a capa pela Steam ou pela Microsoft Store, com tempo curto e limite de tamanho.</summary>
public sealed class WebCoverDownloader : ICoverDownloader
{
    // Um só cliente para o app inteiro (os outros HttpClient do AfsBench têm tempos longos, de teste de rede e driver).
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("AfsBench/1.0");
        return c;
    }

    public async Task<byte[]?> DownloadAsync(CatalogGame game, CancellationToken ct = default)
    {
        // O tempo do HttpClient não conta a leitura do corpo (ResponseHeadersRead): este limite vale para tudo.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            string? url = null;
            if (game.SteamAppId is { } appId && await GetBytesAsync(GameCovers.SteamRequestUrl([appId]), cts.Token).ConfigureAwait(false) is { } steam)
                url = GameCovers.SteamCoverUrls(Encoding.UTF8.GetString(steam)).GetValueOrDefault(appId);
            else if (game.MsStoreId is { } ms && await GetBytesAsync(GameCovers.MsRequestUrl(ms), cts.Token).ConfigureAwait(false) is { } store)
                url = GameCovers.MsPosterUrl(Encoding.UTF8.GetString(store));
            var image = url is null ? null : await GetBytesAsync(url, cts.Token).ConfigureAwait(false);
            return image is not null && GameCovers.IsImage(image) ? image : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or JsonException
                                       or InvalidOperationException or UriFormatException)
        {
            return null;
        }
    }

    /// <summary>Corpo da resposta, ou null quando o servidor recusou ou passou de <see cref="GameCovers.MaxBytes"/>.</summary>
    private static async Task<byte[]?> GetBytesAsync(string url, CancellationToken ct)
    {
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode || resp.Content.Headers.ContentLength > GameCovers.MaxBytes)
            return null;
        await using var body = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            if (ms.Length + read > GameCovers.MaxBytes)
                return null;
            ms.Write(buffer, 0, read);
        }
        return ms.ToArray();
    }
}
