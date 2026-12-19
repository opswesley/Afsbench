using System.Globalization;
using System.Text.Json;

namespace AfsBench.Core.Ai;

/// <summary>Estimativa de FPS feita pela IA com pesquisa na internet (só Gemini). Nunca é nota oficial.</summary>
public sealed record AiFpsEstimate(double Avg, double Low1, string Confidence, string Reason, IReadOnlyList<string> Sources)
{
    public const string Disclaimer = "Isto é uma estimativa feita por IA com base em informações da internet: não é uma nota oficial e pode errar. Use como guia.";

    public string Describe(string game)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder();
        sb.Append(string.Create(inv, $"Estimativa da IA para {game}: cerca de {Avg:0} FPS em média"));
        if (Low1 > 0)
            sb.Append(string.Create(inv, $" (1% baixo perto de {Low1:0})"));
        sb.Append(". Confiança: ").Append(Confidence).Append('.');
        if (Reason.Length > 0)
            sb.Append('\n').Append(Reason);
        if (Sources.Count > 0)
            sb.Append("\nFontes consultadas: ").Append(string.Join("; ", Sources)).Append('.');
        sb.Append('\n').Append(Disclaimer);
        return sb.ToString();
    }
}

public static class AiFps
{
    public const string System =
        "Você estima FPS de jogos no PC. PESQUISE na internet benchmarks e requisitos reais do jogo pedido (de preferência testes com a mesma placa de vídeo ou parecida) " +
        "e estime o FPS médio e o 1% baixo para o hardware e a configuração dados. Responda SOMENTE um JSON, sem texto fora dele, neste formato: " +
        "{\"avg\": número ou null, \"low1\": número ou null, \"confianca\": \"baixa\" | \"media\" | \"alta\", \"motivo\": \"1 a 2 frases em português dizendo em que dados você se baseou\"}. " +
        "Se não achar dados suficientes, use avg null e explique no motivo. Não invente números.";

    public static string Prompt(string game, string? cpu, string? gpu, double? ramGb, string resolution, string preset, string upscaling) =>
        $"Jogo: {Clean(game)}\nProcessador: {Clean(cpu ?? "não informado")}\nPlaca de vídeo: {Clean(gpu ?? "não informada")}\n" +
        (ramGb is { } r ? string.Create(CultureInfo.InvariantCulture, $"Memória RAM: {r:0} GB\n") : "") +
        $"Resolução: {resolution}\nQualidade gráfica: {preset}\nUpscaling (DLSS/FSR): {upscaling}";

    private static string Clean(string s) => new string(s.Where(c => !char.IsControl(c)).Take(100).ToArray());

    /// <summary>Lê o JSON da resposta (aceita texto em volta). Devolve null se não deu número válido.</summary>
    public static AiFpsEstimate? Parse(string? text, IReadOnlyList<string>? sources)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
            return null;
        try
        {
            using var doc = JsonDocument.Parse(text[start..(end + 1)]);
            var root = doc.RootElement;
            double? Num(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d) ? d : null;
            if (Num("avg") is not { } avg || avg < 5 || avg > 1500)
                return null;
            var low = Num("low1") is { } l and > 0 and <= 1500 && l <= avg ? l : 0;
            var conf = root.TryGetProperty("confianca", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString()!.Trim().ToLowerInvariant() : "baixa";
            conf = conf switch { "alta" => "alta", "media" or "média" => "média", _ => "baixa" };
            var reason = root.TryGetProperty("motivo", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString()!.Trim() : "";
            if (reason.Length > 400)
                reason = reason[..400];
            return new AiFpsEstimate(Math.Round(avg), Math.Round(low), conf, reason, sources ?? []);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
