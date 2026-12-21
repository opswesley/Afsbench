using System.Globalization;
using System.Text.Json.Serialization;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Ai;

/// <summary>O que o provedor contou na resposta: quanto esperar (se bloqueou) e quantas chamadas ainda restam no dia (se informa).</summary>
public sealed record AiRateInfo(int? RetryAfterSeconds = null, int? Remaining = null, int? Limit = null);

/// <summary>Dados do contador, no arquivo `ai-uso.json`. Zera sozinho a cada dia.</summary>
public sealed class AiUsageData
{
    public string Day { get; set; } = "";
    public Dictionary<string, int> Counts { get; set; } = [];
    public Dictionary<string, int> Remaining { get; set; } = [];
    public Dictionary<string, int> Limits { get; set; } = [];
}

[JsonSerializable(typeof(AiUsageData))]
internal sealed partial class AiUsageJsonContext : JsonSerializerContext;

/// <summary>
/// Conta as chamadas que o AfsBench fez hoje a cada provedor e guarda o que o provedor informou sobre o limite
/// (o Groq, por exemplo, diz quantas chamadas restam). O Gemini não informa: aí só vale a contagem do próprio programa.
/// </summary>
public sealed class AiUsage(string? file = null, Func<DateTime>? now = null)
{
    private readonly object gate = new();
    private readonly Func<DateTime> clock = now ?? (() => DateTime.Now);
    private AiUsageData data = new();
    private bool loaded;

    private string Today => clock().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private void Ensure()
    {
        if (!loaded)
        {
            loaded = true;
            if (file is not null)
                data = JsonFileStore.TryLoad(file, AiUsageJsonContext.Default.AiUsageData) ?? new();
        }

        if (data.Day != Today)
            data = new AiUsageData { Day = Today };
    }

    public void Record(string providerId, AiRateInfo? rate)
    {
        lock (gate)
        {
            Ensure();
            data.Counts[providerId] = data.Counts.GetValueOrDefault(providerId) + 1;
            if (rate?.Remaining is { } r) data.Remaining[providerId] = Math.Max(0, r);
            if (rate?.Limit is { } l && l > 0) data.Limits[providerId] = l;
            try { if (file is not null) JsonFileStore.Save(file, data, AiUsageJsonContext.Default.AiUsageData); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* o contador é só um apoio */ }
        }
    }

    public int Count(string providerId)
    {
        lock (gate) { Ensure(); return data.Counts.GetValueOrDefault(providerId); }
    }

    /// <summary>"Usadas hoje: 37 · restam 12 de 30" (o "restam" só aparece quando o provedor informa). Vazio se ainda não usou hoje.</summary>
    public string Text(string providerId)
    {
        lock (gate)
        {
            Ensure();
            var n = data.Counts.GetValueOrDefault(providerId);
            if (n == 0 && !data.Remaining.ContainsKey(providerId))
                return "";
            var text = $"Chamadas à IA hoje: {n}";
            if (data.Remaining.TryGetValue(providerId, out var rest))
                text += data.Limits.TryGetValue(providerId, out var lim) ? $" · restam {rest} de {lim}" : $" · restam {rest}";
            return text;
        }
    }

    /// <summary>
    /// Quanto do limite do dia já foi usado (0 a 1) para a barrinha. Vale o que o provedor informou; senão, o limite que a pessoa
    /// escreveu nos Ajustes. Null quando não há como saber (aí só aparece a contagem).
    /// </summary>
    public double? Fraction(string providerId, int userLimit = 0)
    {
        lock (gate)
        {
            Ensure();
            if (data.Remaining.TryGetValue(providerId, out var rest) && data.Limits.TryGetValue(providerId, out var lim) && lim > 0)
                return Math.Clamp((lim - rest) / (double)lim, 0, 1);
            if (userLimit > 0)
                return Math.Clamp(data.Counts.GetValueOrDefault(providerId) / (double)userLimit, 0, 1);
            return null;
        }
    }

    /// <summary>Aviso quando o limite do dia está perto (últimos 10%) ou acabou; null caso contrário.</summary>
    public string? Warning(string providerId, string providerName, int userLimit = 0)
    {
        lock (gate)
        {
            Ensure();
            if (!data.Remaining.TryGetValue(providerId, out var rest))
            {
                if (userLimit <= 0)
                    return null;
                var used = data.Counts.GetValueOrDefault(providerId);
                if (used >= userLimit)
                    return $"Você chegou ao limite de {userLimit} chamadas por dia que definiu para o {providerName}. Troque de provedor ou espere até amanhã.";
                return used >= userLimit * 0.9
                    ? $"Chegando no limite do {providerName}: {used} de {userLimit} chamadas hoje. Se acabar, troque de provedor nos Ajustes."
                    : null;
            }
            data.Limits.TryGetValue(providerId, out var lim);
            if (rest <= 0)
                return $"O limite de hoje do {providerName} acabou. Troque de provedor nos Ajustes ou espere o limite voltar.";
            if (rest <= Math.Max(3, lim / 10))
                return $"Chegando no limite do {providerName}: restam só {rest} chamadas hoje. Se acabar, troque de provedor nos Ajustes.";
            return null;
        }
    }

    // ---- Quanto esperar, lido da resposta do provedor ----

    /// <summary>Lê o tempo de espera que o Gemini põe no corpo do erro ("retryDelay": "40s" / "retry in 40.5s"). Null se não achar.</summary>
    public static int? ParseRetrySeconds(string? body)
    {
        if (string.IsNullOrEmpty(body))
            return null;
        var m = System.Text.RegularExpressions.Regex.Match(body, @"""retryDelay""\s*:\s*""(\d+(?:\.\d+)?)s""|retry in (\d+(?:\.\d+)?)s",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success)
            return null;
        var text = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s is > 0 and < 7 * 24 * 3600 ? (int)Math.Ceiling(s) : null;
    }

    public static string WaitText(int seconds) => seconds switch
    {
        <= 90 => $"em cerca de {Math.Max(1, seconds)} segundos",
        <= 5400 => $"em cerca de {(seconds + 59) / 60} minutos",
        _ => $"em cerca de {(seconds + 1799) / 3600} horas",
    };
}
