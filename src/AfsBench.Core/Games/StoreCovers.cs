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
    Task<CoverHttpReply> GetAsync(string url, CancellationToken ct = default);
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
/// é baixado de novo; "sem resultado" também é lembrado (só "Atualizar capa" tenta de novo). Só o nome do jogo ou o id
/// saem do PC, e só para store.steampowered.com e o CDN da Steam.
/// </summary>
public sealed partial class StoreCoverService(ICoverHttp http, ICoverFiles files, string dir)
{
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

    /// <summary>Já tentamos e a loja não tem este jogo (não procura de novo sozinho).</summary>
    public bool IsNoMatch(string key) => files.Exists(PathOf(key, ".sem-capa"));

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
                // Resposta de verdade sem jogo de mesmo nome: lembra para não perguntar a cada abertura.
                if (reply.Status is >= 200 and < 300)
                    files.WriteAllBytes(PathOf(req.Key, ".sem-capa"), [1]);
                return FindDownloaded(req.Key);
            }
        }
        var offline = false;
        foreach (var url in new[] { PortraitUrl(appId.Value), HeaderUrl(appId.Value) })
        {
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
        if (!offline && req.SteamAppId is null)
            files.WriteAllBytes(PathOf(req.Key, ".sem-capa"), [1]);
        return FindDownloaded(req.Key);
    }

    public static string PortraitUrl(int appId) => SteamCdn + appId.ToString(CultureInfo.InvariantCulture) + "/library_600x900.jpg";

    public static string HeaderUrl(int appId) => SteamCdn + appId.ToString(CultureInfo.InvariantCulture) + "/header.jpg";

    public static string SearchUrl(string name) => Search + "?term=" + Uri.EscapeDataString(name.Trim()) + "&cc=br&l=portuguese";

    /// <summary>Id da Steam de um jogo aberto pela loja ("steam://rungameid/1091500"); null nos outros.</summary>
    public static int? SteamAppIdOf(LibraryGame game) =>
        game.LaunchUri is { } uri && SteamUri().Match(uri) is { Success: true } m && int.TryParse(m.Groups[1].Value, out var id) && id > 0 ? id : null;

    [GeneratedRegex(@"^steam://rungameid/(\d+)$", RegexOptions.IgnoreCase)]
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

/// <summary>Rede de verdade: só fala com a loja Steam e o CDN dela, com tempo curto e limite de tamanho.</summary>
public sealed class WebCoverHttp : ICoverHttp
{
    private static readonly HttpClient Http = Create();

    private static HttpClient Create()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("AfsBench/1.0");
        return c;
    }

    private static bool Allowed(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
        && (u.Host == "store.steampowered.com" || u.Host == "cdn.cloudflare.steamstatic.com");

    public async Task<CoverHttpReply> GetAsync(string url, CancellationToken ct = default)
    {
        if (!Allowed(url))
            return new CoverHttpReply(0, null);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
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
}
