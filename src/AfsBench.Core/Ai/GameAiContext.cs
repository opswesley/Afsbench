using AfsBench.Core.Games;
using AfsBench.Core.Hardware;

namespace AfsBench.Core.Ai;

/// <summary>Tudo o que o programa já sabe sobre uma partida e entrega à IA junto com os números: diagnóstico por regra, anotação do usuário, programas na RAM, peças.</summary>
public static class GameAiContext
{
    public static string Build(GameSessionRecord r, IReadOnlyList<GameSessionRecord> all, HardwareInventory? inv, IReadOnlyList<string>? keepOpen, string? note)
    {
        var others = all.Where(o => o.Id != r.Id && string.Equals(o.Game.ExeName, r.Game.ExeName, StringComparison.OrdinalIgnoreCase)).ToList();
        var parts = new List<string> { "DIAGNÓSTICO CALCULADO PELO AFSBENCH (números reais desta partida):", GameDiagnoser.Analyze(r, others, inv, keepOpen).ToText() };
        if (!string.IsNullOrWhiteSpace(note))
            parts.Add("ANOTAÇÃO DO USUÁRIO SOBRE ESTE JOGO (diz qual é o jogo e a configuração; trate a partida como esse jogo): " + note.Trim());
        if (RamPrograms.ForAi(r.RamHogs, keepOpen) is { Length: > 0 } hogs)
            parts.Add(hogs);
        if (inv is not null)
            parts.Add("PEÇAS DO PC:\n" + AiContext.Build(inv, null, null, []));
        // Ports de GTA VI: a anotação ou o nome diz que é isso, então vale o que se sabe dos requisitos deles.
        if (AiKnowledge.IsPortsQuestion($"{note} {r.Game.Name} {r.Game.ExeName}"))
            parts.Add("REFERÊNCIA (requisitos dos ports de GTA VI; use só o que ajudar a analisar esta partida):\n" + AiKnowledge.Gta6Ports);
        return string.Join("\n", parts);
    }
}
