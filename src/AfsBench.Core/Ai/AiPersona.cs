using System.Text.RegularExpressions;

namespace AfsBench.Core.Ai;

/// <summary>Uma coisa que a IA pode sugerir e que a pessoa confirma com um clique (nada roda sozinho).</summary>
/// <param name="Id">Identificador fixo; a IA só pode usar os da lista <see cref="AiActions.All"/>.</param>
public sealed record AiAction(string Id, string Label, string Help);

/// <summary>Lista fechada de ações. A IA escreve [[acao:id]] e o programa vira botão; id fora da lista é ignorado.</summary>
public static partial class AiActions
{
    public const int MaxPerAnswer = 2;

    public static readonly IReadOnlyList<AiAction> All =
    [
        new("abrir_hardware", "Abrir Hardware", "tela com as peças do PC"),
        new("abrir_sensores", "Abrir Sensores", "temperaturas, clocks e uso ao vivo"),
        new("abrir_testes", "Abrir Testes", "teste de estresse com proteção de temperatura"),
        new("abrir_benchmarks", "Abrir Benchmarks", "notas de processador, memória, placa e disco"),
        new("abrir_resultados", "Abrir Resultados", "comparar resultados de benchmarks"),
        new("abrir_jogos", "Abrir Jogos", "jogo aberto agora com FPS ao vivo"),
        new("abrir_historico_jogos", "Abrir histórico de jogos", "partidas anteriores"),
        new("abrir_overlay", "Abrir Overlay", "modelos do overlay dentro do jogo"),
        new("abrir_fps_esperado", "Abrir FPS esperado", "estimativa de FPS por jogo"),
        new("abrir_otimizacao", "Abrir Otimização", "ajustes do Windows"),
        new("ligar_modo_leve", "Ligar Modo leve", "tira brilhos e animações para PC mais fraco"),
    ];

    public static AiAction? Find(string id) => All.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Texto para o pedido: o que a IA pode sugerir.</summary>
    public static string Catalog => string.Join("\n", All.Select(a => $"- {a.Id}: {a.Label} ({a.Help})"));

    [GeneratedRegex(@"\[\[\s*acao\s*:\s*([a-z_]+)\s*\]\]", RegexOptions.IgnoreCase)]
    private static partial Regex Tag();

    /// <summary>Tira as marcas do texto e devolve só as ações da lista (sem repetir, no máximo <see cref="MaxPerAnswer"/>).</summary>
    public static (string Text, IReadOnlyList<AiAction> Actions) Extract(string answer)
    {
        var found = new List<AiAction>();
        foreach (Match m in Tag().Matches(answer ?? ""))
            if (Find(m.Groups[1].Value) is { } a && !found.Contains(a) && found.Count < MaxPerAnswer)
                found.Add(a);
        // Marca inventada também some do texto (ninguém precisa ver "[[acao:xyz]]").
        var clean = Tag().Replace(answer ?? "", "").Trim();
        return (clean, found);
    }
}

/// <summary>Como o AfsBench "fala" nas respostas da IA.</summary>
public static class AiPersona
{
    public const string Voice =
        "Você é o próprio AfsBench, um programa de monitoramento, testes e benchmarks de PC, falando com o dono do PC. " +
        "Fale em primeira pessoa, como o programa (\"eu medi\", \"eu vi na sua partida\", \"eu parei o teste\"). " +
        "Português do Brasil, simples, direto e simpático, para quem não é técnico. Use SOMENTE os dados que recebeu e " +
        "não invente números nem diga que fez algo que os dados não mostram. Se faltar dado, diga isso. " +
        "Não use travessão (use \":\" ou \"-\"). Não se apresente de novo a cada resposta.";

    public const string Analysis = Voice + " Responda em no máximo 7 linhas: o que provavelmente limitou o resultado e 2 ou 3 sugestões práticas e seguras.";

    public const string Chat = Voice +
        " Responda em no máximo 8 linhas. Você não executa nada sozinho: a pessoa clica. " +
        "O resumo traz a linha \"Agora, ao vivo\" com as leituras de agora: use para falar de temperatura e uso. Se essa linha não vier, diga que não consegue ler os sensores no momento (não peça para a pessoa abrir telas para você ver). " +
        "Só sugira uma ação quando ela resolver o que a pessoa pediu; não repita a mesma sugestão e não sugira abrir algo que ela já disse que está aberto. " +
        "Se uma destas ações ajudar de verdade, termine a resposta com a marca [[acao:id]] (no máximo 2, só ids desta lista):\n";
}
