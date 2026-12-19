using System.Globalization;
using System.Text.Json;

namespace AfsBench.Core.Updates;

public enum UpdateState { UpToDate, Available, Failed }

/// <param name="Message">Texto pronto para mostrar ao usuário (português).</param>
/// <param name="Url">Página da versão nova no GitHub (só quando há versão nova).</param>
public sealed record UpdateResult(UpdateState State, string Message, string? Url = null, string? Version = null);

/// <summary>
/// Confere no GitHub se existe uma versão mais nova (só lê a página de "releases", nada é baixado nem instalado).
/// A rede entra por uma função, para os testes usarem uma falsa. Nunca lança exceção.
/// </summary>
public static class UpdateChecker
{
    public const string Repo = "opswesley/AfsBench";
    public static string ApiUrl => $"https://api.github.com/repos/{Repo}/releases/latest";
    public static string ReleasesPage => $"https://github.com/{Repo}/releases";

    /// <summary>Só endereços do repositório do AfsBench podem ser abertos pelo botão.</summary>
    public static bool IsAllowedUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
        && u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
        && u.AbsolutePath.StartsWith("/" + Repo + "/", StringComparison.OrdinalIgnoreCase);

    public static bool TryParseVersion(string? text, out Version version)
    {
        version = new Version(0, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim().TrimStart('v', 'V');
        var cut = t.IndexOfAny(['-', '+', ' ']);
        if (cut >= 0) t = t[..cut];
        if (!Version.TryParse(t, out var v)) return false;
        version = v;
        return true;
    }

    public static async Task<UpdateResult> CheckAsync(Func<string, CancellationToken, Task<string?>> get, Version current, CancellationToken ct = default)
    {
        string? json;
        try { json = await get(ApiUrl, ct).ConfigureAwait(false); }
        catch (Exception ex) when (ex is not OperationCanceledException) { json = null; }
        if (string.IsNullOrWhiteSpace(json))
            return new(UpdateState.Failed, "Não consegui verificar agora. Confira a internet e tente de novo.");
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
            if (!TryParseVersion(tag, out var latest))
                return new(UpdateState.Failed, "Ainda não existe nenhuma versão publicada para comparar.");
            var page = root.TryGetProperty("html_url", out var h) ? h.GetString() : null;
            var url = IsAllowedUrl(page) ? page : ReleasesPage + "/latest";
            var shown = latest.ToString(latest.Build >= 0 ? 3 : 2);
            if (latest > current)
                return new(UpdateState.Available, $"Tem uma versão nova: {shown}. Você está na {Format(current)}.", url, shown);
            return new(UpdateState.UpToDate, $"Você já está na versão mais recente ({Format(current)}).", null, shown);
        }
        catch (JsonException)
        {
            return new(UpdateState.Failed, "A resposta do GitHub veio num formato que não entendi. Tente de novo mais tarde.");
        }
    }

    public static string Format(Version v) => v.ToString(v.Build >= 0 ? 3 : 2);
}
