using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AfsBench.Core.Ai;

/// <summary>Resposta da rede: Status 0 = sem resposta (sem internet, tempo esgotado, endereço recusado).</summary>
public sealed record AiHttpReply(int Status, string? Body, AiRateInfo? Rate = null);

/// <summary>Rede da IA (trocada por um falsa nos testes). Nunca lança exceção.</summary>
public interface IAiHttp
{
    Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default);
}

/// <param name="Text">A resposta da IA (vazia quando deu erro).</param>
/// <param name="Error">Mensagem em português para mostrar ao usuário; nunca contém a chave.</param>
public sealed record AiReply(bool Ok, string Text, string? Error = null)
{
    /// <summary>O pedido chegou a sair para o provedor (conta no contador de uso).</summary>
    public bool Sent { get; init; }

    /// <summary>O que o provedor disse sobre o limite nesta resposta, quando disse.</summary>
    public AiRateInfo? Rate { get; init; }

    public static AiReply Fail(string error) => new(false, "", error);
}

/// <summary>Faz uma pergunta de texto ao provedor escolhido. Só texto entra e sai; nada é executado.</summary>
public sealed class AiClient(IAiHttp http)
{
    public const int MaxAnswerChars = 5000;

    /// <param name="thinking">Esforço de raciocínio nos modelos Gemini 3 ("low", "medium" ou "high"). null = o padrão do modelo, que é mínimo e responde quase na hora, mas analisa menos.</param>
    public async Task<AiReply> AskAsync(AiProvider provider, string model, string? key, string system, string user, CancellationToken ct = default, string? thinking = null)
    {
        if (provider.NeedsKey && string.IsNullOrWhiteSpace(key))
            return AiReply.Fail("Cole a chave do " + provider.Name + " nos Ajustes.");

        var (url, json, headers) = BuildRequest(provider, model, key?.Trim(), system, user, thinking);
        var reply = await http.PostJsonAsync(url, json, headers, ct).ConfigureAwait(false);
        // O modelo não aceita esse campo (versões que não são a 3): refaz sem ele em vez de dar erro.
        if (reply.Status == 400 && thinking is not null && reply.Body?.Contains("think", StringComparison.OrdinalIgnoreCase) == true)
        {
            (url, json, headers) = BuildRequest(provider, model, key?.Trim(), system, user);
            reply = await http.PostJsonAsync(url, json, headers, ct).ConfigureAwait(false);
        }

        var sent = reply.Status != 0;
        if (reply.Status is < 200 or >= 300)
            return AiReply.Fail(ErrorFor(provider, reply.Status, reply.Body, reply.Rate)) with { Sent = sent, Rate = reply.Rate };
        var text = Parse(provider.Kind, reply.Body);
        if (string.IsNullOrWhiteSpace(text))
            return AiReply.Fail("A IA respondeu vazio. Tente de novo ou troque o modelo.") with { Sent = sent, Rate = reply.Rate };
        text = AiFormat.Tidy(text.Trim());
        return new AiReply(true, Limit(text)) { Sent = sent, Rate = reply.Rate };
    }

    /// <summary>Corta a resposta comprida sem partir um marcador de ação; os que ficariam de fora vão para o fim.</summary>
    public static string Limit(string text)
    {
        if (text.Length <= MaxAnswerChars)
            return text;
        var kept = text[..MaxAnswerChars];
        var open = kept.LastIndexOf("[[", StringComparison.Ordinal);
        if (open >= 0 && kept.IndexOf("]]", open, StringComparison.Ordinal) < 0)
            kept = kept[..open];
        var lost = Regex.Matches(text, @"\[\[\s*acao\s*:\s*[a-z0-9_]+\s*\]\]", RegexOptions.IgnoreCase)
            .Where(m => m.Index + m.Length > kept.Length).Select(m => m.Value).ToList();
        return kept.TrimEnd() + "..." + (lost.Count > 0 ? "\n" + string.Join(' ', lost) : "");
    }

    internal static (string Url, string Json, Dictionary<string, string> Headers) BuildRequest(
        AiProvider p, string model, string? key, string system, string user, string? thinking = null)
    {
        var headers = new Dictionary<string, string>();
        if (p.Kind == AiApiKind.Gemini)
        {
            // A chave vai no cabeçalho (não no endereço), para não aparecer em registros de rede.
            headers["x-goog-api-key"] = key ?? "";
            var contents = new[] { new { role = "user", parts = new[] { new { text = user } } } };
            var instruction = new { parts = new[] { new { text = system } } };
            // Raciocínio só vai para a família Gemini 3 (as outras usam outro campo e dariam erro).
            var json = thinking is not null && model.StartsWith("gemini-3", StringComparison.OrdinalIgnoreCase)
                ? JsonSerializer.Serialize(new { systemInstruction = instruction, contents, generationConfig = new { maxOutputTokens = 4000, temperature = 0.4, thinkingConfig = new { thinkingLevel = thinking } } })
                : JsonSerializer.Serialize(new { systemInstruction = instruction, contents, generationConfig = new { maxOutputTokens = 2500, temperature = 0.4 } });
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

    internal static string ErrorFor(AiProvider p, int status, string? body = null, AiRateInfo? rate = null)
    {
        if (status == 429)
        {
            var wait = rate?.RetryAfterSeconds ?? AiUsage.ParseRetrySeconds(body);
            return wait is { } s
                ? $"O limite grátis acabou por agora. Tente de novo {AiUsage.WaitText(s)}, ou escolha outro provedor nos Ajustes."
                : "O limite grátis acabou por agora. Tente mais tarde (o limite do dia costuma voltar depois de algumas horas) ou escolha outro provedor nos Ajustes.";
        }

        // O Gemini devolve 400 (e não 401) quando a chave é inválida, e 400 também quando o plano grátis não vale no país.
        // O plano grátis do projeto pode ser recusado também com 403 (a chave está certa, o projeto é que não tem o plano grátis).
        if (status == 403 && body is not null
            && (body.Contains("free tier is not available", StringComparison.OrdinalIgnoreCase) || body.Contains("set up billing", StringComparison.OrdinalIgnoreCase)))
            return "O Google não liberou o plano grátis para o projeto desta chave (a chave está certa). Crie uma chave em outro projeto, ative o pagamento no Google AI Studio ou escolha outro provedor, como o Groq.";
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
    private static int? Header(HttpResponseMessage res, string name) =>
        res.Headers.TryGetValues(name, out var v) && int.TryParse(v.FirstOrDefault(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>Cabeçalhos de limite que alguns provedores mandam (Retry-After e x-ratelimit-*); null se nenhum veio.</summary>
    private static AiRateInfo? ReadRate(HttpResponseMessage res)
    {
        var retry = res.Headers.RetryAfter?.Delta is { } d ? (int)Math.Ceiling(d.TotalSeconds) : Header(res, "retry-after");
        var rate = new AiRateInfo(retry, Header(res, "x-ratelimit-remaining-requests"), Header(res, "x-ratelimit-limit-requests"));
        return rate.RetryAfterSeconds is null && rate.Remaining is null && rate.Limit is null ? null : rate;
    }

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
            return new AiHttpReply((int)res.StatusCode, body.Length > 200_000 ? null : body, ReadRate(res));
        }
        catch (Exception) // o contrato é nunca lançar (endereço inválido, leitura cortada, tempo esgotado...)
        {
            return new AiHttpReply(0, null);
        }
    }
}
