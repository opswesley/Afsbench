<div align="center">

# AfsBench

**Monitor de hardware, testes de estresse, benchmarks, FPS e overlay para jogos, e ajustes do Windows, tudo num programa só.**

![Plataforma](https://img.shields.io/badge/plataforma-Windows%2010%20%7C%2011-0a8fb8)
![Versão](https://img.shields.io/badge/vers%C3%A3o-0.9.0%20(beta)-3ed6ff)
![.NET](https://img.shields.io/badge/.NET-10-512bd4)
![Idioma](https://img.shields.io/badge/idioma-portugu%C3%AAs%20(BR)-green)
![Licença](https://img.shields.io/badge/licen%C3%A7a-uso%20pessoal%20e%20n%C3%A3o%20comercial-lightgrey)

<img src="docs/imagens/inicio-inicio.png" alt="Tela inicial do AfsBench" width="900">

</div>

> **Aviso:** o AfsBench está em **beta**. Foram mais de 3 meses de trabalho até aqui, mas ainda existem bugs para
> consertar e recursos para deixar mais estáveis. Veja [Estado atual](#estado-atual-e-compatibilidade).
> As imagens deste README usam dados de exemplo, mas as capas dos jogos são as reais que o programa baixa.

## Sumário

- [O que é](#o-que-é)
- [O que ele faz](#o-que-ele-faz)
- [Telas](#telas)
- [Como baixar e usar](#como-baixar-e-usar)
- [Atualizações](#atualizações)
- [Assistente de IA (opcional)](#assistente-de-ia-opcional)
- [Segurança e privacidade](#segurança-e-privacidade)
- [Estado atual e compatibilidade](#estado-atual-e-compatibilidade)
- [Para quem quer compilar](#para-quem-quer-compilar)
- [Licença](#licença)
- [Créditos](#créditos)

## O que é

O AfsBench junta num só lugar o que normalmente exige vários programas: ver o que o seu PC tem e como ele está
(temperaturas, clocks, uso), testar se ele aguenta carga pesada sem esquentar demais, medir o desempenho com
notas para comparar com ele mesmo, acompanhar o FPS dos seus jogos com overlay e ajudar a deixar o Windows mais
leve na hora de jogar ou fazer live.

Ele foi pensado para quem **não é técnico**: textos em português simples, avisos antes de qualquer coisa que
mude o Windows e proteção de temperatura ligada de fábrica.

## O que ele faz

### Hardware e monitoramento
- **Início:** processador, memória e placa de vídeo ao vivo, com avisos de saúde do PC.
- **Peças, Sensores e Placa de vídeo:** ficha de cada componente, todos os sensores e perfis de energia da placa NVIDIA (dentro do que o driver aceita, sem mexer em voltagem).
- **Bateria** (notebooks) e **pendrive/HD externo** com avisos.

### Testes e benchmarks
- **Testes de estresse** com **proteção de temperatura**: o teste para sozinho quando a CPU ou a placa chega no limite.
- **Teste completo da memória RAM.**
- **Benchmarks** de CPU, RAM, placa de vídeo e disco, com notas para comparar o PC com ele mesmo ao longo do tempo.
- **FPS esperado:** estimativa de quanto o seu PC roda cada jogo, calibrada com um catálogo de jogos.

### Jogos
- **FPS de qualquer jogo, sem injetar nada** no jogo (captura por eventos do Windows).
- **Overlay** com vários modelos, posição e cores à sua escolha.
- **Histórico de partidas** com análise do que limitou o desempenho (CPU, placa, memória, temperatura, travadas).
- **Biblioteca** que acha os jogos da Steam, Epic, GOG, EA, Ubisoft, Battle.net, Riot e das suas pastas, com capas, perfil por jogo (prioridade, plano de energia, programas auxiliares) e botão JOGAR.
- **Modo RAM:** fecha programas que pesam na memória enquanto você joga e **desfaz tudo ao desligar**.

### Ferramentas
- **Modo jogo** (ajustes do Windows que se desfazem sozinhos), **DNS**, **instalação de programas** por uma lista fechada, **drivers** e guia de **overclock na BIOS**.
- **Relatórios** em HTML (que abrem no celular também) com seus resultados, salvos em `Documentos\AfsBench\Relatórios`.

## Telas

| | |
|---|---|
| ![Biblioteca de jogos](docs/imagens/jogos-biblioteca.png) | ![Histórico de partidas](docs/imagens/jogos-historico.png) |
| **Biblioteca** com as capas dos jogos | **Histórico** de partidas e análise |
| ![Placa de vídeo](docs/imagens/hardware-placa-de-video.png) | ![Testes ao vivo](docs/imagens/testes-ao-vivo.png) |
| **Placa de vídeo** e perfis de energia | **Teste de estresse** ao vivo |
| ![Benchmarks](docs/imagens/benchmarks-resultados.png) | ![Overlay](docs/imagens/jogos-overlay.png) |
| **Resultados** dos benchmarks | **Overlay** de FPS |
| ![Modo RAM](docs/imagens/jogos-modo-ram.png) | ![Otimização](docs/imagens/ferramentas-otimizacao.png) |
| **Modo RAM** | **Otimização** do Windows |

## Como baixar e usar

1. Vá em **[Releases](https://github.com/opswesley/AfsBench/releases)** e baixe o `.zip` da versão mais nova.
2. **Extraia a pasta inteira** (não abra o `AfsBench.exe` de dentro do zip).
3. Abra o `AfsBench.exe`. **Não precisa instalar o .NET.** O programa pede permissão de administrador: os sensores e a captura de FPS exigem.

Requisitos: **Windows 10 ou 11 de 64 bits**. A skin "Vidro" (janela translúcida) só funciona no Windows 11.

**Temperatura do processador:** precisa do driver **PawnIO**. Se ele não estiver no PC, o AfsBench oferece instalar
(pelo `winget` ou pelo site oficial, https://pawnio.eu) e só continua se você aceitar.

**Aviso do Windows (SmartScreen) e antivírus:** o programa não tem assinatura digital paga, então o Windows pode
mostrar "editor desconhecido". Alguns antivírus também estranham programas que leem sensores e capturam FPS. O
código está aberto para leitura aqui no GitHub.

## Atualizações

Em **Ajustes > Geral > Atualizações** existe o botão **Verificar atualização**. Ele consulta esta página de
Releases e, se houver versão nova, mostra o botão para abrir a página dela. **Nada é baixado nem instalado
sozinho**: baixe a pasta nova e troque pela antiga. Seus dados (histórico, resultados, configurações) ficam em
`%LocalAppData%\AfsBench` e em `Documentos\AfsBench`, então não se perdem ao trocar a pasta.

## Assistente de IA (opcional)

O AfsBench funciona **100% sem IA**. Se quiser, nos **Ajustes** você liga o "Assistente de IA (experimental)" e
cola **a sua própria chave** de um dos provedores abaixo (a chave fica salva só no seu PC, protegida pelo Windows).
Com a IA ligada aparecem: o chat (balãozinho no canto), o "Explicar com IA" nos resultados e partidas, a análise da
memória no Modo RAM e a análise automática dentro dos relatórios. **A IA só sugere; ela nunca muda nada sozinha**,
e qualquer ação pede a sua confirmação.

| Provedor | Custo | Onde pegar a chave |
|---|---|---|
| **Google Gemini** (recomendado) | tem plano grátis com limite | https://aistudio.google.com/apikey |
| **Groq** | tem plano grátis com limite | https://console.groq.com/keys |
| **NVIDIA** (build.nvidia.com) | créditos grátis para testar | https://build.nvidia.com (entre, escolha um modelo e clique em "Get API Key") |
| **OpenRouter** | pago por uso (alguns modelos grátis) | https://openrouter.ai/keys |
| **Ollama** | grátis, roda no seu PC, sem chave | https://ollama.com (instale e baixe um modelo) |

Como colocar: **Ajustes > Geral > Assistente de IA**, escolha o provedor, cole a chave e use **Testar conexão**.
Opcional: para achar capas de jogos de console no PC, dá para colocar uma chave grátis do SteamGridDB em
Jogos > Biblioteca > Pastas de jogos e capas (https://www.steamgriddb.com/profile/preferences/api).

> Ao usar IA, os dados enviados (como o resumo da partida ou a lista de programas abertos) vão para o provedor que
> **você** escolheu, sob as regras dele. Sem chave, nada é enviado.

## Segurança e privacidade

- O AfsBench **não injeta nada dentro dos jogos**.
- Recursos que mudam o Windows (Modo RAM, Modo jogo, DNS, drivers) **avisam antes** e **desfazem ao desligar**. Os testes de estresse colocam o PC em carga máxima; a proteção de temperatura vem ligada, e desligá-la é por sua conta e risco.
- O programa só usa a internet para: baixar capas (loja Steam e, se você colocar a chave, SteamGridDB: só o nome do jogo é enviado), teste de velocidade (Cloudflare), instalação opcional do PawnIO, **verificar atualização (GitHub, só quando você clica)** e a IA, **se você ligar**.
- Histórico e configurações ficam **só no seu computador**.

## Estado atual e compatibilidade

- **Windows 11:** é onde o programa é desenvolvido e usado todo dia, e onde a estabilidade é a melhor.
- **Windows 10:** testado só de forma superficial (memória RAM e alguns recursos). Deve funcionar, mas pode ter detalhes.
- **Linux e macOS:** não suportados e nunca testados. Uma versão para Linux é uma ideia para o futuro.
- **Placa de vídeo:** os perfis de energia são só para placas **NVIDIA**. Em placa AMD ou Intel essa parte não aparece.
- **IA:** compatível com Gemini, Groq, NVIDIA, OpenRouter e Ollama; o recurso é experimental e a qualidade da resposta depende do modelo.
- **Bugs conhecidos / a fazer:** alguns modelos de overlay ainda precisam de ajuste, capas de jogos de console (ports) nem sempre são achadas, e faltam mais testes em PCs diferentes. Se achar algo, abra uma [Issue](https://github.com/opswesley/AfsBench/issues).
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

- `src/AfsBench.Core`: regras e contas, sem nada do Windows.
- `src/AfsBench.Windows`: tudo que fala com o Windows (sensores, WMI, registro, DirectX, ETW).
- `src/AfsBench.App`: as telas (Avalonia 12, C#).
- `tests/`: testes de cada projeto.
- `docs/`: [plano de ação](docs/notas/2026-11-27-plano-de-acao.md), notas sobre sensores, [referência do ResetExplode](docs/referencia/resetexplode.md) e os desenhos das telas.

## Licença

**Todos os direitos reservados.** O AfsBench é de uso **gratuito, pessoal e não comercial**. Não é permitido
redistribuir, vender, modificar ou incluir em outro produto sem autorização por escrito. O texto completo está em
[LICENCA.md](LICENCA.md). O código está visível para consulta, mas **não é software livre**.

Os componentes de terceiros mantêm as licenças deles, listadas em [TERCEIROS.md](TERCEIROS.md) e na pasta [licencas](licencas).

## Créditos

- **Lucas ([@opswesley](https://github.com/opswesley))**: criação, ideias, direção, testes e as decisões do produto. Muitas das funções vieram do uso diário e das necessidades dele.
- **Claude (Anthropic)**: programação em parceria durante todo o desenvolvimento.
- **ResetExplode** (Gustavo, licença MIT): referência e trechos adaptados, com crédito nos arquivos e em [TERCEIROS.md](TERCEIROS.md).
- Bibliotecas: Avalonia, LibreHardwareMonitor, Vortice, TraceEvent, CommunityToolkit.Mvvm e outras, todas em [TERCEIROS.md](TERCEIROS.md).
- **PawnIO** (namazso): driver para leitura de sensores, instalado por escolha do usuário.
- Nomes de jogos, logos e capas pertencem aos seus donos e são baixados no PC de cada pessoa.

---

<div align="center">Feito por <a href="https://github.com/opswesley">opswesley</a> · Parte do portfólio, junto com o <a href="https://github.com/opswesley/SupportWard">SupportWard</a></div>
