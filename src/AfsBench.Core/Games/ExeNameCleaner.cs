using System.Globalization;
using System.Text.RegularExpressions;

namespace AfsBench.Core.Games;

/// <summary>
/// Último recurso para o nome do jogo: limpa o nome do executável ("Stray-Win64-Shipping" vira "Stray",
/// "Driveclub-PC" vira "Driveclub"). O nome do processo continua sendo a chave do histórico.
/// </summary>
public static partial class ExeNameCleaner
{
    public static string Clean(string exeName)
    {
        var s = exeName.Trim();
        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            s = s[..^4];
        string before;
        do
        {
            before = s;
            s = TechnicalSuffix().Replace(s, "");
        } while (s != before && s.Length > 0);
        s = Separators().Replace(s, " ").Trim();
        if (s.Length == 0)
            return exeName;
        // Só mexe em maiúsculas quando o nome veio todo em minúsculas (siglas como RDR2 ficam como estão).
        return s == s.ToLowerInvariant() || s.Contains(' ')
            ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant())
            : s;
    }

    [GeneratedRegex(@"[-_ .]?(win64|win32|shipping|pc|runtime|x64|x86|dx11|dx12|vulkan|launcher|retail|release)$", RegexOptions.IgnoreCase)]
    private static partial Regex TechnicalSuffix();

    [GeneratedRegex(@"[-_]+")]
    private static partial Regex Separators();
}
