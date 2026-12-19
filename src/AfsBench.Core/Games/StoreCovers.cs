using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AfsBench.Core.Games;

/// <summary>Resposta da rede: Status 0 = sem resposta (sem internet, tempo esgotado, endereço recusado); senão o código HTTP.</summary>
public sealed record CoverHttpReply(int Status, byte[]? Body)
{
    public bool Ok => Status is >= 200 and < 300 && Body is { Length: > 0 };
}

/// <summary>Rede das capas (trocada por um falso nos testes). Nunca lança exceção.</summary>
public interface ICoverHttp
{
    /// <param name="bearer">Chave para o cabeçalho Authorization (só o SteamGridDB usa; nunca vai para outro endereço).</param>
    Task<CoverHttpReply> GetAsync(string url, CancellationToken ct = default, string? bearer = null);
}

/// <summary>Arquivos das capas (trocado por um falso nos testes).</summary>
public interface ICoverFiles
{
    bool Exists(string path);
    byte[]? ReadAllBytes(string path);
    /// <summary>Grava inteiro ou nada; false quando não deu.</summary>
    bool WriteAllBytes(string path, byte[] data);
    void Delete(string path);
}

/// <param name="Key">Identidade estável do jogo (a chave da Biblioteca ou "exe:nome"); nunca muda com o título da janela.</param>
/// <param name="Name">Nome para procurar na loja quando não há id da Steam.</param>
/// <param name="SteamAppId">Id do jogo na Steam, quando a Biblioteca já sabe.</param>
public sealed record CoverRequest(string Key, string Name, int? SteamAppId);

/// <summary>
/// Capa de cada jogo, nesta ordem: a imagem que o usuário escolheu; a arte da Steam pelo id; a arte do jogo de mesmo
/// nome achado na busca pública da loja Steam (só se o nome bater de verdade). Tudo vai para o disco uma vez e nunca
/// é baixado de novo; "sem resultado" também é lembrado por 14 dias (ou até "Atualizar capa"). Com a chave opcional do
/// SteamGridDB (jogos que a Steam não tem: League of Legends, ports), ela é a última fonte antes da capa gerada. Só o nome
/// do jogo ou o id saem do PC, e só para store.steampowered.com, o CDN da Steam e (com chave) steamgriddb.com.
/// </summary>
public sealed partial class StoreCoverService(ICoverHttp http, ICoverFiles files, string dir, Func<string?>? steamGridKey = null, Func<DateTime>? utcNow = null)
{
    /// <summary>De quanto em quanto tempo um "sem resultado" é tentado de novo sozinho.</summary>
    public static readonly TimeSpan NoMatchRetry = TimeSpan.FromDays(14);

    private DateTime Now() => (utcNow ?? (() => DateTime.UtcNow))();
    private string? GridKey() => steamGridKey?.Invoke() is { } k && !string.IsNullOrWhiteSpace(k) ? k.Trim() : null;
    private void MarkNoMatch(string key) =>
        files.WriteAllBytes(PathOf(key, ".sem-capa"), Encoding.UTF8.GetBytes(Now().ToString("o", CultureInfo.InvariantCulture)));

    public const string SteamCdn = "https://cdn.cloudflare.steamstatic.com/steam/apps/";
    private const string Search = "https://store.steampowered.com/api/storesearch/";

    private readonly SemaphoreSlim slots = new(3);
    private readonly object gate = new();
    private readonly Dictionary<string, Task<string?>> running = new(StringComparer.OrdinalIgnoreCase);

    // ---- Nomes dos arquivos ----

    /// <summary>Nome do arquivo (sem extensão) de uma chave: legível e único (a chave pode ter caminho e dois-pontos).</summary>
    public static string FileId(string key)
    {
        uint h = 2166136261;
        foreach (var ch in (key ?? "").ToLowerInvariant())
            h = (h ^ ch) * 16777619;
        var readable = GameCovers.FileName(key ?? "");
        if (readable.Length > 40)
            readable = readable[..40].TrimEnd('-');
        return readable + "-" + h.ToString("x8", CultureInfo.InvariantCulture);
    }

    private static readonly string[] Extensions = [".jpg", ".png", ".webp"];

    private string PathOf(string key, string suffix) => Path.Combine(dir, FileId(key) + suffix);

    private string? FindWith(string key, string tag)
    {
        foreach (var ext in Extensions)
        {
            var p = PathOf(key, tag + ext);
            if (files.Exists(p))
                return p;
        }
        return null;
    }

    /// <summary>Imagem escolhida pelo usuário para o jogo, ou null.</summary>
    public string? FindLocal(string key) => FindWith(key, ".minha");

    /// <summary>Capa já baixada da loja, ou null.</summary>
    public string? FindDownloaded(string key) => FindWith(key, "");

    /// <summary>O que já dá para mostrar agora, sem rede: a do usuário primeiro, depois a baixada.</summary>
    public string? Find(string key) => FindLocal(key) ?? FindDownloaded(key);

    /// <summary>Já tentamos há menos de 14 dias e a loja não tem este jogo (não procura de novo ainda).</summary>
    public bool IsNoMatch(string key)
    {
        var p = PathOf(key, ".sem-capa");
        if (!files.Exists(p))
            return false;
        // Arquivo antigo (sem data) ou ilegível: vale como vencido, tenta uma vez de novo.
        var text = files.ReadAllBytes(p) is { Length: > 0 } b ? Encoding.UTF8.GetString(b) : "";
        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
               && Now().ToUniversalTime() - at.ToUniversalTime() < NoMatchRetry;
    }

    /// <summary>Tem "sem resultado" guardado (vencido ou não): o botão "Atualizar todas" refaz estes.</summary>
    public bool HasNoMatchMark(string key) => files.Exists(PathOf(key, ".sem-capa"));

    // ---- Imagem do usuário ----

    /// <summary>Copia a imagem escolhida para a pasta do app. False quando não é PNG, JPG ou WebP, ou é grande demais.</summary>
    public bool SetLocal(string key, string sourceFile)
    {
        var data = files.ReadAllBytes(sourceFile);
        if (data is not { Length: > 0 } || data.Length > GameCovers.MaxBytes || !GameCovers.IsImage(data))
            return false;
        var target = PathOf(key, ".minha" + GameCovers.Extension(data));
        if (!files.WriteAllBytes(target, data))
            return false;
        foreach (var ext in Extensions)
        {
            var old = PathOf(key, ".minha" + ext);
            if (old != target)
                files.Delete(old);
        }
        return true;
    }

    /// <summary>Tira a imagem do usuário (volta a capa da loja ou a gerada).</summary>
    public void RemoveLocal(string key)
    {
        foreach (var ext in Extensions)
            files.Delete(PathOf(key, ".minha" + ext));
    }

    // ---- Loja ----

    /// <summary>
    /// Acha e guarda a capa. Devolve o arquivo (o da loja, ou o do usuário) ou null quando não há. Com
    /// <paramref name="force"/> (botão Atualizar capa) esquece o "sem resultado" e baixa de novo. Sem internet nada é
    /// marcado: tenta de novo na próxima vez. Nunca lança exceção.
    /// </summary>
    public Task<string?> ResolveAsync(CoverRequest req, bool force = false, CancellationToken ct = default)
    {
        if (FindLocal(req.Key) is { } mine)
            return Task.FromResult<string?>(mine);
        if (!force)
        {
            if (FindDownloaded(req.Key) is { } have)
                return Task.FromResult<string?>(have);
            if (IsNoMatch(req.Key))
                return Task.FromResult<string?>(null);
        }
        lock (gate)
        {
            if (running.TryGetValue(req.Key, out var inFlight))
                return inFlight;
            // Task.Run: o trabalho sai da thread de quem chamou (a tela) e só termina de limpar a lista depois deste lock.
            var task = Task.Run(() => RunAsync(req, force, ct), CancellationToken.None);
            running[req.Key] = task;
            return task;
        }
    }

    private async Task<string?> RunAsync(CoverRequest req, bool force, CancellationToken ct)
    {
        try
        {
            await slots.WaitAsync(ct).ConfigureAwait(false);
            try { return await FetchAsync(req, force, ct).ConfigureAwait(false); }
            finally { slots.Release(); }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or UnauthorizedAccessException or JsonException)
        {
            return FindDownloaded(req.Key);
        }
        finally
        {
            lock (gate)
                running.Remove(req.Key);
        }
    }

    private async Task<string?> FetchAsync(CoverRequest req, bool force, CancellationToken ct)
    {
        if (force)
            files.Delete(PathOf(req.Key, ".sem-capa"));
        var appId = req.SteamAppId;
        if (appId is null)
        {
            var reply = await http.GetAsync(SearchUrl(req.Name), ct).ConfigureAwait(false);
            if (reply.Status == 0)
                return FindDownloaded(req.Key); // sem internet: não marca nada
            appId = reply.Ok ? BestMatch(req.Name, Encoding.UTF8.GetString(reply.Body!)) : null;
            if (appId is null)
            {
                // A Steam não conhece o jogo: o SteamGridDB (se o usuário pôs a chave) tenta antes da capa gerada.
                if (GridKey() is { } key)
                {
                    var grid = await FromGridAsync(req, key, ct).ConfigureAwait(false);
                    if (grid.Offline)
                        return FindDownloaded(req.Key);
                    if (grid.File is not null)
                        return grid.File;
                }
                // Resposta de verdade sem jogo de mesmo nome: lembra (com a data) para não perguntar a cada abertura.
                if (reply.Status is >= 200 and < 300)
                    MarkNoMatch(req.Key);
                return FindDownloaded(req.Key);
            }
        }
        var offline = false;
        // Jogos novos da Steam não ficam mais no endereço antigo (dá 404): o endereço certo vem da API de lojas, com um código no caminho.
        // Ordem: o endereço antigo (rápido, vale para os jogos antigos), o da API, e por último o cabeçalho horizontal.
        for (var step = 0; step < 3; step++)
        {
            string? url;
            if (step == 0)
                url = PortraitUrl(appId.Value);
            else if (step == 2)
                url = HeaderUrl(appId.Value);
            else
            {
                var api = await http.GetAsync(GameCovers.SteamRequestUrl([appId.Value]), ct).ConfigureAwait(false);
                if (api.Status == 0)
                    offline = true;
                url = null;
                if (api.Ok && api.Body is { Length: > 0 })
                    try { url = GameCovers.SteamCoverUrls(Encoding.UTF8.GetString(api.Body)).GetValueOrDefault(appId.Value); }
                    catch (JsonException) { }
                if (url is null)
                    continue;
            }

            var img = await http.GetAsync(url, ct).ConfigureAwait(false);
            if (img.Status == 0)
            {
                offline = true;
                continue;
            }
            if (!img.Ok || img.Body!.Length > GameCovers.MaxBytes || !GameCovers.IsImage(img.Body))
                continue;
            var target = PathOf(req.Key, GameCovers.Extension(img.Body));
            if (!files.WriteAllBytes(target, img.Body))
                return FindDownloaded(req.Key);
            foreach (var ext in Extensions)
            {
                var old = PathOf(req.Key, ext);
                if (old != target)
                    files.Delete(old);
            }
            return target;
        }
        // O jogo existe na Steam mas as duas artes deram erro do servidor (não de rede): não insiste sozinho.
        if (!offline && GridKey() is { } k2)
        {
            var grid = await FromGridAsync(req, k2, ct).ConfigureAwait(false);
            if (grid.File is not null)
                return grid.File;
            offline |= grid.Offline;
        }
        if (!offline && req.SteamAppId is null)
            MarkNoMatch(req.Key);
        return FindDownloaded(req.Key);
    }

    // ---- SteamGridDB (opcional, com a chave do usuário) ----

    public const string GridApi = "https://www.steamgriddb.com/api/v2/";

    public static string GridSearchUrl(string name) => GridApi + "search/autocomplete/" + Uri.EscapeDataString(name.Trim());

    public static string GridImagesUrl(int gameId) =>
        GridApi + "grids/game/" + gameId.ToString(CultureInfo.InvariantCulture) + "?dimensions=600x900,342x482&types=static&nsfw=false";

    private async Task<(string? File, bool Offline)> FromGridAsync(CoverRequest req, string key, CancellationToken ct)
    {
        var search = await http.GetAsync(GridSearchUrl(req.Name), ct, key).ConfigureAwait(false);
        if (search.Status == 0)
            return (null, true);
        if (!search.Ok || GridBestMatch(req.Name, Encoding.UTF8.GetString(search.Body!)) is not { } id)
            return (null, false);
        var grids = await http.GetAsync(GridImagesUrl(id), ct, key).ConfigureAwait(false);
        if (grids.Status == 0)
            return (null, true);
        if (!grids.Ok)
            return (null, false);
        foreach (var url in GridImageUrls(Encoding.UTF8.GetString(grids.Body!)).Take(3))
        {
            var img = await http.GetAsync(url, ct).ConfigureAwait(false);
            if (img.Status == 0)
                return (null, true);
            if (!img.Ok || img.Body!.Length > GameCovers.MaxBytes || !GameCovers.IsImage(img.Body))
                continue;
            var target = PathOf(req.Key, GameCovers.Extension(img.Body));
            if (!files.WriteAllBytes(target, img.Body))
                return (null, false);
            foreach (var ext in Extensions)
            {
                var old = PathOf(req.Key, ext);
                if (old != target)
                    files.Delete(old);
            }
            return (target, false);
        }
        return (null, false);
    }

    /// <summary>Id do jogo na resposta de autocomplete do SteamGridDB: nome igual (ou quase) ao pedido; senão null.</summary>
    public static int? GridBestMatch(string name, string json)
    {
        var wanted = NormalizeName(name);
        if (wanted.Length == 0)
            return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
                return null;
            int? best = null;
            var bestScore = 0.0;
            foreach (var item in data.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("id", out var idEl) || !idEl.TryGetInt32(out var id) || id <= 0
                    || !item.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String)
                    continue;
                var candidate = NormalizeName(n.GetString());
                if (candidate.Length == 0 || IsExtra(candidate))
                    continue;
                double score = candidate == wanted ? 2
                    : (candidate.StartsWith(wanted + " ", StringComparison.Ordinal) || wanted.StartsWith(candidate + " ", StringComparison.Ordinal))
                      && (double)Math.Min(candidate.Length, wanted.Length) / Math.Max(candidate.Length, wanted.Length) is var r && r > 0.6 ? r : 0;
                if (score > bestScore)
                    (best, bestScore) = (id, score);
            }
            return best;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Endereços das imagens da resposta do SteamGridDB (só https), na ordem que vieram.</summary>
    public static IEnumerable<string> GridImageUrls(string json)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException) { yield break; }
        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
                yield break;
            foreach (var item in data.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String
                    && u.GetString() is { } s && s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    yield return s;
        }
    }

    public static string PortraitUrl(int appId) => SteamCdn + appId.ToString(CultureInfo.InvariantCulture) + "/library_600x900.jpg";

    public static string HeaderUrl(int appId) => SteamCdn + appId.ToString(CultureInfo.InvariantCulture) + "/header.jpg";

    public static string SearchUrl(string name) => Search + "?term=" + Uri.EscapeDataString(name.Trim()) + "&cc=br&l=portuguese";

    /// <summary>Id da Steam de um jogo aberto pela loja ("steam://rungameid/1091500"); null nos outros.</summary>
    public static int? SteamAppIdOf(LibraryGame game) =>
        game.LaunchUri is { } uri && SteamUri().Match(uri) is { Success: true } m && int.TryParse(m.Groups[1].Value, out var id) && id > 0 ? id : null;

    [GeneratedRegex(@"^steam://rungameid/([0-9]+)\z", RegexOptions.IgnoreCase)]
    private static partial Regex SteamUri();

    // ---- Comparar nomes ----

    /// <summary>Nome sem acento, caixa, ™®©, pontuação e espaços repetidos: "Black Myth: Wukong" e "black myth wukong" ficam iguais.</summary>
    public static string NormalizeName(string? name)
    {
        var sb = new StringBuilder();
        foreach (var ch in (name ?? "").Replace("&", " and ").Normalize(NormalizationForm.FormD))
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark)
                continue;
            var c = char.ToLowerInvariant(ch);
            if (char.IsLetterOrDigit(c))
                sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != ' ' && c is not ('™' or '®' or '©' or '\''))
                sb.Append(' ');
        }
        return sb.ToString().Trim();
    }

    /// <summary>
    /// Id do jogo da resposta da busca da Steam que é o mesmo do nome pedido: nome igual depois de normalizar, ou um que
    /// começa com o outro com comprimentos parecidos (mais de 80%). Sem certeza, null (melhor a capa gerada do que a errada).
    /// </summary>
    public static int? BestMatch(string name, string searchJson)
    {
        var wanted = NormalizeName(name);
        if (wanted.Length == 0)
            return null;
        JsonDocument doc;
        try { doc = JsonDocument.Parse(searchJson); }
        catch (JsonException) { return null; }
        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return null;
            int? best = null;
            var bestScore = 0.0;
            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String
                    || !item.TryGetProperty("id", out var idEl) || !idEl.TryGetInt32(out var id) || id <= 0)
                    continue;
                if (item.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String
                    && !string.Equals(t.GetString(), "app", StringComparison.OrdinalIgnoreCase))
                    continue;
                var candidate = NormalizeName(n.GetString());
                if (candidate.Length == 0 || IsExtra(candidate))
                    continue;
                double score;
                if (candidate == wanted)
                    score = 2;
                else if (candidate.StartsWith(wanted + " ", StringComparison.Ordinal) || wanted.StartsWith(candidate + " ", StringComparison.Ordinal))
                {
                    var ratio = (double)Math.Min(candidate.Length, wanted.Length) / Math.Max(candidate.Length, wanted.Length);
                    score = ratio > 0.8 ? ratio : 0;
                }
                else
                    score = 0;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = id;
                }
            }
            return best;
        }
    }

    // Trilha sonora, DLC e afins não são a capa do jogo.
    private static bool IsExtra(string normalized)
    {
        var words = " " + normalized + " ";
        return words.Contains(" soundtrack ") || words.Contains(" ost ") || words.Contains(" dlc ") || words.Contains(" artbook ")
               || words.Contains(" demo ") || words.Contains(" playtest ");
    }
}

/// <summary>Arquivos de verdade; cada gravação é inteira ou nada (nunca fica meio arquivo).</summary>
public sealed class DiskCoverFiles : ICoverFiles
{
    public bool Exists(string path) => File.Exists(path);

    public byte[]? ReadAllBytes(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length <= GameCovers.MaxBytes ? File.ReadAllBytes(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public bool WriteAllBytes(string path, byte[] data)
    {
        var temp = path + ".baixando";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(temp, data);
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }

    public void Delete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Rede de verdade: só fala com a loja Steam, o CDN dela e (com chave do usuário) o SteamGridDB, com tempo curto e limite de tamanho.</summary>
public sealed class WebCoverHttp : ICoverHttp
{
    private static readonly HttpClient Http = Create();

    private static HttpClient Create()
    {
        // Redirecionamento é seguido à mão, para conferir cada destino na lista de sites permitidos.
        var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("AfsBench/1.0");
        return c;
    }

    private static bool Allowed(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
        && (u.Host == "store.steampowered.com" || u.Host == "api.steampowered.com"
            || u.Host.EndsWith(".steamstatic.com", StringComparison.Ordinal)
            || u.Host == "steamgriddb.com" || u.Host.EndsWith(".steamgriddb.com", StringComparison.Ordinal));

    public async Task<CoverHttpReply> GetAsync(string url, CancellationToken ct = default, string? bearer = null)
    {
        if (!Allowed(url))
            return new CoverHttpReply(0, null);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using var resp = await SendAsync(url, bearer, cts.Token).ConfigureAwait(false);
            if (resp is null)
                return new CoverHttpReply(0, null);
            var status = (int)resp.StatusCode;
            if (!resp.IsSuccessStatusCode)
                return new CoverHttpReply(status, null);
            if (resp.Content.Headers.ContentLength > GameCovers.MaxBytes)
                return new CoverHttpReply(413, null);
            await using var body = await resp.Content.ReadAsStreamAsync(cts.Token).ConfigureAwait(false);
            using var ms = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await body.ReadAsync(buffer, cts.Token).ConfigureAwait(false)) > 0)
            {
                if (ms.Length + read > GameCovers.MaxBytes)
                    return new CoverHttpReply(413, null);
                ms.Write(buffer, 0, read);
            }
            return new CoverHttpReply(status, ms.ToArray());
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or InvalidOperationException or UriFormatException)
        {
            return new CoverHttpReply(0, null);
        }
    }

    /// <summary>Pede o endereço seguindo até 5 redirecionamentos; null se algum destino estiver fora da lista.</summary>
    private static async Task<HttpResponseMessage?> SendAsync(string url, string? bearer, CancellationToken ct)
    {
        for (var hop = 0; hop <= 5; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            var host = new Uri(url).Host;
            // A chave só vai para o SteamGridDB, nunca para outro endereço.
            if (!string.IsNullOrWhiteSpace(bearer) && (host == "steamgriddb.com" || host.EndsWith(".steamgriddb.com", StringComparison.Ordinal)))
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
            var resp = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if ((int)resp.StatusCode is not (301 or 302 or 303 or 307 or 308) || resp.Headers.Location is not { } location)
                return resp;
            url = new Uri(new Uri(url), location).AbsoluteUri;
            resp.Dispose();
            if (!Allowed(url))
                break;
        }
        return null;
    }
}
