using System.Globalization;
using System.Text.RegularExpressions;
using System.Text;
using AfsBench.Core.Games;
using AfsBench.Core.RamMode;

namespace AfsBench.Core.Ai;

/// <summary>
/// Pedidos à IA sobre a memória RAM (só com a IA ligada nos Ajustes): revisar o que o Modo RAM vai fechar e analisar o que está ocupando a
/// memória agora. A IA só recomenda: quem fecha é o Modo RAM, pelas regras dele, e só quando a pessoa liga.
/// </summary>
public static class AiMemoryAdvice
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");

    public const string System = AiPersona.Voice +
        " Sua tarefa agora é analisar a memória RAM do PC para jogar. Regras: 1) cite os programas pelo nome e o tamanho. " +
        "2) O que está em \"FICA ABERTO\" ou marcado NÃO FECHAR NUNCA entra numa sugestão de fechar. " +
        "3) Para cada grupo diga se fechar é seguro e por quê; avise de programa com janela aberta (pode ter trabalho não salvo) e de ferramenta que a pessoa possa estar usando. " +
        "4) Aponte o que MAIS pesa e o que vale pôr em \"Deixar aberto\" (por exemplo algo que a lista quer fechar mas parece importante), e o que a lista NÃO pegou mas ocupa bastante. " +
        "5) Termine dizendo quanto de RAM deve sobrar e se isso basta ou se o caso é mais RAM. " +
        "Até 10 linhas, parágrafos curtos, listas com \"- \", sem markdown, sem cumprimento. Você só recomenda: não diga que fez nada.";

    public static string PromptForPlan(RamPlan plan, IReadOnlyList<string> exceptions, double? ramPercent)
    {
        var sb = new StringBuilder("O MODO RAM VAI FECHAR (programa, tamanho, processos, se tem janela aberta):\n");
        foreach (var c in plan.Close.Take(25))
            sb.AppendLine($"- {Clip(c.Name)}: {Gb(c.MemoryBytes)}, {c.ProcessCount} processo(s){(c.HasWindow ? ", com janela aberta" : "")}");
        if (plan.Close.Count == 0)
            sb.AppendLine("- nada");
        sb.AppendLine("FICA ABERTO (nunca sugerir fechar):");
        foreach (var k in plan.Kept.Where(k => k.Kind != RamKeepKind.System).Take(25))
            sb.AppendLine($"- {Clip(k.Name)} ({KindText(k.Kind)}: {Clip(k.Reason)})");
        if (plan.Stop.Count > 0)
            sb.AppendLine("SERVIÇOS DO WINDOWS QUE VÃO PARAR: " + string.Join(", ", plan.Stop.Take(20).Select(s => Clip(s.Display))));
        if (exceptions.Count > 0)
            sb.AppendLine("O usuário marcou para DEIXAR ABERTO: " + string.Join(", ", exceptions.Take(40).Select(Clip)));
        sb.AppendLine(string.Create(Pt, $"No total o Modo RAM libera uns {Gb(plan.CloseBytes)}."));
        if (ramPercent is { } p)
            sb.AppendLine(string.Create(Pt, $"A RAM está em {p:0}% de uso agora."));
        sb.AppendLine("Revise esta lista e recomende.");
        sb.AppendLine("No FINAL, em uma linha só, escreva MANTER: seguida dos nomes EXATOS (como aparecem em \"O MODO RAM VAI FECHAR\") que você recomenda deixar abertos, separados por vírgula. Se nenhum, escreva MANTER: nenhum.");
        return sb.ToString();
    }

    /// <summary>
    /// Separa a linha "MANTER: a, b" do texto. Só valem nomes que estão na lista do Modo RAM (a IA não inventa programa) e nunca mais do que
    /// existe nela; a pessoa ainda precisa clicar para eles irem para "Deixar aberto".
    /// </summary>
    public static (string Text, IReadOnlyList<string> Keep) ParseKeep(string? reply, IEnumerable<string> allowed)
    {
        var allowedList = allowed.Select(RamModeRules.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var text = new List<string>();
        var keep = new List<string>();
        foreach (var line in (reply ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            if (Regex.Match(line, @"^\s*(?:[-*•]\s*)?MANTER\s*:\s*(.*)$", RegexOptions.IgnoreCase) is not { Success: true } m)
            {
                text.Add(line);
                continue;
            }

            foreach (var raw in m.Groups[1].Value.Split([',', ';']))
            {
                var name = RamModeRules.Normalize(raw.Trim().Trim('.', '"', '\''));
                if (name.Length > 0 && allowedList.FirstOrDefault(a => a.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } found && !keep.Contains(found, StringComparer.OrdinalIgnoreCase))
                    keep.Add(found);
            }
        }

        return (string.Join("\n", text).Trim(), keep);
    }

    public static string PromptForNow(IReadOnlyList<ProcessMemory> hogs, IReadOnlyList<string> keepOpen, double? ramPercent, string? standby)
    {
        var sb = new StringBuilder();
        if (ramPercent is { } p)
            sb.AppendLine(string.Create(Pt, $"A RAM está em {p:0}% de uso agora."));
        if (standby is not null)
            sb.AppendLine(standby);
        sb.AppendLine(RamPrograms.ForAi(hogs, keepOpen));
        sb.AppendLine("Analise o que está ocupando a memória e diga o que vale fechar antes de jogar.");
        return sb.ToString();
    }

    private static string KindText(RamKeepKind k) => k switch
    {
        RamKeepKind.Protected => "protegido",
        RamKeepKind.Exception => "o usuário marcou",
        RamKeepKind.Game => "o jogo",
        RamKeepKind.Self => "o AfsBench",
        _ => "sistema",
    };

    private static string Gb(long bytes) => (bytes / 1024.0 / 1024 / 1024).ToString("0.0", Pt) + " GB";

    private static string Clip(string? s) => new string((s ?? "").Where(c => !char.IsControl(c)).Take(80).ToArray());
}
