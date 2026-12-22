using System.Globalization;
using System.Text.Json;

namespace AfsBench.Core.Updates;

public enum UpdateState { UpToDate, Available, Failed }

/// <param name="Message">Texto pronto para mostrar ao usuário (português).</param>
/// <param name="Url">Página da versão nova no GitHub (só quando há versão nova).</param>
/// <param name="Notes">Texto das notas da versão nova (o corpo da release, já limpo), para mostrar no app.</param>
public sealed record UpdateResult(UpdateState State, string Message, string? Url = null, string? Version = null, string? Notes = null,
    string? AssetUrl = null);

/// <summary>
/// Confere no GitHub se existe uma versão mais nova (só lê a página de "releases", nada é baixado nem instalado).
/// A rede entra por uma função, para os testes usarem uma falsa. Nunca lança exceção.
/// </summary>
public static class UpdateChecker
{
    public const string Repo = "opswesley/AfsBench";
    // A lista inteira, e não "releases/latest": o GitHub deixa as versões beta (pre-release) fora do "latest".
    public static string ApiUrl => $"https://api.github.com/repos/{Repo}/releases?per_page=30";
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
            // Lista de releases: fica a de maior versão (rascunho não conta).
            if (root.ValueKind == JsonValueKind.Array)
            {
                var best = new Version(0, 0);
                JsonElement? chosen = null;
                foreach (var item in root.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object || item.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True
                        || !item.TryGetProperty("tag_name", out var n) || n.ValueKind != JsonValueKind.String
                        || !TryParseVersion(n.GetString(), out var v) || chosen is not null && v <= best)
                        continue;
                    best = v;
                    chosen = item;
                }
                root = chosen ?? default;
            }
            string? Field(string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var e)
                && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            var tag = Field("tag_name");
            if (!TryParseVersion(tag, out var latest))
                return new(UpdateState.Failed, "Ainda não existe nenhuma versão publicada para comparar.");
            var page = Field("html_url");
            var notes = CleanNotes(Field("body"));
            var url = IsAllowedUrl(page) ? page : ReleasesPage;
            var shown = Format(latest);
            var asset = FindAsset(root);
            if (Full(latest) > Full(current))
                return new(UpdateState.Available, $"Tem uma versão nova: {shown}. Você está na {Format(current)}.", url, shown, notes, asset);
            return new(UpdateState.UpToDate, $"Você já está na versão mais recente ({Format(current)}).", null, shown);
        }
        catch (JsonException)
        {
            return new(UpdateState.Failed, "A resposta do GitHub veio num formato que não entendi. Tente de novo mais tarde.");
        }
    }

    /// <summary>Deixa o texto da release (markdown) legível no app: tira #, **, `, links e HTML; lista vira "•". Limita o tamanho.</summary>
    public static string? CleanNotes(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return null;
        var lines = new List<string>();
        foreach (var raw in markdown.Replace("\r", "").Split('\n'))
        {
            var l = raw.TrimEnd();
            if (l.StartsWith("**Full Changelog**", StringComparison.OrdinalIgnoreCase)) continue;
            l = System.Text.RegularExpressions.Regex.Replace(l, @"<[^>]+>", "");
            l = System.Text.RegularExpressions.Regex.Replace(l, @"!?\[([^\]]*)\]\([^)]*\)", "$1");
            l = l.Replace("**", "").Replace("`", "");
            var t = l.TrimStart();
            if (t.StartsWith('#')) l = t.TrimStart('#').Trim().ToUpperInvariant();
            else if (t.StartsWith("- ") || t.StartsWith("* ")) l = "• " + t[2..].Trim();
            if (l.Length == 0 && (lines.Count == 0 || lines[^1].Length == 0)) continue;
            lines.Add(l);
        }
        var text = string.Join("\n", lines).Trim();
        if (text.Length == 0) return null;
        return text.Length > 4000 ? text[..4000].TrimEnd() + "..." : text;
    }

    // "1.2" e "1.2.0" são a mesma versão (o Version do .NET trata a parte que falta como menor).
    private static Version Full(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));

    public static string Format(Version v) => v.Revision > 0 ? v.ToString(4) : v.ToString(v.Build >= 0 ? 3 : 2);

    /// <summary>O .zip anexado à release (para a atualização por dentro do programa); null se não houver um endereço permitido.</summary>
    private static string? FindAsset(JsonElement release)
    {
        if (release.ValueKind != JsonValueKind.Object || !release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return null;
        foreach (var a in assets.EnumerateArray())
            if (a.ValueKind == JsonValueKind.Object && a.TryGetProperty("browser_download_url", out var u) && u.ValueKind == JsonValueKind.String
                && UpdateInstaller.IsAllowedDownloadUrl(u.GetString()))
                return u.GetString();
        return null;
    }
}
