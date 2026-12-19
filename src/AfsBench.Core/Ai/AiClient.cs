using System.Text;
using System.Text.Json;

namespace AfsBench.Core.Ai;

/// <summary>Resposta da rede: Status 0 = sem resposta (sem internet, tempo esgotado, endereço recusado).</summary>
public sealed record AiHttpReply(int Status, string? Body);

/// <summary>Rede da IA (trocada por um falsa nos testes). Nunca lança exceção.</summary>
public interface IAiHttp
{
    Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default);
}

/// <param name="Text">A resposta da IA (vazia quando deu erro).</param>
/// <param name="Error">Mensagem em português para mostrar ao usuário; nunca contém a chave.</param>
public sealed record AiReply(bool Ok, string Text, string? Error = null)
{
    /// <summary>Páginas da internet que a IA consultou (só quando a pesquisa na internet foi usada). Só o endereço e o título.</summary>
    public IReadOnlyList<string>? Sources { get; init; }

    public static AiReply Fail(string error) => new(false, "", error);
}

/// <summary>Faz uma pergunta de texto ao provedor escolhido. Só texto entra e sai; nada é executado.</summary>
public sealed class AiClient(IAiHttp http)
{
    public const int MaxAnswerChars = 5000;

    /// <summary>Só o Gemini pesquisa na internet pela própria IA (ferramenta "Google Search" da API).</summary>
    public static bool CanSearchWeb(AiProvider provider) => provider.Kind == AiApiKind.Gemini;

    public async Task<AiReply> AskAsync(AiProvider provider, string model, string? key, string system, string user, CancellationToken ct = default, bool searchWeb = false)
    {
        if (provider.NeedsKey && string.IsNullOrWhiteSpace(key))
            return AiReply.Fail("Cole a chave do " + provider.Name + " nos Ajustes.");
        if (searchWeb && !CanSearchWeb(provider))
            return AiReply.Fail("A pesquisa na internet só funciona com o Google Gemini. Troque o provedor nos Ajustes.");

        var (url, json, headers) = BuildRequest(provider, model, key?.Trim(), system, user, searchWeb);
        var reply = await http.PostJsonAsync(url, json, headers, ct).ConfigureAwait(false);
        if (reply.Status is < 200 or >= 300)
            return AiReply.Fail(ErrorFor(provider, reply.Status, reply.Body));
        var text = Parse(provider.Kind, reply.Body);
        if (string.IsNullOrWhiteSpace(text))
            return AiReply.Fail("A IA respondeu vazio. Tente de novo ou troque o modelo.");
        text = AiFormat.Tidy(text.Trim());
        return new AiReply(true, text.Length > MaxAnswerChars ? text[..MaxAnswerChars].TrimEnd() + "..." : text) { Sources = searchWeb ? ParseSources(reply.Body) : null };
    }

    /// <summary>Os sites que o Gemini consultou na pesquisa (título e endereço, no máximo 5).</summary>
    internal static IReadOnlyList<string> ParseSources(string? body)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(body))
            return list;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("candidates", out var c) && c.ValueKind == JsonValueKind.Array && c.GetArrayLength() > 0
                && c[0].TryGetProperty("groundingMetadata", out var gm) && gm.TryGetProperty("groundingChunks", out var chunks) && chunks.ValueKind == JsonValueKind.Array)
                foreach (var ch in chunks.EnumerateArray())
                    if (ch.TryGetProperty("web", out var web))
                    {
                        var title = web.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
                        var uri = web.TryGetProperty("uri", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(title ?? uri) && !list.Contains(title ?? uri!))
                            list.Add((title ?? uri)!);
                        if (list.Count >= 5)
                            break;
                    }
        }
        catch (JsonException)
        {
            // Sem fontes: a resposta vale do mesmo jeito, só não cita onde achou.
        }

        return list;
    }

    internal static (string Url, string Json, Dictionary<string, string> Headers) BuildRequest(
        AiProvider p, string model, string? key, string system, string user, bool searchWeb = false)
    {
        var headers = new Dictionary<string, string>();
        if (p.Kind == AiApiKind.Gemini)
        {
            // A chave vai no cabeçalho (não no endereço), para não aparecer em registros de rede.
            headers["x-goog-api-key"] = key ?? "";
            var generation = new { maxOutputTokens = 2500, temperature = 0.4 };
            var contents = new[] { new { role = "user", parts = new[] { new { text = user } } } };
            var instruction = new { parts = new[] { new { text = system } } };
            var json = searchWeb
                ? JsonSerializer.Serialize(new { systemInstruction = instruction, contents, generationConfig = generation, tools = new[] { new { google_search = new { } } } })
                : JsonSerializer.Serialize(new { systemInstruction = instruction, contents, generationConfig = generation });
            return ($"{p.BaseUrl}/models/{Uri.EscapeDataString(model)}:generateContent", json, headers);
        }

        if (!string.IsNullOrWhiteSpace(key))
            headers["Authorization"] = "Bearer " + key;
        var chat = new
        {
            model,
            messages = new object[] { new { role = "system", content = system }, new { role = "user", content = user } },
            max_tokens = 1600,
            temperature = 0.4,
        };
        return ($"{p.BaseUrl}/chat/completions", JsonSerializer.Serialize(chat), headers);
    }

    internal static string? Parse(AiApiKind kind, string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (kind == AiApiKind.Gemini)
            {
                if (!root.TryGetProperty("candidates", out var c) || c.ValueKind != JsonValueKind.Array || c.GetArrayLength() == 0)
                    return null;
                if (!c[0].TryGetProperty("content", out var content) || !content.TryGetProperty("parts", out var parts)
                    || parts.ValueKind != JsonValueKind.Array)
                    return null;
                var sb = new StringBuilder();
                foreach (var part in parts.EnumerateArray())
                    if (part.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                        sb.Append(t.GetString());
                return sb.ToString();
            }

            if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
                return null;
            return choices[0].TryGetProperty("message", out var msg) && msg.TryGetProperty("content", out var text)
                && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string ErrorFor(AiProvider p, int status, string? body = null)
    {
        // O Gemini devolve 400 (e não 401) quando a chave é inválida, e 400 também quando o plano grátis não vale no país.
        if (status == 400 && body is not null)
        {
            if (body.Contains("API_KEY_INVALID", StringComparison.Ordinal) || body.Contains("API key not valid", StringComparison.OrdinalIgnoreCase))
                return "A chave não foi aceita. Confira se copiou inteira, sem espaço sobrando, e se ainda vale.";
            if (body.Contains("FAILED_PRECONDITION", StringComparison.Ordinal) || body.Contains("free tier is not available", StringComparison.OrdinalIgnoreCase))
                return "O plano grátis deste provedor não está disponível para a sua conta ou país. Escolha outro provedor.";
        }

        return Message(p, status);
    }

    private static string Message(AiProvider p, int status) => status switch
    {
        0 when p.Id == "ollama" => "Não consegui falar com o Ollama. Ele está aberto neste PC?",
        0 => "Sem resposta do provedor. Confira a internet e tente de novo.",
        400 => "O provedor recusou o pedido. Se você mudou o modelo em Avançado, volte para o padrão (campo vazio).",
        401 or 403 => "A chave não foi aceita. Confira se copiou inteira e se ainda vale.",
        404 => "Modelo não encontrado. Confira o nome do modelo nos Ajustes.",
        408 => "O provedor demorou demais. Tente de novo.",
        429 => "O limite grátis acabou por agora. Tente mais tarde ou escolha outro provedor.",
        >= 500 => "O provedor está com problema agora. Tente mais tarde.",
        _ => $"O provedor respondeu com erro ({status}).",
    };
}

/// <summary>Rede de verdade (HttpClient). Nunca lança; o corpo da resposta fica só em memória.</summary>
public sealed class AiHttp : IAiHttp
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(45) };

    public async Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            foreach (var (k, v) in headers)
                req.Headers.TryAddWithoutValidation(k, v);
            using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
            var body = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return new AiHttpReply((int)res.StatusCode, body.Length > 200_000 ? null : body);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or InvalidOperationException)
        {
            return new AiHttpReply(0, null);
        }
    }
}
