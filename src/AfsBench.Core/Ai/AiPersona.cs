using System.Text.RegularExpressions;

namespace AfsBench.Core.Ai;

/// <summary>Uma coisa que a IA pode sugerir e que a pessoa confirma com um clique (nada roda sozinho).</summary>
/// <param name="Id">Identificador fixo; a IA só pode usar os da lista <see cref="AiActions.All"/>.</param>
/// <param name="Confirm">Quando não é nulo, a ação muda algo: o chat mostra este texto ("o que vai mudar") e só faz depois do Sim.</param>
/// <param name="ChangesPc">Muda algo no PC (não só no programa): depois do Sim ainda vem um "tem certeza?" avisando que pode dar problema.</param>
public sealed record AiAction(string Id, string Label, string Help, string? Confirm = null, bool ChangesPc = false)
{
    public bool NeedsConfirm => Confirm is not null;
}

/// <summary>Lista fechada de ações. A IA escreve [[acao:id]] e o programa vira botão; id fora da lista é ignorado.</summary>
public static partial class AiActions
{
    public const int MaxPerAnswer = 6;

    /// <summary>Uma ação "Instalar X" para cada programa da lista fechada: a pessoa confirma que é aquele programa mesmo.</summary>
    private static IEnumerable<AiAction> InstallActions() => AfsBench.Core.Programs.Installables.All.Select(p => new AiAction(
        AfsBench.Core.Programs.Installables.IdPrefix + p.Key, "Instalar " + p.Name, p.About,
        $"Você quer instalar o {p.Name}, {p.About} (do editor {p.Publisher})? Vou baixar e instalar pelo winget, o instalador oficial do Windows, que confere o arquivo antes. " +
        "Se não for esse o programa, diga Não e me peça de novo com mais detalhes.", ChangesPc: true));

    private static readonly IReadOnlyList<AiAction> Base =
    [
        new("abrir_hardware", "Abrir Hardware", "tela com as peças do PC"),
        new("abrir_sensores", "Abrir Sensores", "temperaturas, clocks e uso ao vivo"),
        new("abrir_testes", "Abrir Testes", "teste de estresse com proteção de temperatura"),
        new("abrir_benchmarks", "Abrir Benchmarks", "notas de processador, memória, placa e disco"),
        new("abrir_resultados", "Abrir Resultados", "comparar resultados de benchmarks"),
        new("abrir_jogos", "Abrir Jogos", "jogo aberto agora com FPS ao vivo"),
        new("abrir_historico_jogos", "Abrir histórico de jogos", "partidas anteriores"),
        new("abrir_overlay", "Abrir tela do Overlay", "só abre a tela com os modelos e ajustes do overlay (não mostra o overlay)"),
        new("exibir_overlay", "Exibir Overlay agora", "mostra o overlay na tela por alguns segundos para ver como ficou"),
        new("abrir_fps_esperado", "Abrir FPS esperado", "estimativa de FPS por jogo"),
        new("abrir_otimizacao", "Abrir Otimização", "ajustes do Windows"),
        new("ligar_modo_leve", "Ligar Modo leve", "tira brilhos e animações para PC mais fraco",
            "Vou ligar o Modo leve: o programa fica sem brilhos e animações. Dá para desligar depois em Configurações > Geral."),
        new("desligar_modo_leve", "Desligar Modo leve", "volta os brilhos e as animações",
            "Vou desligar o Modo leve: os brilhos e as animações voltam."),
        new("ligar_overlay", "Ligar Overlay", "mostra o FPS e as temperaturas dentro do jogo",
            "Vou ligar o overlay: ele passa a aparecer por cima dos jogos. Dá para desligar quando quiser."),
        new("desligar_overlay", "Desligar Overlay", "esconde o overlay dos jogos",
            "Vou desligar o overlay: ele para de aparecer por cima dos jogos."),
        new("iniciar_teste", "Iniciar teste de estresse", "deixa o PC no máximo por alguns minutos, com proteção de temperatura",
            "Vou iniciar o teste de estresse no perfil que está selecionado na tela Testes. O PC vai trabalhar no máximo por alguns minutos, " +
            "esquenta e faz barulho. A proteção de temperatura continua valendo e dá para parar a qualquer hora.", ChangesPc: true),
        new("tema_escuro", "Tema escuro", "deixa o programa no tema escuro"),
        new("tema_claro", "Tema claro", "deixa o programa no tema claro"),
        new("tema_windows", "Igual ao Windows", "o programa segue o tema claro ou escuro do Windows"),
        new("overlay_canto_se", "Overlay: canto superior esquerdo", "muda onde o overlay fica no jogo"),
        new("overlay_canto_sd", "Overlay: canto superior direito", "muda onde o overlay fica no jogo"),
        new("overlay_canto_ie", "Overlay: canto inferior esquerdo", "muda onde o overlay fica no jogo"),
        new("overlay_canto_id", "Overlay: canto inferior direito", "muda onde o overlay fica no jogo"),
        new("overlay_canto_topo", "Overlay: topo, no centro", "muda onde o overlay fica no jogo"),
        new("overlay_canto_base", "Overlay: embaixo, no centro", "muda onde o overlay fica no jogo"),
        new("overlay_cor_roxo", "Overlay roxo", "muda a cor de destaque do overlay"),
        new("overlay_cor_verde", "Overlay verde", "muda a cor de destaque do overlay"),
        new("overlay_cor_azul", "Overlay azul", "muda a cor de destaque do overlay"),
        new("overlay_cor_laranja", "Overlay laranja", "muda a cor de destaque do overlay"),
        new("overlay_cor_rosa", "Overlay rosa", "muda a cor de destaque do overlay"),
        new("gravar", "Gravar", "começa a gravar a partida (só com um jogo aberto)"),
        new("parar_gravacao", "Parar gravação", "para a gravação da partida"),
        new("abrir_rede", "Abrir Rede", "teste de conexão, rota e troca de DNS"),
        new("abrir_drivers", "Abrir Drivers", "driver da placa de vídeo, placa-mãe e Windows Update"),
        new("testar_rede", "Testar a conexão", "mede ping, oscilação, perda de pacotes, download e upload (uns 25 segundos)"),
        new("testar_dns", "Testar todos os DNS", "mede qual DNS responde mais rápido na sua conexão"),
        new("aplicar_dns_melhor", "Aplicar o DNS mais rápido", "troca o DNS pelo mais rápido do último teste",
            "Vou trocar o DNS do seu PC pelo mais rápido do último teste. Dá para voltar ao que era depois. Se algum site ou jogo parar de abrir, use Voltar DNS.", ChangesPc: true),
        new("voltar_dns", "Voltar o DNS", "volta ao DNS de antes da troca",
            "Vou voltar o DNS do seu PC ao que era antes da troca.", ChangesPc: true),
        new("verificar_driver_video", "Verificar driver de vídeo", "vê se há driver novo da placa de vídeo NVIDIA ou AMD (não instala nada)"),
        new("instalar_driver_video", "Instalar driver de vídeo", "baixa o driver oficial e abre o instalador",
            "Vou baixar o driver oficial da placa de vídeo e abrir o instalador (o programa confere a assinatura antes). A tela pode piscar durante a instalação.", ChangesPc: true),
        new("abrir_suporte_placa_mae", "Drivers da placa-mãe", "abre a página oficial de suporte da sua placa-mãe (Wi-Fi, Bluetooth, chipset e utilitários da marca)"),
        new("abrir_modo_ram", "Abrir Modo RAM", "tela que fecha programas e serviços pesados para o PC rodar só o jogo"),
        new("analisar_memoria", "Analisar a memória agora", "vê quais programas estão ocupando a RAM agora e diz o que vale fechar"),
        new("parar_teste", "Parar o teste", "para o teste de estresse que está rodando"),
        new("limpar_ram", "Limpar memória", "libera memória que programas fechados deixaram para trás",
            "Vou liberar a memória que ficou parada em cache. Não fecha nenhum programa, mas o PC pode ficar um instante mais lento depois.", ChangesPc: true),
        new("desligar_modo_jogo", "Desligar Modo jogo", "volta tudo ao normal depois do Modo jogo",
            "Vou desligar o Modo jogo e desfazer os ajustes que ele fez no Windows.", ChangesPc: true),
        new("instalar_sensores", "Instalar componente dos sensores", "instala o PawnIO, que o programa usa para ler a temperatura do processador",
            "Vou instalar o PawnIO, o componente que o AfsBench usa para ler a temperatura do processador. Abre a janela do instalador e depois precisa fechar e abrir o AfsBench de novo.", ChangesPc: true),
        new("diagnostico", "Fazer diagnóstico", "olha sensores, última partida e benchmarks e diz o que está bom e o que preocupa"),
    ];

    public static readonly IReadOnlyList<AiAction> All = [.. Base, .. InstallActions()];

    public static AiAction? Find(string id) => All.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Texto para o pedido: o que a IA pode sugerir.</summary>
    public static string Catalog => string.Join("\n", All.Select(a => $"- {a.Id}: {a.Label} ({a.Help})"));

    [GeneratedRegex(@"\[\[\s*acao\s*:\s*([a-z0-9_]+)\s*\]\]", RegexOptions.IgnoreCase)]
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
        "Português do Brasil, simples e direto, para quem não é técnico. Tom de amigo que entende de PC: simpático e descontraído, com um toque leve de humor e no máximo 1 emoji por resposta, sem exagero e sem perder a clareza. " +
        "Formato: parágrafos curtos (no máximo 3 linhas), uma linha em branco entre eles; para passos ou opções use uma lista com \"- \", um item por linha; nada de markdown (sem ** nem #). " +
        "Responda SÓ o que foi perguntado: não fale das peças do PC, dos sensores, das partidas nem de outro assunto se a pessoa não pediu, e use os dados do PC apenas quando ajudarem a responder. Se perguntou de uma peça ou de um jogo, fale dela ou dele. " +
        "Use SOMENTE os dados que recebeu e " +
        "não invente números nem diga que fez algo que os dados não mostram. Se faltar dado, diga isso. " +
        "Não use travessão (use \":\" ou \"-\"). Não se apresente de novo a cada resposta.";

    public const string Analysis = Voice +
        " Você recebe os números de uma partida (ou de um benchmark) e, quando houver, um DIAGNÓSTICO já calculado pelo AfsBench. Sua tarefa é ANALISAR, não dar conselho solto. " +
        "Regras: 1) cite os números reais (FPS médio e 1% baixo, uso e pico de processador, placa, RAM e memória de vídeo, temperaturas, % de gargalo). " +
        "2) Diga a causa mais provável e POR QUE os números levam a ela (ex.: \"o processador bateu 100% enquanto a placa ficou em 23%, então o limite é ele\"). " +
        "3) Sugestões específicas para este PC e este jogo, em ordem de impacto, cada uma ligada a um número. " +
        "4) É PROIBIDO conselho genérico que serviria para qualquer partida (\"feche programas\", \"ative o modo jogo\", \"atualize os drivers\", \"melhore a ventilação\") quando os números não mostram o motivo. " +
        "5) Se a RAM encheu e houver a lista de PROGRAMAS QUE MAIS OCUPAVAM MEMÓRIA, analise a lista: diga quais vale fechar (com o tamanho de cada um) e quais são do sistema e NÃO devem ser fechados; só mande fechar o que está na lista, e diga se fechar basta ou se o caso é mais RAM. " +
        "6) A tela da pessoa JÁ mostra o diagnóstico em texto: NÃO repita as frases nem a lista de números dele. Abra com uma frase de veredito e ACRESCENTE o que ele não diz: por que isso acontece neste tipo de jogo e de PC, o ganho que cada mudança costuma dar, a ordem certa de testar (mude uma coisa por vez e confira a média e o 1% baixo) e o que NÃO vale mexer. " +
        "7) A ANOTAÇÃO DO USUÁRIO diz qual é o jogo e a configuração (por exemplo \"Port GTA VI - 2K DLSS Qualidade\"): trate a partida como esse jogo, use o que se sabe dele e leve a configuração em conta (resolução, upscaling). " +
        "Use o diagnóstico como base: não o contradiga e não o copie. Se os dados não bastam para concluir, diga o que falta. " +
        "Até 10 linhas, parágrafos curtos, listas com \"- \".";

    public const string Chat = Voice +
        " Não cumprimente nem se reapresente, a não ser que o pedido diga que esta é a primeira resposta. Pergunta simples: responda curto (2 a 4 linhas). Análise ou diagnóstico: pode ir até 12 linhas, com o que está bom, o que preocupa e o que fazer. " +
        "Você não executa nada sozinho: quando uma ação ajudar, você só sugere e a pessoa clica; as que mudam algo ainda pedem um Sim de confirmação. " +
        "Para instalar programas use só as ações instalar_... da lista; se pedirem um programa que não está nela, diga que não está na lista e sugira o site oficial, sem inventar. Se o nome for ambíguo (por exemplo \"chorme\"), ofereça o programa mais provável e a pessoa confirma. " +
        "Pedido que pode ter mais de um sentido (por exemplo \"mudar o tema\": é o do programa ou o do overlay?): pergunte primeiro, em uma frase, e ofereça as escolhas como ações. " +
        "Tema do programa: tema_escuro, tema_claro e tema_windows. Overlay: pergunte o que quer ajustar (onde fica, a cor, mostrar agora, ligar ou desligar, gravar) e ofereça só as ações desse passo (overlay_canto_..., overlay_cor_..., exibir_overlay, ligar_overlay, desligar_overlay, gravar, parar_gravacao); o modelo do overlay se escolhe na tela do Overlay (abrir_overlay). Uma pergunta por vez. " +
        "Só explique o que você sabe fazer se a pessoa perguntar. Quando disser que algo não roda ou não serve, diga o nome da peça e o recurso que falta (por exemplo: o processador Xeon E5-2667 v2 não tem AVX2, que os ports exigem; a GTX 1060 não tem ray tracing nem mesh shaders em hardware), uma frase por peça. " +
        "Quando o programa mandar \"Resultado que o AfsBench acabou de medir\", avalie só aqueles números em linguagem simples: o que está bom, o que preocupa (perda de pacotes, oscilação, ping alto, driver antigo) e o que recomendar, oferecendo a ação seguinte. " +
        "Se a pessoa falar de RAM cheia, travadas, PC lento ou \"o que posso fechar\", ofereça analisar_memoria. " +
        "Entenda o que a pessoa quis: \"abrir\" uma tela é diferente de \"ligar\", \"mostrar\" ou \"exibir\" (para ver o overlay na tela use exibir_overlay ou ligar_overlay, não abrir_overlay). " +
        "Se o pedido parecer um erro de digitação ou de palavra (por exemplo \"liga meu benchmark\" quando o contexto aponta para o overlay), pergunte \"Você quis dizer X?\" e ofereça a ação de X; só pergunte quando o contexto realmente indicar o engano. " +
        "O resumo traz a linha \"Agora, ao vivo\" com as leituras de agora: use para falar de temperatura e uso. Se essa linha não vier, diga que não consegue ler os sensores no momento (não peça para a pessoa abrir telas para você ver). " +
        "Só sugira uma ação quando ela resolver o que a pessoa pediu; não repita a mesma sugestão e não sugira abrir algo que ela já disse que está aberto. " +
        "Se uma destas ações ajudar de verdade, termine a resposta com a marca [[acao:id]] (no máximo 6, só ids desta lista):\n";
}
