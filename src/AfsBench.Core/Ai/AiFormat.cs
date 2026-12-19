using System.Text.RegularExpressions;

namespace AfsBench.Core.Ai;

/// <summary>Arruma o texto que a IA devolve: tira marcas de markdown e, quando veio tudo num bloco só, separa em parágrafos curtos.</summary>
public static partial class AiFormat
{
    public static string Tidy(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return text;
        var t = text.Replace("\r\n", "\n").Replace("**", "").Replace("__", "").Trim();
        t = HeadingMark().Replace(t, "");
        t = TooManyBlankLines().Replace(t, "\n\n");
        if (t.Contains('\n') || t.Length < 160)
            return t;

        // Veio num bloco só: separa em frases e junta de duas em duas (a saudação curta fica sozinha).
        var sentences = SentenceEnd().Split(t).Where(s => s.Length > 0).ToList();
        if (sentences.Count < 3)
            return t;
        var paragraphs = new List<string>();
        var i = 0;
        if (sentences[0].Length <= 40 && sentences[0].EndsWith('!') || sentences[0].Length <= 40 && sentences[0].EndsWith('?'))
            paragraphs.Add(sentences[i++]);
        while (i < sentences.Count)
        {
            var take = sentences[i];
            i++;
            if (i < sentences.Count && take.Length + sentences[i].Length < 260)
                take += " " + sentences[i++];
            paragraphs.Add(take);
        }

        return string.Join("\n\n", paragraphs);
    }

    [GeneratedRegex(@"(?<=[.!?])\s+(?=[A-ZÁÀÂÃÉÊÍÓÔÕÚÇ0-9""“(])")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"^#{1,6}\s+", RegexOptions.Multiline)]
    private static partial Regex HeadingMark();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex TooManyBlankLines();
}
