namespace AfsBench.Core.Social;

/// <summary>
/// As redes do Lucas no topo do Início. Os endereços ficam fixos aqui: abrir só aceita um destes três, em https, e
/// nunca um endereço que veio de fora.
/// </summary>
public static class SocialLinks
{
    public static IReadOnlyList<(string Name, string IconKey, Uri Url)> All { get; } =
    [
        ("Twitch", "Icon.twitch", new Uri("https://www.twitch.tv/afslucas")),
        ("YouTube", "Icon.youtube", new Uri("https://www.youtube.com/c/@aflucas")),
        ("TikTok", "Icon.tiktok", new Uri("https://www.tiktok.com/@afslucas")),
    ];

    /// <summary>Verdadeiro só para https e exatamente um dos três endereços (sem usuário, consulta ou outro site).</summary>
    public static bool IsAllowed(Uri? u) =>
        u is { IsAbsoluteUri: true }
        && u.Scheme == Uri.UriSchemeHttps
        && string.IsNullOrEmpty(u.UserInfo)
        && All.Any(l => string.Equals(l.Url.AbsoluteUri, u.AbsoluteUri, StringComparison.Ordinal));

    /// <summary>O endereço da rede pelo nome ("Twitch"), ou null se não for uma das três.</summary>
    public static Uri? Find(string? name) =>
        All.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.Ordinal)).Url;
}
