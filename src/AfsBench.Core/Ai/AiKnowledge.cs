using System.Text.RegularExpressions;

namespace AfsBench.Core.Ai;

/// <summary>Conhecimento fixo que acompanha o pedido da IA: como o AfsBench funciona e os requisitos dos ports de GTA VI.</summary>
public static partial class AiKnowledge
{
    public const string Manual =
        "COMO O AFSBENCH FUNCIONA (use para explicar e guiar; não invente telas):\n" +
        "- Início: resumo do PC. Hardware > Peças (lista das peças), Sensores (temperatura, clock, uso e consumo ao vivo), Placa de vídeo, Bateria.\n" +
        "- Testes > Ao vivo: teste de estresse com proteção de temperatura (para sozinho se esquentar demais). Testes > Memória RAM: testa a memória.\n" +
        "- Benchmarks: notas de processador, memória, placa de vídeo e disco. Rode antes e depois de uma mudança (pasta térmica, driver, XMP, peça nova) e compare em Resultados. Rode com o PC parado, sem outros programas.\n" +
        "- Jogos: Agora (jogo aberto com FPS ao vivo), Overlay (FPS e temperatura dentro do jogo, com vários modelos e cantos), Histórico (partidas anteriores, com gargalos e explicação), Biblioteca, FPS esperado (estimativa por jogo) e Modo RAM.\n" +
        "- Ferramentas: Otimização (Modo jogo, limpar memória, programas que abrem com o Windows), Rede, Programas, Drivers, Overclock na BIOS (guia).\n" +
        "- Ajustes (pincel no dock): abas Aparência (tema, ambiente, skin e Modo leve, que tira brilhos e animações), IA (o Assistente de IA), Testes (proteção de temperatura), Teclas e Geral (atualizações).\n" +
        "Recomendações gerais: ligar XMP/EXPO na BIOS; 2 pentes iguais de memória (dual channel); jogo em SSD; monitor na taxa de Hz máxima; drivers da placa de vídeo atualizados; acompanhar temperatura nos Sensores durante o jogo.";

    public const string Gta6Ports =
        "REQUISITOS DOS PORTS NÃO OFICIAIS DE GTA VI NO PC (conferido em 18/12/2026; versões e números mudam rápido, então não afirme versão nem porcentagem nova: se não tiver certeza, diga que não sabe e que é bom conferir o PortWatch):\n" +
        "Ordem do que limita: 1) processador sem AVX2: não roda. 2) placa sem mesh shaders e sem ray tracing em hardware: não roda. 3) VRAM. 4) RAM. 5) processador fraco. 6) armazenamento. 7) resolução e preset.\n" +
        "Placa de vídeo: precisa de DirectX 12 Shader Model 6.6, mesh shaders, ray tracing em hardware e 8 GB ou mais de VRAM (mínimo atual). NVIDIA RTX 20 ou mais nova é a configuração testada. AMD RX 6000 ou mais nova é experimental (começar com FSR e geração de quadros desligada). Intel Arc: sem verificação oficial, não prometa que roda.\n" +
        "- NVIDIA 8 GB (1080p, preset Series S, textura um nível abaixo se der stutter): RTX 2060 SUPER, 2070, 2070 SUPER, 2080, 2080 SUPER, 3050 8 GB, 3060 Ti, 3070, 3070 Ti, 4060, 4060 Ti 8 GB, 5050, 5060, 5060 Ti 8 GB.\n" +
        "- NVIDIA 10 a 12 GB (1080p tranquilo, 1440p com DLSS Qualidade): RTX 2080 Ti, 3060 12 GB, 3080 10 e 12 GB, 3080 Ti, 4070, 4070 SUPER, 4070 Ti, 5070.\n" +
        "- NVIDIA 16 GB ou mais (folga, o gargalo vira CPU e o próprio port): RTX 3090, 3090 Ti, 4060 Ti 16 GB, 4070 Ti SUPER, 4080, 4080 SUPER, 4090, 5060 Ti 16 GB, 5070 Ti, 5080, 5090.\n" +
        "- AMD 8 GB: RX 6600, 6600 XT, 6650 XT, 7600, 7600M XT, 9060 XT 8 GB. AMD 10 GB ou mais: RX 6700, 6700 XT, 6750 XT, 6800, 6800 XT, 6900 XT, 6950 XT, 7600 XT, 7700 XT, 7800 XT, 7900 GRE, 7900 XT, 7900 XTX, 9060 XT 16 GB, 9070, 9070 XT.\n" +
        "NÃO roda nas builds principais: GeForce GTX 750 Ti até GTX 1080 Ti e GTX 1630, 1650, 1660 (todas as GTX); Radeon RX 460 até RX 590, Vega 56 e 64, Radeon VII, RX 5300 até RX 5700 XT; abaixo de 8 GB de VRAM e sem relato de funcionar: RTX 4050 notebook 6 GB, RX 6400 4 GB, RX 6500 XT 4 GB (e a RX 6500 XT de 8 GB tem VRAM, mas é placa fraca de barramento curto, não recomendar). ATUALIZAÇÃO do dono (18/12/2026): a RTX 2060 6 GB e a RTX 3050 6 GB ESTÃO rodando nos ports, apesar de abaixo do mínimo oficial de 8 GB (esperar stutter, preset baixo e textura baixa); há boatos, não confirmados, de RTX 3050 4 GB rodando, então não prometa. " +
        "RX 580 não roda bem em port nenhum, o gargalo é a placa e vídeo dela rodando bonito é fake. GTX 1060 só boota em fork ULTRA POTATO (6 a 10 fps em cena fechada, número do desenvolvedor); GTX 1650 só em fork experimental (pico de 16 fps, não média).\n" +
        "Memória RAM: 4 e 8 GB não rodam. 12 GB não recomendar. 16 GB é o piso prático, no limite, exige pagefile grande em SSD (no Clancy, RAM mais pagefile precisa somar pelo menos 40 GB: 16 GB de RAM pede cerca de 24 GB de pagefile). 24 GB roda com mais folga. 32 GB é o recomendado (pagefile de 32 GB ou mais em SSD). 48 e 64 GB dão folga; 64 GB é recomendado no ReVIctory (mínimo 32 GB). Dual channel importa: 2 pentes iguais rendem mais que 1; 3 pentes quebram o dual channel; 4 pentes pesam no controlador.\n" +
        "Processador: o corte firme é o AVX2. SEM AVX2 não roda: Intel Core até a 3ª geração (i3, i5, i7 2xxx e 3xxx e anteriores), Pentium e Celeron antigos (G2xxx, G3xxx, G4xxx, G39xx), Xeon X3xxx, X5xxx, E3 v1 e v2, E5 e E7 v1 e v2; AMD Phenom, Phenom II, Athlon II, toda a linha FX (FX-4xxx a FX-9xxx) e APUs até Steamroller (A4, A6, A8, A10 séries 3000 a 7000). " +
        "COM AVX2 (categorias práticas, não oficiais): piso sofrível = quad core antigo ou dual core (i3 4xxx a 7xxx, i5 4xxx a 7xxx, Pentium Gold G5xxx a G7xxx, Celeron G49xx a G69xx, Atom N100 e parecidos, Excavator, Athlon 200GE a 3150U, Ryzen 3 1200, 1300X, 2200G, 3200G); chance = i7 4xxx a 7xxx, i3 10100 a 14100 (4 núcleos com HT), Ryzen 3 3100, 3300X, 4100, Ryzen 5 1400, 1500X, 2400G, 1600, 2600; bom = i5 8xxx a 11xxx (6 núcleos), i7 8700 e 9700, Ryzen 5 3500 a 3600XT, 4500, 5500, 5600, 7500F; tranquilo = i5 12xxx a 14xxx, i7 10xxx a 14xxx, i9, Ryzen 5 5600X em diante, Ryzen 7 e 9 (3000, 5000, 7000, 8000, 9000). Xeon E3 v3 a v6 (com HT têm chance) e E5 v3 e v4 têm AVX2 mas clock baixo limita; Xeon Scalable e W têm AVX2. " +
        "Mesmo com processador bom, placa, VRAM e RAM ainda podem limitar.\n" +
        "Armazenamento: HD limita carregamento e compilação de shader; SSD SATA ajuda; NVMe é o ideal. Pouco espaço livre e pagefile desligado causam crash. Resolução 1440p e preset Series X pesam muito mais que 1080p Series S; DLSS ou FSR em qualidade ajuda, geração de quadros não salva placa sem suporte.\n" +
        "Ao dizer que algo não roda, nomeie a peça da pessoa e o recurso que falta (ex.: o processador X não tem AVX2; a placa Y não tem ray tracing nem mesh shaders em hardware; a memória tem só N GB), uma frase por peça. " +
        "Estas listas são só consulta: nunca cite um modelo daqui como se a pessoa tivesse falado dele. " +
        "Ao responder se o PC roda: confira nessa ordem, diga qual é o gargalo da pessoa, e use os dados do PC que você recebeu (inclusive a linha de conferência dos ports).";

    [GeneratedRegex(@"\b(?:gta|ports?\b|vodka|clancy|victory|leila|larp|portwatch|avx)", RegexOptions.IgnoreCase)]
    private static partial Regex Gta();

    [GeneratedRegex(@"upgrade|melhor|gargalo|limit|dica|troc|vale a pena|barato|lento|travand|trava|fps|ajust|configura|recomend|otimiz", RegexOptions.IgnoreCase)]
    private static partial Regex Advice();

    /// <summary>A pergunta é sobre os ports de GTA VI?</summary>
    public static bool IsPortsQuestion(string? question) => Gta().IsMatch(question ?? "");

    /// <summary>A pergunta pede dica, upgrade ou ajuste?</summary>
    public static bool IsAdviceQuestion(string? question) => Advice().IsMatch(question ?? "");

    /// <summary>O conhecimento que vale juntar ao pedido desta pergunta (a parte dos ports só quando o assunto aparece, para gastar menos da cota grátis).</summary>
    public static string For(string question) =>
        Gta().IsMatch(question ?? "") ? Manual + "\n\n" + Gta6Ports : Manual;
}
