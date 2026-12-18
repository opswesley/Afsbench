using System.Text.RegularExpressions;

namespace AfsBench.Core.Games;

/// <summary>
/// Nome de um jogo para mostrar. A identidade do jogo é o executável; o título da janela muda o tempo todo (alguns
/// jogos e ports escrevem o FPS nele: "Americas | larp 857 fps 1.2 ms/frame"). O nome guardado nos registros nunca é
/// mexido: a limpeza e o nome escolhido pelo usuário valem só na hora de mostrar.
/// </summary>
public static partial class GameNaming
{
    // Número com unidade de medição: "857 fps", "1.2 ms/frame", "1 draws/frame".
    [GeneratedRegex(@"\d+(?:[.,]\d+)?\s*(?:fps|ms(?:/frame)?|draws?(?:/frame)?|frames?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Metric();

    /// <summary>
    /// Tira do título da janela o que é medição ao vivo: partes inteiras separadas por " | " com números de FPS, ms ou
    /// draws somem, e o resto de uma parte depois do número também. Sem nada sobrando, devolve o título como veio.
    /// </summary>
    public static string CleanTitle(string? title)
    {
        var original = (title ?? "").Trim();
        if (original.Length == 0 || !Metric().IsMatch(original))
            return original;
        var parts = original.Split(" | ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var kept = new List<string>();
        foreach (var part in parts)
        {
            if (!Metric().IsMatch(part))
            {
                kept.Add(part);
                continue;
            }
            // Título de uma parte só ("Jogo - 144 FPS"): fica o que vem antes do primeiro número de medição.
            // Com várias partes, a parte com medição inteira some.
            if (parts.Length == 1)
            {
                var head = part[..Metric().Match(part).Index].TrimEnd(' ', '-', '–', ':', '@', '(', '[', '·', '•');
                if (head.Length > 0)
                    kept.Add(head);
            }
        }
        var clean = string.Join(" | ", kept).Trim();
        return clean.Length == 0 ? original : clean;
    }

    /// <summary>
    /// Nome mostrado: o escolhido pelo usuário para este executável (vale para todos os registros dele, passados e
    /// futuros); sem ele, o nome guardado já sem as medições do título.
    /// </summary>
    public static string Display(string exeName, string storedName, IReadOnlyDictionary<string, string>? custom)
    {
        if (custom is not null && !string.IsNullOrWhiteSpace(exeName))
        {
            if (custom.TryGetValue(exeName, out var name) && !string.IsNullOrWhiteSpace(name))
                return name.Trim();
            foreach (var kv in custom)
                if (string.Equals(kv.Key, exeName, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(kv.Value))
                    return kv.Value.Trim();
        }
        var clean = CleanTitle(storedName);
        return clean.Length > 0 ? clean : storedName;
    }
}
