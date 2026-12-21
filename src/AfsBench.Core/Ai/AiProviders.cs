namespace AfsBench.Core.Ai;

public enum AiApiKind { OpenAiCompatible, Gemini }

/// <param name="NeedsKey">Ollama roda no próprio PC e não pede chave.</param>
public sealed record AiProvider(string Id, string Name, AiApiKind Kind, string BaseUrl, string DefaultModel, bool NeedsKey,
    string KeyHelpUrl, string Note);

/// <summary>Provedores de IA gratuitos que o usuário pode escolher (cada um com a própria chave). Só texto sai do PC.</summary>
public static class AiProviders
{
    public const string DefaultId = "gemini";

    public static readonly IReadOnlyList<AiProvider> All =
    [
        new("gemini", "Google Gemini (recomendado)", AiApiKind.Gemini, "https://generativelanguage.googleapis.com/v1beta",
            "gemini-3.5-flash-lite", true, "https://aistudio.google.com/apikey", "Plano grátis com limite por dia."),
        new("groq", "Groq", AiApiKind.OpenAiCompatible, "https://api.groq.com/openai/v1",
            "openai/gpt-oss-120b", true, "https://console.groq.com/keys", "Plano grátis, bem rápido, com limite de uso."),
        new("nvidia", "NVIDIA", AiApiKind.OpenAiCompatible, "https://integrate.api.nvidia.com/v1",
            "nvidia/nemotron-3.5-lightning-30b-a3b", true, "https://build.nvidia.com/settings/api-keys", "Plano grátis para testes, com limite de uso por minuto."),
        new("openrouter", "OpenRouter", AiApiKind.OpenAiCompatible, "https://openrouter.ai/api/v1",
            "meta-llama/llama-3.3-70b-instruct:free", true, "https://openrouter.ai/keys", "Tem modelos grátis (os que terminam em :free)."),
        new("ollama", "Ollama (local)", AiApiKind.OpenAiCompatible, "http://localhost:11434/v1",
            "llama3.2", false, "https://ollama.com/download", "Modo local: roda neste PC, sem chave e sem internet. Pede um PC forte."),
    ];

    public static AiProvider Find(string? id) =>
        All.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}

/// <summary>Configuração da IA (desligada de fábrica). A chave fica protegida pelo Windows; nunca em texto aberto.</summary>
/// <param name="ProtectedKey">Chave já protegida (ver <see cref="IKeyProtector"/>); vazia = sem chave.</param>
public sealed record AiSettings(bool Enabled = false, string ProviderId = AiProviders.DefaultId, string Model = "", string ProtectedKey = "")
{
    public const int MaxModelLength = 100;
    public const int MaxKeyLength = 4000;
    public const int MaxDailyLimit = 1_000_000;

    /// <summary>Limite de chamadas por dia que a pessoa informou (0 = não sei). Só vale para provedores que não dizem o limite sozinhos.</summary>
    public int DailyLimit { get; init; }

    public AiProvider Provider => AiProviders.Find(ProviderId);
    public string EffectiveModel => string.IsNullOrWhiteSpace(Model) ? Provider.DefaultModel : Model.Trim();

    public AiSettings Normalize() => this with
    {
        ProviderId = AiProviders.Find(ProviderId).Id,
        Model = (Model ?? "").Trim() is var m && m.Length <= MaxModelLength && m.All(c => !char.IsControl(c)) ? m : "",
        ProtectedKey = (ProtectedKey ?? "").Length <= MaxKeyLength ? (ProtectedKey ?? "").Trim() : "",
        DailyLimit = Math.Clamp(DailyLimit, 0, MaxDailyLimit),
    };
}

/// <summary>Guarda e abre a chave da IA (no Windows, pela proteção do usuário; trocado por um falso nos testes).</summary>
public interface IKeyProtector
{
    /// <summary>Texto protegido para gravar no arquivo de configurações.</summary>
    string Protect(string plain);

    /// <summary>A chave de volta; null quando não deu para abrir (outro usuário, outro PC, arquivo mexido).</summary>
    string? Unprotect(string stored);
}
