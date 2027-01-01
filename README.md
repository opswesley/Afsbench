<div align="center">

# AfsBench

**Monitor de hardware, testes de estresse, benchmarks, FPS com overlay, biblioteca de jogos, ajustes do Windows e um assistente de IA opcional, tudo num programa só, para Windows.**

![Plataforma](https://img.shields.io/badge/plataforma-Windows%2010%20%7C%2011-0a8fb8)
![Versão](https://img.shields.io/badge/vers%C3%A3o-0.0.6%20(beta)-3ed6ff)
![.NET](https://img.shields.io/badge/.NET-10-512bd4)
![Idioma](https://img.shields.io/badge/idioma-portugu%C3%AAs%20(BR)-green)
![Licença](https://img.shields.io/badge/licen%C3%A7a-uso%20pessoal%20e%20n%C3%A3o%20comercial-lightgrey)

<img src="docs/imagens/inicio.png" alt="Tela Início do AfsBench, com processador, memória, placa de vídeo, placa-mãe, monitores, discos e sistema ao vivo" width="920">

</div>

> **Beta (0.0.6).** Foram mais de 3 meses de trabalho até aqui, mas ainda há bugs para consertar e coisas para deixar
> mais estáveis. Leia [Estado atual e compatibilidade](#estado-atual-e-compatibilidade) antes de usar.
> Parte dos prints abaixo vem do teste automático do programa, com **dados de exemplo** (nomes de jogos, FPS e
> temperaturas inventados); o Início, o Overlay, o chat da IA e a Placa de vídeo são prints reais de um PC de verdade.

## Novidades da 0.0.6 beta

Uma revisão completa do programa, com **49 problemas corrigidos**:

- **Atualização automática mais segura:** não fecha o programa no meio de um driver, teste ou Modo jogo, guarda a cópia antiga se algo falhar e não insiste em repetição.
- **Seu Windows respeitado:** o botão JOGAR não apaga mais a sua preferência de placa de vídeo e tela cheia; o DNS e o Modo RAM voltam direito ao original.
- **Diagnósticos mais certos:** Saúde do PC, teste de estresse, velocidade de upload, memória em canal único e análise das partidas.

## Novidades da 0.0.5 beta

<div align="center">
<img src="docs/imagens/modo-ram-analise.png" alt="Modo RAM com barra de carregamento e a análise item por item" width="900">
</div>

- **Modo RAM mais claro:** uma **barra de carregamento** com a etapa de agora ("Fechando programas (3 de 8): chrome") ao ligar e desligar, a análise **item por item** (cada programa com a memória que usa, os serviços que param e o que fica aberto), liberação da memória em espera e **RAM livre de X para Y**. Se um serviço **não voltar sozinho**, um aviso em **vermelho** cita cada um.
- **USB que faz sentido:** o programa lê o **nome** de cada aparelho e separa o que **você** ligou do que é peça de dentro do PC (luzes RGB da placa, Bluetooth, tela do water cooler). Os internos aparecem numa linha própria: **"Internos da placa"**.
- **Ajustes reorganizados em 5 abas:** Aparência, **IA**, **Testes**, Teclas e Geral. A IA ganhou aba própria, com a **bolinha verde "Conectado"** (confere sozinho) e uma **barrinha do limite** de uso que fica **vermelha nos últimos 10%**.
- **Placa de vídeo integrada** (Intel HD/UHD): agora mostra o **uso**. **Bateria:** quando o Windows não estima o tempo, o programa calcula pelo consumo de agora.
- **Driver dos sensores (PawnIO):** depois de instalar, um botão **"Reiniciar o AfsBench agora"** aplica a mudança.
- **Atualização por dentro do programa:** em Ajustes > Geral, "Verificar atualização" mostra **"O que muda na versão nova"** e o botão **"Baixar e atualizar"**: o AfsBench baixa a versão nova, troca a própria pasta (guardando uma cópia que volta se algo falhar) e abre de novo. Seus dados não são tocados.
- Correções de segurança e estabilidade: veja o [CHANGELOG](CHANGELOG.md) e o [relatório de QA](docs/QA.md).

**Os Ajustes em 5 abas:**

| Aparência | IA | Testes | Teclas | Geral |
|---|---|---|---|---|
| <img src="docs/imagens/ajustes-aparencia.png" alt="Ajustes, aba Aparência"> | <img src="docs/imagens/ajustes-ia.png" alt="Ajustes, aba IA, com a bolinha de conectado e a barra de limite"> | <img src="docs/imagens/ajustes-testes.png" alt="Ajustes, aba Testes"> | <img src="docs/imagens/ajustes-teclas.png" alt="Ajustes, aba Teclas"> | <img src="docs/imagens/ajustes-geral.png" alt="Ajustes, aba Geral"> |
| modo, ambiente, cores, skin e Modo leve | provedor, chave, conexão e limite | proteção de temperatura e sensores | atalhos | atualizações e avisos de USB |

## Sumário

1. [O que é](#o-que-é)
2. [A história do projeto](#a-história-do-projeto) · [Comunidade e suporte](#comunidade-e-suporte)
3. [Destaques](#destaques)
4. [Tour pelas telas](#tour-pelas-telas)
   - [Início](#início) · [Hardware](#hardware) · [Testes](#testes) · [Benchmarks](#benchmarks)
   - [Jogos](#jogos) · [Overlay](#overlay-81-modelos) · [Ferramentas](#ferramentas) · [Relatórios](#relatórios)
   - [Ajustes: temas, skins e modo leve](#ajustes-temas-skins-e-modo-leve)
5. [Assistente de IA (opcional)](#assistente-de-ia-opcional)
6. [Como baixar e usar](#como-baixar-e-usar)
7. [Atualizações](#atualizações)
8. [Segurança e privacidade](#segurança-e-privacidade)
9. [Estado atual e compatibilidade](#estado-atual-e-compatibilidade)
10. [Para quem quer compilar](#para-quem-quer-compilar)
11. [Licença](#licença) · [Créditos](#créditos)

## O que é

O AfsBench junta num lugar só o que normalmente pede vários programas: **ver o que o seu PC tem e como ele está**,
**testar se ele aguenta carga pesada** sem esquentar demais, **medir o desempenho com notas**, **acompanhar o FPS dos
jogos** com um overlay bonito, **organizar a biblioteca de jogos** e **deixar o Windows mais leve** na hora de jogar ou
fazer live. Opcionalmente, ele traz um **assistente de IA** que explica os resultados em português simples.

Foi pensado para quem **não é técnico**: textos em português claro, avisos antes de qualquer coisa que mude o Windows,
as mudanças no Windows **se desfazem sozinhas** ao desligar, e **proteção de temperatura ligada de fábrica**.

## A história do projeto

O AfsBench foi feito **inspirado no [SupportWard](https://github.com/opswesley/SupportWard)**, a minha ferramenta de suporte feita por
[@opswesley](https://github.com/opswesley), com a ideia de ser o oposto dela: um programa para **usar em lives**, testar componentes, rodar
benchmarks e testar a estabilidade do PC.

Tudo começou localmente, sem nenhum registro de git, **em PowerShell (`.ps1`)**. Algumas coisas não tinham
compatibilidade desse jeito, e algumas partes foram sendo convertidas até o modelo atual.

Depois o **Claude (Anthropic) reescreveu o programa para transformá-lo num `.exe`** (C#, .NET e Avalonia) e seguiu
ajudando nas implementações, correções de bugs e validação de QA. Por isso o histórico deste repositório não mostra o
começo: o primeiro commit é de **13/11/2026**, quando o programa já estava sendo reescrito.

Era um software **para uso próprio nas lives**. Os viewers começaram a pedir acesso e, depois de alguns dias e semanas,
veio a decisão de publicar, já com várias melhorias: **IA no projeto**, novos overlays, mais compatibilidade em diversas
funções, novos temas e cores, avaliações com IA e diagnósticos. O programa tem um overlay que mede o **FPS em tempo
real**, com vários temas personalizados (bonitos, na opinião de [@opswesley](https://github.com/opswesley)).

**Sobre atualizações:** não há uma frequência definida. Elas dependem do uso das pessoas e dos problemas relatados.

> **O nome "SupportWard" pode mudar em breve.** Quando mudar, será avisado aqui.

## Comunidade e suporte

Para relatar qualquer problema, sugerir algo ou só entrar na comunidade, o Discord é:

[![Discord](https://img.shields.io/badge/Discord-entrar%20na%20comunidade-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/K3wMa8Dqsg)

Também dá para abrir uma [Issue](https://github.com/opswesley/Afsbench/issues) aqui no GitHub.

## Destaques

- **Hardware completo ao vivo:** processador, memória (slot a slot), placa de vídeo, placa-mãe, monitores, discos e sistema, com avisos de saúde.
- **Testes de estresse com proteção:** o teste **para sozinho** quando a CPU ou a placa chega no limite de calor.
- **Benchmarks com notas** e comparação de duas situações do PC (antes e depois de trocar uma peça).
- **FPS de qualquer jogo, sem injetar nada** no jogo, com **81 modelos de overlay**.
- **Histórico de partidas com análise:** diz **o que limitou** o seu jogo (processador, placa, memória, temperatura, travadas), com números.
- **Biblioteca de jogos** (Steam, Epic, GOG, EA, Ubisoft, Battle.net, Riot...) com capas, perfil por jogo e botão JOGAR.
- **Modo RAM e Modo jogo:** liberam o PC para o jogo e **desfazem as mudanças do Windows ao desligar** (no Modo RAM, os programas fechados não reabrem sozinhos).
- **Temas, skins e modo leve:** 12 ambientes de cor + um personalizado, 5 skins, claro/escuro, e um modo para PC fraco.
- **Assistente de IA opcional (BYOK):** chat, "Explicar com IA", análise de partidas e da memória, e análise dentro dos relatórios. Só funciona se **você** ligar e colocar a sua chave.
- **Relatórios em HTML** (abrem no PC e no celular).

## Tour pelas telas

### Início

A visão geral: **processador** (temperatura, uso, clock, consumo e gráfico dos últimos 60 s), **memória** (cada pente
no seu slot, velocidade em uso e se está abaixo do que o pente aceita), **placa de vídeo**, **placa-mãe** (desenho com
os componentes e o que está conectado), **monitores** (resolução, taxa de atualização e aviso se dá para subir),
**discos** (espaço de cada unidade) e **sistema** (Windows, BIOS, TPM, driver, plano de energia, sensores). No topo, um
resumo de saúde ("Vale dar uma olhada") que explica o que merece atenção. Em "Conectado agora", a contagem de **USB**
mostra só o que **você** ligou (a velocidade em que cada aparelho funciona de verdade); as peças de dentro do PC que usam
a USB da placa (luzes RGB, Bluetooth, tela do water cooler) ficam na linha **"Internos da placa"**, com os nomes ao passar o mouse.

### Hardware

Três abas: **Peças** (ficha de cada componente), **Sensores** (todos os sensores lidos) e **Placa de vídeo** (dados de
fábrica, conexão PCIe, VRAM e **perfis de energia** para placas NVIDIA, sempre dentro do que o driver aceita e sem
mexer em voltagem). Em notebooks aparece também a **Bateria** (desgaste, ciclos, carga e **tempo estimado**, que o
programa calcula pelo consumo quando o Windows não informa). Em placa de vídeo **integrada** (Intel HD/UHD) aparece o uso.

| | |
|---|---|
| <img src="docs/imagens/hardware-placa-de-video.png" alt="Placa de vídeo e perfis de energia"> | <img src="docs/imagens/hardware-sensores.png" alt="Sensores"> |
| **Placa de vídeo** com os perfis de energia (print real) | **Sensores** |

### Testes

- **Estresse ao vivo:** testes de processador, placa de vídeo ou PC inteiro, em durações **rápido, padrão, longo e extremo**, com gráficos de temperatura, uso, clock, consumo e FPS da cena. A **proteção de temperatura** para o teste sozinha no limite (os limites de temperatura aparecem na tela) e dá para proteger a placa de vídeo de vez.
- **Teste completo da memória RAM:** grava e confere padrões na RAM livre para achar erro.

<img src="docs/imagens/testes-memoria-ram.png" alt="Teste de memória RAM" width="760">

### Benchmarks

Notas de **processador** (vários núcleos, um núcleo, jogo), **memória RAM** (banda e latência), **placa de vídeo** (cena de
jogo e ray tracing) e **disco** (leitura/escrita e carregamento de jogo), além de **testes em jogos** (FPS médio e 1% mais
baixo). Na aba **Resultados** você guarda a "situação de agora" com um nome (ex.: "com HD", "memória a 2400"), troca uma
peça, testa de novo e **compara lado a lado**, vendo o que melhorou ou piorou. Tudo fica só no seu PC; dá para **importar** arquivos de resultado.

| | |
|---|---|
| <img src="docs/imagens/benchmarks-benchmarks.png" alt="Benchmarks"> | <img src="docs/imagens/benchmarks-resultados.png" alt="Comparação de resultados"> |
| **Benchmarks** de cada peça | **Resultados**: comparação antes e depois |

### Jogos

A área mais completa do programa, com seis abas:

- **Agora:** o jogo que está rodando, com **FPS, médio, mínimo, máximo, 1% mais baixo**, thread mais usada, uso da placa e temperaturas, botão **Gravar** (ou a tecla Insert dentro do jogo) e aviso do que está limitando ("o processador está segurando o FPS"). Você anota a configuração gráfica usada, escolhe o modelo de overlay e mede **quanto o próprio overlay custa de FPS**.
- **Overlay:** escolha entre os [81 modelos](#overlay-81-modelos), posição na tela, cores e o que mostrar.
- **Histórico:** **gravações** (trechos que você mediu) e **partidas** (resumo automático quando o jogo fecha), com duração, resolução, FPS e **gargalo**. Cada partida tem a **"Análise do AfsBench"**: regras que olham processador, placa, VRAM, RAM, temperatura, travadas, limite de FPS e **comparam com as partidas anteriores**, apontando programas pesados que estavam abertos.
- **Biblioteca:** acha sozinho os jogos de **Steam, Epic, GOG, EA, Ubisoft Connect, Battle.net, Riot, Minecraft** e das **suas pastas**, e deixa **adicionar à mão** (arraste o `.exe`). Cada jogo tem **capa** (da loja Steam; opcionalmente SteamGridDB), nome editável, **perfil** (prioridade do processo, plano de energia de alto desempenho, resolução e modo de janela, argumentos de inicialização e programas auxiliares que abrem e fecham com o jogo), e dá para **ocultar** o que não é jogo.
- **FPS esperado:** uma estimativa de quanto o **seu** PC roda cada jogo de um catálogo grande, calibrada pelos requisitos reais dos jogos.
- **Modo RAM:** veja abaixo.

| | |
|---|---|
| <img src="docs/imagens/jogos-agora.png" alt="Jogos, aba Agora"> | <img src="docs/imagens/jogos-historico.png" alt="Histórico de partidas com análise"> |
| **Agora**: FPS e diagnóstico ao vivo | **Histórico** com a análise de cada partida |
| <img src="docs/imagens/jogos-biblioteca.png" alt="Biblioteca de jogos com capas"> | <img src="docs/imagens/jogos-fps-esperado.png" alt="FPS esperado"> |
| **Biblioteca** com as capas dos jogos | **FPS esperado** por jogo |

#### Modo RAM

Fecha os programas pesados, o Explorer e serviços do Windows que não fazem falta, para o PC rodar **só o jogo**. Ao
desligar, o Explorer e os serviços **voltam sozinhos**; os programas fechados **não reabrem sozinhos** (você abre cada um quando quiser). Antes de ligar, a **Prévia** mostra exatamente o que vai fechar, o que vai parar e o que fica aberto, **sem
fazer nada**. Fecha lojas, launchers e o Discord (e o anticheat de outro jogo, como o Vanguard). Nunca mexe na sua live e no áudio dela, em
driver e sensores, em acesso remoto, nem no Windows; você ainda pode marcar programas para **"Deixar aberto"**. Se o Explorer travar, há um botão para recarregá-lo.
Ao ligar e desligar, uma **barra de carregamento** mostra a etapa de agora ("Fechando programas (3 de 8)...").
Em **"Ver tudo, item por item"** a análise lista cada programa com a **memória que usa**, os serviços que param e o que fica
aberto. Ao ligar, o modo também libera a memória em espera e mostra **quanta RAM ficou livre** (de tanto para tanto). Se algum
serviço **não voltar sozinho** ao desligar, um **aviso em vermelho** cita cada um e diz que só volta reiniciando o PC.
Com a IA ligada, ela revisa a lista e **sugere** programas para manter abertos (você confirma com um clique).

<img src="docs/imagens/jogos-modo-ram.png" alt="Modo RAM" width="860">

### Overlay (81 modelos)

O overlay mostra FPS, tempos, temperaturas, uso e clock **por cima do jogo, sem injetar nada nele** (a captura usa eventos do
Windows). Há **81 modelos**, do minimalista ao completo: painéis grandes, faixas, vidro, velocímetros, estilos
**GeForce, Ryzen e Radeon**, terminal verde, tabelas de desempenho, analisador de tempo de quadro, linha do tempo,
placar de FPS, "mesa de benchmark" e o **modelo Personalizado**, onde **você escolhe o que aparece**. Dá para trocar de
modelo na hora, mudar posição e cor, ligar e desligar com uma tecla e medir o custo do próprio overlay.

<img src="docs/imagens/overlays-1.png" alt="Galeria de modelos de overlay, parte 1" width="900">
<img src="docs/imagens/overlays-2.png" alt="Galeria de modelos de overlay, parte 2" width="900">

<img src="docs/imagens/jogos-overlay.png" alt="Aba Overlay" width="860">

### Ferramentas

| Aba | O que faz |
|---|---|
| **Otimização** | **Modo jogo** (ajustes do Windows que se desfazem ao desligar: plano de energia Alto desempenho, Modo de Jogo do Windows, gravação em segundo plano do Xbox, otimização para jogos em janela, aceleração do mouse), **"Fechar ao ligar"** (lista de programas sugeridos, com o quanto de memória cada um usa), **agendamento de GPU por hardware (HAGS)**, **programas que abrem com o Windows** e botão **"Liberar agora"** para a memória em espera (com análise da IA, se ligada). |
| **Rede** | **DNS** (testa todos e usa o mais rápido, com volta garantida) e **teste de velocidade**. |
| **Programas** | Instala e atualiza **cerca de 70 programas** pelo winget numa lista organizada (jogos e lojas, navegadores, conversa, live e vídeo, arquivos, dev, ferramentas de PC), com busca livre no winget e "atualizar todos". |
| **Drivers** | Mostra o driver de vídeo instalado e se há versão nova disponível. |
| **Overclock na BIOS** | Guia passo a passo, em português, para quem quer mexer na BIOS com segurança. |

| | |
|---|---|
| <img src="docs/imagens/ferramentas-otimizacao.png" alt="Otimização e modo jogo"> | <img src="docs/imagens/ferramentas-programas.png" alt="Programas"> |
| **Otimização**: modo jogo, "fechar ao ligar", HAGS e memória | **Programas**: instalar e atualizar pelo winget |
| <img src="docs/imagens/ferramentas-rede.png" alt="Rede"> | <img src="docs/imagens/ferramentas-drivers.png" alt="Drivers"> |
| **Rede**: DNS e velocidade | **Drivers** |

### Relatórios

Gera um **relatório em HTML** completo (hardware, resultados, histórico de jogos e análises) que abre no navegador e também
no celular, e relatórios de jogos. Fica salvo em `Documentos\AfsBench\Relatórios\<nome>-<data>\` e a pasta abre sozinha.
Com a IA ligada, cada jogo ganha uma análise automática dentro do relatório.

### Ajustes: temas, skins e modo leve

Em **Ajustes** você deixa o programa com a sua cara:

- **Modo:** claro, escuro ou seguir o Windows.
- **Ambientes de cor (12 + personalizado):** Noite azul, Grafite e cobre, Vidro, Papel e tinta, Cor por peça, Areia do deserto, Floresta, Rosa neon, Oceano profundo, Vinho e ouro, Preto puro e Ultravioleta, cada um em claro e escuro, mais o **Personalizado**, com as **suas cores**.
- **Skins (5):** Padrão, Reto, Macio, Contorno e **Vidro** (janela translúcida, só no Windows 11).
- **Modo leve (PC fraco):** uma chave só desliga brilho, desfoque, sombras e animações das telas e do overlay, na hora.
- Os Ajustes têm **5 abas**: **Aparência** (modo, ambiente, cores, skin e Modo leve), **IA** (provedor, chave, conexão e limite de uso), **Testes** (proteção de temperatura, componentes protegidos e intervalo dos sensores), **Teclas** (atalhos de gravar, overlay e zerar estatísticas) e **Geral** (atualizações, com **"O que muda na versão nova"** direto no app, e avisos de pendrive e HD externo).

O ambiente **Vidro** deixa a janela transparente, mostrando o fundo da sua área de trabalho (é o do print no topo desta página).

<div align="center">
<img src="docs/imagens/ajustes-temas.png" alt="Escolha de ambientes nos Ajustes" width="340">
<img src="docs/imagens/ajustes-vidro.png" alt="Skin Vidro" width="420">
</div>

<img src="docs/imagens/temas.png" alt="Alguns dos ambientes de cor do AfsBench" width="900">

## Assistente de IA (opcional)

O AfsBench funciona **100% sem IA**. Se quiser, nos **Ajustes** você liga o **Assistente de IA (experimental)** e cola
**a sua própria chave** de um provedor (a chave fica salva só no seu PC, protegida pelo Windows). **Sem chave, nada disso
aparece e nada é enviado.**

### O botão da IA

Com a IA ligada, aparece um **balãozinho redondo** no canto da tela (dá para arrastar para onde quiser). Clicando nele
abre a conversa: **"Oi! Eu sou o AfsBench, um assistente de IA. Qual é a sua dúvida? Pode me perguntar."**

<div align="center">
<img src="docs/imagens/assistente-ia.png" alt="Janela do assistente de IA do AfsBench" width="380">
</div>

**O que dá para perguntar (exemplos):**

| Sobre o seu PC | Sobre jogos | Pedindo para fazer (com confirmação) |
|---|---|---|
| "Meu PC está esquentando?" | "Por que meu FPS caiu?" | "Deixa o programa no tema escuro" |
| "O que está limitando meu PC?" | "Meu PC roda o jogo X?" | "Muda o overlay de lugar e de cor" |
| "Faz um diagnóstico completo" | "Como foi minha última partida?" | "Grava o FPS" |
| "Minha memória está cheia, o que fecho?" | "O que devo baixar nos gráficos?" | "Testa minha internet e o DNS" |
| "Vale a pena trocar alguma peça?" | "Quando sai o GTA VI para PC?" | "Verifica o driver da placa de vídeo" |

Para responder, vai só o **resumo do que o programa mediu** (peças, sensores, última partida, benchmarks e a conversa).
Não vão número de série, nome de usuário nem caminhos de pastas. A IA pode errar.

**O que a IA faz quando ligada:**

- **Chat flutuante** (um balãozinho que você arrasta pela tela): pergunta qualquer coisa sobre o seu PC e o programa. Ela responde só o que foi perguntado, em português simples.
- **Faz ações por você, sempre com confirmação:** trocar o tema (claro, escuro ou igual ao Windows), mudar posição e cor do overlay, gravar, rodar um teste, liberar a memória, desligar o modo jogo, mexer em DNS, instalar programas de uma lista fechada e analisar a memória. Ações que mudam o PC pedem uma **segunda confirmação** ("Tem certeza mesmo?").
- **"Explicar com IA"** nos resultados de testes, benchmarks e partidas.
- **Análise da memória** no Modo RAM e em "Liberar agora": ela diz o que pode fechar e **sugere** o que manter aberto. Ela **nunca fecha nada sozinha**.
- **Análise automática de cada jogo dentro do relatório**.
- **Conhecimento embutido** sobre o programa e sobre assuntos como portes de jogos.

**Provedores compatíveis e onde pegar a chave:**

| Provedor | Custo | Onde pegar a chave |
|---|---|---|
| **Google Gemini** (recomendado) | plano grátis com limite; em algumas contas o Google não libera o grátis e pede faturamento (aí use outro provedor) | https://aistudio.google.com/apikey |
| **Groq** | plano grátis com limite | https://console.groq.com/keys |
| **NVIDIA** (build.nvidia.com) | créditos grátis para testar | https://build.nvidia.com (entre, escolha um modelo e clique em "Get API Key") |
| **OpenRouter** | pago por uso (alguns modelos grátis) | https://openrouter.ai/keys |
| **Ollama** | grátis, roda no seu PC, sem chave | https://ollama.com (instale e baixe um modelo) |

**Como colocar:** Ajustes > IA, escolha o provedor e cole a chave. O programa confere a conexão sozinho e acende uma **bolinha verde "Conectado"**.

**Limite de uso:** os planos grátis têm limite por dia. Em Ajustes uma **barrinha** mostra quanto do limite do dia já foi usado e **fica vermelha nos últimos 10%**, com aviso. O Groq informa o limite sozinho; nos outros, você pode informar o limite do seu plano em "Avançado". Se o limite acabar, ele diz em quanto tempo tentar de novo, quando o provedor informa, e sugere trocar de provedor.

> **Privacidade:** ao usar IA, os dados enviados (como o resumo de uma partida ou a lista de programas abertos) vão para o
> provedor que **você** escolheu, sob as regras dele. Com o Ollama, tudo fica no seu PC.

**Capas de console (opcional):** para achar capas de jogos de console no PC, coloque uma chave grátis do SteamGridDB em
Jogos > Biblioteca > Pastas de jogos e capas (https://www.steamgriddb.com/profile/preferences/api).

## Como baixar e usar

1. Vá em **[Releases](https://github.com/opswesley/Afsbench/releases)** e baixe o `.zip` da versão mais nova.
2. **Extraia a pasta inteira** (não abra o `AfsBench.exe` de dentro do zip).
3. Abra o `AfsBench.exe`. **Não precisa instalar o .NET.** O programa pede permissão de administrador, porque os sensores e a captura de FPS exigem.

Requisitos: **Windows 10 ou 11 de 64 bits**. A skin "Vidro" só funciona no Windows 11.

**Temperatura do processador:** precisa do driver **PawnIO**. Se não estiver no PC, o AfsBench oferece instalar (pelo
`winget` ou pelo site oficial, https://pawnio.eu) e só continua se você aceitar.

**Aviso do Windows (SmartScreen) e antivírus:** o programa não tem assinatura digital paga, então o Windows pode mostrar
"editor desconhecido". Alguns antivírus também estranham programas que leem sensores e capturam FPS.

## Atualizações

Em **Ajustes > Geral > Atualizações**, o botão **Verificar atualização** consulta a página de Releases do GitHub e, se houver
versão nova, mostra **o que muda** e o botão **Baixar e atualizar**: o programa fecha, troca a própria pasta (guardando uma
cópia, que volta se algo falhar) e abre de novo. Além do botão, o programa **atualiza sozinho ao abrir** (chave em
Ajustes > Geral, ligada de fábrica), mas só com ele parado: sem jogo, teste, benchmark, overlay ou Modo RAM. Se uma troca
voltar atrás, ele não tenta a mesma versão de novo sozinho. Quem está numa versão anterior à 0.0.5 ainda precisa atualizar uma vez
(na 0.0.4.2, clicando em "Baixar e atualizar"; antes disso, trocando a pasta à mão). Dali em diante é automático. Seus dados (histórico, resultados, configurações) ficam em `%LocalAppData%\AfsBench` e em
`Documentos\AfsBench`, então não se perdem.

## Segurança e privacidade

- O AfsBench **não injeta nada dentro dos jogos**.
- Recursos que mudam o Windows (Modo RAM, Modo jogo, DNS, drivers) **avisam antes** e **desfazem as mudanças ao desligar** (programas fechados pelo Modo RAM não reabrem sozinhos). Os testes de estresse colocam o PC em carga máxima: a proteção de temperatura vem ligada, e desligá-la é por sua conta e risco.
- O programa só usa a internet para: baixar capas (loja Steam e, se você colocar a chave, SteamGridDB, enviando só o nome do jogo), teste de velocidade (Cloudflare), instalação opcional do PawnIO, consulta da versão do driver de vídeo (NVIDIA e AMD, na aba Drivers), capas da Microsoft Store, instalação de programas pelo `winget` (aba Programas), **atualização (GitHub: ao abrir o programa, se "Atualizar sozinho ao abrir" estiver ligado, e quando você clica em "Verificar atualização")** e a IA, **se você ligar**.
- Histórico e configurações ficam **só no seu computador**. A chave de IA fica guardada criptografada pelo Windows.

## Estado atual e compatibilidade

- **Windows 11:** onde o programa é desenvolvido e usado todo dia, e onde a estabilidade é a melhor.
- **Windows 10:** testado só de forma superficial (memória RAM e alguns recursos). Deve funcionar, mas pode ter detalhes.
- **Linux e macOS:** não suportados e nunca testados. Uma versão para Linux é uma ideia para o futuro.
- **Placa de vídeo:** os perfis de energia são só para placas **NVIDIA**.
- **IA:** compatível com Gemini, Groq, NVIDIA, OpenRouter e Ollama; é experimental e a qualidade da resposta depende do modelo.
- **A melhorar:** alguns modelos de overlay ainda precisam de ajuste, capas de jogos de console (ports) nem sempre são achadas e faltam mais testes em PCs diferentes. Se achar algo, abra uma [Issue](https://github.com/opswesley/Afsbench/issues).
- **Idioma:** por enquanto só **português do Brasil**. Uma versão em inglês está planejada.

## Para quem quer compilar

Precisa do .NET SDK 10 (versão em `global.json`) e Windows 10/11 de 64 bits.

```powershell
dotnet build AfsBench.sln
dotnet run --project src/AfsBench.App
dotnet test AfsBench.sln
```

Pasta portátil (sem precisar de .NET no PC de destino), gerada em `publish\AfsBench`:

```powershell
.\scripts\publicar.ps1
```

Organização do código:

- `src/AfsBench.Core`: regras e contas, sem nada do Windows (análise de jogos, IA, relatórios, catálogo de FPS).
- `src/AfsBench.Windows`: tudo que fala com o Windows (sensores, WMI, registro, DirectX, ETW).
- `src/AfsBench.App`: as telas (Avalonia 12, C#).
- `tests/`: testes de cada projeto.
- `docs/`: [**o que mudou**](CHANGELOG.md), [**relatório de QA**](docs/QA.md), [plano de ação](docs/notas/2026-11-27-plano-de-acao.md), notas sobre sensores e os desenhos das telas.

## Licença

**Todos os direitos reservados.** O AfsBench é de uso **gratuito, pessoal e não comercial**. Não é permitido redistribuir,
vender, modificar ou incluir em outro produto sem autorização por escrito. O texto completo está em
[LICENCA.md](LICENCA.md). O código está visível para consulta, mas **não é software livre**.

Os componentes de terceiros mantêm as licenças deles, listadas em [TERCEIROS.md](TERCEIROS.md) e na pasta [licencas](licencas).

## Créditos

- **Lucas ([@opswesley](https://github.com/opswesley))**: criação, ideias, direção, testes e as decisões do produto. Muitas funções vieram do uso diário e das necessidades dele.
- **Claude (Anthropic)**: programação em parceria durante todo o desenvolvimento.
- Bibliotecas: Avalonia, LibreHardwareMonitor, Vortice, TraceEvent, CommunityToolkit.Mvvm e outras, todas em [TERCEIROS.md](TERCEIROS.md).
- **PawnIO** (namazso): driver de leitura de sensores, instalado por escolha do usuário.
- Nomes de jogos, logos e capas pertencem aos seus donos e são baixados no PC de cada pessoa.

---

<div align="center">Feito por <a href="https://github.com/opswesley">opswesley</a> · Veja também o <a href="https://github.com/opswesley/SupportWard">SupportWard</a></div>
