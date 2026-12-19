using System.Text.RegularExpressions;

namespace AfsBench.Core.Games;

/// <summary>
/// Limpa nomes de pasta de jogo que vêm sujos (cópias não oficiais): número grudado no começo ("1111EA SPORTS FC 27"), tags entre
/// colchetes, versão, nome do grupo que fez a cópia. É só uma SUGESTÃO para o campo de nome: quem decide é o usuário.
/// </summary>
public static partial class GameTitleCleaner
{
    [GeneratedRegex(@"^\d{2,}(?=[A-Za-z])")]
    private static partial Regex LeadingDigits();

    [GeneratedRegex(@"\[[^\]]*\]|\((?:[^)]*\b(?:repack|crack|fix|build|update|dlc|v\d)[^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex Tags();

    [GeneratedRegex(@"[\s._-]+v?\d+(?:\.\d+){2,}\w*\b.*$|[\s._-]+Build[\s._-]*\d+.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Version();

    [GeneratedRegex(@"[\s._-]*[-_.]\s*(?:CODEX|PLAZA|SKIDROW|RELOADED|FLT|TENOKE|RUNE|DODI|FitGirl|ElAmigos|GOG|DARKSiDERS|HOODLUM|EMPRESS|RAZOR1911|CPY|P2P|Repack|DARKZER0|SiMPLEX|Unleashed|I_KnoW)\b.*$", RegexOptions.IgnoreCase)]
    private static partial Regex KnownGroup();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();

    public static string Clean(string? name)
    {
        var t = (name ?? "").Replace('_', ' ').Trim();
        // Nome no estilo de cópia ("Cyberpunk.2077-CODEX"): sem espaços, os pontos separam as palavras.
        if (!t.Contains(' ') && t.Count(c => c == '.') >= 1 && !t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            t = t.Replace('.', ' ');
        if (t.Length == 0)
            return t;
        t = LeadingDigits().Replace(t, "");
        t = Tags().Replace(t, " ");
        t = KnownGroup().Replace(t, "");
        t = Version().Replace(t, "");
        t = Spaces().Replace(t, " ").Trim(' ', '-', '.', '_');
        return t.Length == 0 ? (name ?? "").Trim() : t;
    }
}

/// <summary>Pedido à IA para achar o nome oficial de um jogo a partir de um nome sujo (só funciona com a IA ligada nos Ajustes).</summary>
public static class AiGameName
{
    public const string System =
        "Você identifica nomes de jogos de PC. Receberá o nome de uma pasta de jogo, que pode estar sujo (grupo de cópia, versão, número grudado). " +
        "Responda SOMENTE com o nome oficial do jogo como aparece na loja Steam, sem comentário e sem aspas. " +
        "Se não tiver certeza de qual jogo é, responda exatamente NAO_SEI. Não invente.";

    public static string Prompt(string rawName) => "Nome da pasta: " + new string((rawName ?? "").Where(c => !char.IsControl(c)).Take(120).ToArray());

    /// <summary>A resposta da IA vira um nome só se for uma linha curta e sem cara de frase; senão null.</summary>
    public static string? Parse(string? reply)
    {
        var t = (reply ?? "").Trim().Trim('"', '\'', '“', '”', '.');
        if (t.Length is < 2 or > 80 || t.Contains('\n') || t.Contains("NAO_SEI", StringComparison.OrdinalIgnoreCase) || t.Contains("não sei", StringComparison.OrdinalIgnoreCase))
            return null;
        // Frase em vez de nome ("O jogo parece ser...").
        return t.Split(' ').Length > 12 || t.EndsWith('?') ? null : t;
    }
}
