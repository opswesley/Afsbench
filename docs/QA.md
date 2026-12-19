# Relatório de QA do AfsBench

**Data:** 19/12/2026 · **Versão:** 0.0.2 beta · **Método:** revisão de código por leitura, feita por três agentes (um para cada projeto: Core, Windows e App), com conferência dos achados mais graves diretamente no código pelo Claude. Depois, os problemas confirmados foram corrigidos e cobertos por testes.

> **Limites desta revisão.** Ninguém compilou nem rodou o programa durante a leitura: os achados vêm do código, não de uso real. Os itens marcados como corrigidos foram conferidos no código antes de mexer, e a suíte de testes foi rodada depois (**1884 testes, 0 falhas**). Os demais itens são relatos dos agentes que **ainda não foram verificados um a um**; tratam-se como pistas, não como fatos. Não foram auditados a fundo: `GpuBurn`/`GpuScene`/`GpuRaytrace` (~1.900 linhas), os view models de Jogos, Benchmarks, Otimização, Rede, Drivers, Hardware e Sensores, e os 81 estilos de overlay. Também não foi feito teste manual com a interface aberta.

## Resumo

- **Nenhum problema grave de segurança na IA:** a lista de ações é fechada, toda ação que muda o PC tem duas confirmações, nada liga o Modo jogo nem o Modo RAM, a chave fica protegida pelo Windows e não aparece em log, e sem chave nada vai para a internet.
- **Corrigido nesta rodada (9 itens):**
  1. Instalador `winget` rodava como administrador o atalho de `%LocalAppData%` (que qualquer programa comum pode trocar). Agora usa só o `winget` da pasta protegida do Windows.
  2. FPS médio errado em transmissões longas (estouro de número inteiro depois de ~2,1 milhões de quadros).
  3. O botão "Instalar 7-Zip" do assistente de IA nunca aparecia (o id tem número).
  4. Argumentos extras do jogo aceitavam quebra de linha no fim.
  5. Relatório HTML: título e anotação eram inseridos sem escapar (injeção de HTML).
  6. DNS: ao "Voltar ao original", os endereços do arquivo de backup agora são validados antes de chegar ao `netsh`.
  7. Lista de aplicativos em segundo plano podia falhar inteira se um programa fechasse durante a leitura.
  8. Uma falha em quem escuta teclas podia derrubar o programa pela janela nativa.
  9. Bônus: os prints e dados de exemplo dos testes agora usam o Ryzen 7 5700X.
- **Corrigido na segunda rodada:** com a IA desligada nada é enviado e os cartões antigos do chat apagam; as ações do chat que falham agora avisam a pessoa; o valor original do reinício automático do Explorer é anotado em disco antes de ser mudado.
- **Testes novos:** `QaRegressionTests` (ids das ações da IA, confirmação das ações que mudam o PC, argumento extra, FPS em 3 milhões de quadros) e `UpdateCheckerTests` (botão de atualização).
- **Corrigido na terceira rodada:** os demais achados reais das três camadas (arquivos adulterados, redirecionamentos, DNS recusado, permissões da pasta de instaladores, sessão de captura, chave do SteamGridDB protegida, gravações e mensagens de erro, numeração dos overlays de 1 a 81). Testes: **1914, 0 falhas**.
- **Ficou de fora de propósito:**
  - Decisões de produto: a IA enviar dados ao atualizar a prévia do Modo RAM e ao gerar relatório; nomes de ferramentas do autor nas listas de programas protegidos; limite de 85 °C em CPU AMD; modelos de IA padrão.
  - Arriscado sem teste em outra máquina: ajustes em HKCU quando o administrador é outra conta; fixar a impressão digital do certificado do PawnIO.
  - Pouco valor: nomes de aba usados como identificador, leitura dobrada de pastas, detalhes de limpeza sem efeito visível.
- **Não validado em uso real:** as novas permissões da pasta de instaladores (só uma instalação de driver ou do PawnIO confirma) e o comportamento na tela das mudanças.

---

## AfsBench.Core (regras, IA, jogos, relatórios, testes de estresse)

Cerca de 14,5 mil linhas. Lidos por inteiro: Ai, Settings, Storage, Updates, Social, Reports, Sharing, Testing, Optimization, Network/Dns, GameTracker, acumulador de FPS, capas/biblioteca/lançamento, regras e planejador do Modo RAM e o motor de sensores. Só amostrados: Hardware, Overview, Benchmarks, Presentation, FpsEstimator e BottleneckAnalyzer.

### Achados principais

| # | Gravidade | Onde | Problema | Situação |
|---|---|---|---|---|
| 1 | Alta/média | `Games/FpsAccumulator.cs:178` | `frames * 1000` é conta de inteiro: estoura com mais de ~2,1 milhões de quadros (cerca de 4 h a 144 FPS, 2,5 h a 240 FPS). O FPS médio saía errado ou negativo em transmissões longas. | **Corrigido** (conta em `double`) e coberto por teste com 3 milhões de quadros. |
| 2 | Média | `Ai/AiPersona.cs:96` | O marcador de ação da IA não aceitava números no id; o botão "Instalar 7-Zip" nunca aparecia. | **Corrigido** e coberto por teste de todos os ids da lista. |
| 3 | Média | `Games/LaunchProfile.cs:68-72` | A validação do argumento extra do jogo aceitava uma quebra de linha no fim (`$` do .NET). | **Corrigido** (`\z`) e coberto por teste. |
| 4 | Média | `Reports/relatorio.html:562,659` | Título e anotação entravam no HTML sem escapar: possível injeção de HTML em relatório compartilhado. | **Corrigido** (`esc()`). O teste de sintaxe do relatório (`node --check`) passou. |
| 5 | Baixa/média | `Sharing/ResultBundle.cs:146-203` | `Clean` não limpa `RamHogs`, ordem de datas, métricas e números do inventário de um arquivo `.afsbench` feito à mão; nomes de processo vão sem corte para o prompt da IA. | Pendente |
| 6 | Baixa/média | `Games/GameStore.cs:43-49` | Uma sessão `.json` com `Game` ou `Fps` nulos carrega com campos nulos e pode dar `NullReferenceException` no histórico. | Pendente |
| 7 | Baixa/média | `Network/Dns.cs:107-109` | O teste de DNS conta como sucesso qualquer resposta com o mesmo ID, inclusive recusada (REFUSED/SERVFAIL). | Pendente |
| 8 | Baixa | `Games/StoreCovers.cs:507,516` | A lista de sites permitidos só vale para a primeira URL; redirecionamentos não são conferidos (o token não vaza). | Pendente |
| 9 | Baixa | `Settings/AppSettings.cs:120,206` | A chave do SteamGridDB fica em texto puro nas configurações (a da IA usa DPAPI). | Pendente |
| 10 | Baixa | `Updates/UpdateChecker.cs:51,54` | `GetString()` em campo que não é texto lança `InvalidOperationException` (só `JsonException` é tratada); tag `1.2` contra versão `1.2.0` compara como mais nova. | Pendente |

### Outros pontos por pasta

- **Ai:** `PostJsonAsync` diz que "nunca lança", mas só trata 4 tipos de exceção. O corte em 5000 caracteres pode quebrar um marcador de ação no fim. A regra de conhecimento (`gta|...|avx|...`) não usa limites de palavra e pode gastar contexto à toa. `PcAdvisor`: a RTX 3050 sempre aparece como "Marginal" (mas a de 8 GB é listada como suportada) e RTX 2050/4050 de notebook com 6 GB saem como "Ok". Com número de núcleos desconhecido (0) aparece "só 0 núcleos". Nomes de processos e da placa-mãe vão ao provedor de IA; a documentação diz "nada pessoal", mas nome de processo pode ser pessoal. Datas e texto "na voz do dono" estão fixos no conhecimento enviado ao modelo.
- **Games:** o `GameTracker` roda leituras de hardware/janela dentro do mesmo `lock` que o ETW usa para contar quadros (pode atrasar a contagem se a leitura demorar). `frames.Stopped +=` nunca é removido no `Dispose`. IDs de sessão são `data_exe` com precisão de segundo (duas sessões do mesmo exe no mesmo segundo se sobrescrevem). `DeleteAll` não trata `IOException`. O leitor de pastas lê dobrado cada subpasta (E/S ~2x). A lista de executáveis ignorados (`java*`, `python*`, `update*`, `install*`, `helper*`, `eac*`) pode descartar jogos reais; "origin" e "agent" na lista de não-jogos podem eliminar "Dragon Age: Origins". Comentário de `FpsDatabase` diz que "." é permitido no id, mas o código troca por "_". Programas auxiliares do perfil só têm a extensão `.exe` conferida. O link `steam://rungameid/(\d+)` usa `\d` (aceita dígitos Unicode) e `$`.
- **Reports:** "x" aparece quando a resolução é desconhecida; `File.WriteAllText` não é atômico.
- **Settings/Storage:** `SettingsStore.Save` não é seguro entre threads e usa o mesmo `.tmp`; `IgnoredGames` sem limite; `CustomTheme.IsHex` aceita quebra de linha no fim (o caminho normal limpa antes). `JsonFileStore.Save` deixa `.tmp` se a serialização falhar; `ResultBundle.Write` não usa a gravação atômica.
- **Testing:** o modo extremo da CPU compara um valor calculado uma vez no início com os blocos seguintes; se `Vector256.Sum` não for idêntico entre níveis do JIT, poderia acusar falsa instabilidade (a verificar). `Start/Stop` usam `List<Thread>` sem proteção. Em CPUs AMD (sem TjMax) o limite padrão é 85 °C, conservador. `TestRunner.IsRunning` sem `volatile`.
- **Hardware/Overview:** `PcHealth` usa a primeira GPU com data de driver; em notebook pode ser a integrada ou o driver básico da Microsoft (2006) e gerar "vale atualizar".
- **Optimization/RamMode:** `apps.Close(list)` sem `try/catch` e a lista só é gravada depois, então um erro no meio pode deixar apps fechados que não reabrem. ID de ajuste desconhecido no diário (de versão mais nova) é descartado e o diário é apagado, perdendo o valor original. Programa que ignora os 3 s de espera é encerrado à força (a interface avisa). As listas de regras citam ferramentas do próprio autor (Claude, Codex, ChatGPT, `.claude-mem`) e textos "conferidos no PC do Lucas": é questão de neutralidade do produto, não bug. `GpuProfiles` usa `Math.Clamp` que lança se o driver informar mínimo maior que máximo. Os arquivos `modo-ram.json` e `otimizacao.json` guardam caminhos de executáveis para reabrir, sem validação (reabrem sem elevar).
- **Network:** `Traceroute` só trata `PingException`.
- **Benchmarks:** `DiskBench` cria e apaga `bench.tmp` (risco só se alguém passar uma pasta compartilhada); retornos de `RandomAccess.Read/Write` ignorados.
- **Sensors:** `MonitoringEngine` é robusto; uma leitura travada do provedor não tem tempo limite (os testes têm o próprio limite de 4 s sem leitura).
- **Social:** sem problemas (links fixos, `IsAllowed` confere esquema, usuário e igualdade exata).
- **Sharing:** limite de 50 MB, limpeza na leitura, seriais e IDs removidos na exportação e na importação.

### Perguntas em aberto da auditoria

1. `Vector256.Sum` dá resultado idêntico entre níveis do JIT?
2. Quanto custam `hardware()`, `Describe`, `IsAlive` e `MemoryHogs` (decide a gravidade do `lock` do `GameTracker`)?
3. O estouro do acumulador de FPS também afeta o JSON salvo? (Agora corrigido na origem.)
4. O caso "raiz da biblioteca tratada como um jogo só" é real?
5. Onde fica `ICoverDownloader` e qual a lista de sites dele? `GameCovers.MsPosterUrl` pode devolver qualquer `https` do JSON do servidor.
6. Como o `IKeyProtector` protege a chave? (Resposta lida pela auditoria da camada Windows: DPAPI do usuário atual com entropia.)
7. Os modelos padrão de IA (`gemini-3.5-flash-lite`, `nvidia/nemotron-3.5-lightning-30b-a3b`, ...) existem e estão atuais?
8. Quais outros campos do `relatorio.html` chegam ao `innerHTML` sem `esc()`?

---

## AfsBench.Windows (sistema, sensores, ferramentas que mudam o Windows)

Leitura de todos os arquivos que mudam o estado do sistema, abrem processos ou usam ETW/nativo. Nada foi compilado nem executado na auditoria.

### Achados

| # | Gravidade | Onde | Problema | Correção sugerida |
|---|---|---|---|---|
| H1 | Alta | `Processes/WingetInstaller.cs:11-32` | Roda como administrador o atalho `winget.exe` de `%LOCALAPPDATA%\Microsoft\WindowsApps`, que qualquer processo comum pode trocar. Os outros caminhos (`Apps/Winget.cs`, `PawnIoInstaller`) já usam o `WingetLocator` (pasta protegida). | Usar `WingetLocator.Located`; teste garantindo que nenhum caminho fica em `%LOCALAPPDATA%`. **(corrigido nesta rodada)** |
| M1 | Média | `Security/ProtectedFolder.cs:250,267` | A pasta raiz `C:\ProgramData\AfsBench\instaladores` herda as permissões do ProgramData; um usuário comum poderia criá-la antes e trocar a pasta de execução entre a criação e o uso. A assinatura é conferida no arquivo travado, o que reduz o risco. | Criar a raiz com ACL só de administradores e recusar pasta existente com outro dono. |
| M2 | Média | `Network/DnsSwitcher.cs:141-155,183` | Ao restaurar o DNS, os valores do arquivo de backup (JSON editável) vão para o `netsh` sem validação. | Passar cada servidor pelos validadores `Ipv4`/`Ipv6` e descartar o backup se algo for inválido. **(corrigido nesta rodada)** |
| M3 | Média | `RamMode/ExplorerShell.cs:240-247`, `RamModeSession.cs:256-259` | O valor original de `AutoRestartShell` só é gravado no diário depois da mudança; uma queda de energia nesse intervalo deixa o Explorer sem reinício automático. | Gravar o diário com o valor original antes de escrever 0, e confirmar a recuperação na abertura. |
| M4 | Média | `Optimization/BackgroundApps.cs:36,41` | `MainWindowHandle` sem proteção: um processo que fecha durante a leitura derruba a listagem inteira. | `catch` por grupo (`InvalidOperationException`/`Win32Exception`) e continuar. **(corrigido nesta rodada)** |
| M5 | Média | `Games/RawKeyListener.cs:74` | Exceção de um assinante do evento de tecla atravessa a janela nativa e derruba o programa; retornos de `CreateWindowExW`/`RegisterRawInputDevices` não são conferidos. | `try/catch` ao redor do evento e checagem dos retornos. **(corrigido nesta rodada)** |
| M6 | Média | `Games/EtwFrameSource.cs:355,377,433-441` | Disputa entre `Listen()` e `Dispose()` pode deixar uma sessão ETW viva; contador de reinícios nunca zera; eventos estáticos nunca são removidos. | Um lock para iniciar/parar, zerar o contador após período saudável e remover os eventos no `Dispose`. |
| L1 | Baixa | `ProtectedFolder.cs:303-319` | Se o instalador de driver não devolver processo, a pasta é apagada em 5 s, talvez com a instalação ainda extraindo. | Não apagar nesse caso; a limpeza da próxima abertura resolve. |
| L2 | Baixa | `DriverUpdates.IsTrustedDownload` | Só a primeira URL é conferida; redirecionamentos não. A conferência da assinatura digital continua sendo a defesa real. | Desligar redirecionamento automático ou conferir o destino final. |
| L3 | Baixa | `Drivers/PawnIoInstaller.cs:151` | Abre o site do PawnIO a partir do processo administrador. | Abrir pelo `explorer.exe`, como já é feito em outros pontos. |
| L4 | Baixa | `BackgroundApps.cs:34,68`, `StartupPrograms.cs:134` | `StartsWith(windows)` sem separador final trata `C:\Windows.old` como pasta do Windows. | Usar o auxiliar de `RamProcesses.IsInsideWindows`. |
| L5 | Baixa | `RamMode/RamProcesses.cs:~48-85` | Não confere de novo a lista de protegidos antes de encerrar; depende só das regras do Core. | Conferência dupla nesta camada. |
| L6 | Baixa | `Processes/ExternalTool.cs:403-415` | Exceção no callback de saída pode travar o processo filho até o tempo limite. | `try/catch` no callback. |
| L7 | Baixa | `Games/GameLauncher.cs:141-152` | Marcador de plano de energia corrompido é apagado sem restaurar; `SwitchPlan` sem trava. | Manter/restaurar o plano padrão e usar lock. |
| L8 | Baixa | `GameLauncher.ApplyExeSettings` e tweaks de registro | Escrevem em HKCU; se o administrador for outra conta, é o registro dele, não o do jogador. | Tratar o "usuário interativo", como o resto do código faz. |
| L9 | Baixa | `SingleInstance.cs:120-127` | Corrida ao fechar a escuta de ativação. | Aguardar a thread antes de liberar os handles. |
| L10 | Baixa | `Devices/DeviceWatcher.cs:181-188` | Timer pode ser criado depois do `Dispose`. | Conferir o estado antes de criar. |
| L11 | Baixa | `PawnIoInstaller` | Confere o nome do assinante, não a impressão digital. | Fixar a impressão digital, se possível. |

### O que está sólido

- **Higiene de permissões:** restrição de DLLs nativas; navegadores, jogos e apps abrem sem herdar o administrador (`explorer.exe`, token do usuário, tarefa limitada).
- **Instaladores:** PawnIO e drivers NVIDIA/AMD vão para pasta de administrador, com arquivo travado, assinatura verificada (`WinVerifyTrust`, nome do assinante), lista de sites permitidos e só `https` e `.exe`; lixo é limpo na abertura seguinte.
- **Sem injeção de linha de comando onde a entrada varia:** `winget` valida o id; `netsh` recebe só números e IPs validados (exceto M2); `explorer.exe` e atalhos usam lista de argumentos.
- **Valores originais guardados antes de mudar e restaurados com exatidão:** HAGS (arquivo gravado antes do registro), tweaks de registro (inclui "ausente"), aceleração do mouse, plano de energia, DNS (restaura todos os adaptadores antes de apagar o backup), perfis de energia da GPU com marcador.
- **Serviços:** só os da lista permitida, só liga/desliga, sem mudar o tipo de inicialização (um reinício desfaz).
- **Processos:** comparação por nome + caminho + sessão, sem matar árvore de processos; apps só com janela são pedidos para fechar.
- **Recursos:** `ExternalTool` com tempo limite e encerramento; testes de GPU em processo filho que morre junto com o pai; handles fechados em `finally`.

### Perguntas em aberto da auditoria

1. Existe recuperação na abertura para `AutoRestartShell`, Explorer fechado e serviços parados (diário de recuperação)?
2. A pasta de dados (`AppPaths.Root`) fica em `%LocalAppData%`? Isso decide a gravidade de M2 e de arquivos como o diário do Modo RAM.
3. Qual versão do LibreHardwareMonitor vai no pacote? Versões antigas traziam o driver vulnerável WinRing0; conferir que nenhum binário dele está na saída.
4. A lista de protegidos do Modo RAM cobre antivírus, anticheat, VPN, acesso remoto, ferramentas de live e o shell do usuário?
5. Quem chama `HagsSetting.Set`/`NvmlTuner.Apply` trata `UnauthorizedAccessException` quando o programa não está elevado?
6. `GpuBurn`, `GpuScene` e `GpuRaytrace` (~1.900 linhas) não foram auditados a fundo.
7. `WingetInstaller` e `Winget.InstallAsync` parecem dois caminhos para a mesma instalação; se um for código morto, remover o vulnerável (H1).

---

## AfsBench.App (telas, assistente de IA, ajustes, biblioteca, Modo RAM, overlay, botão de atualização)

Lidos: `AssistantViewModel`, `AiSettingsViewModel`, `AiExplainState`, `ShellViewModel` (executor das ações da IA), `SettingsPanelViewModel`, `RamModeViewModel`, `LibraryViewModel`, `App.Services/ViewModels/Shutdown`, `CrashGuard`, `ScreenOperation`, catálogo e controlador do overlay e as telas de IA e ajustes. Não foram lidos linha a linha: Games, Benchmarks, Optimization, Network, Drivers, Hardware e Sensors (view models) nem os 81 estilos de overlay.

**Resumo:** nenhum achado de gravidade alta. O desenho de segurança da IA se sustenta: a lista de ações é fechada e toda ação que mexe no PC tem duas confirmações.

### Achados

| # | Gravidade | Onde | Problema | Correção sugerida |
|---|---|---|---|---|
| M1 | Média | `Core/Ai/AiPersona.cs:96` (corrigido nesta rodada) | A expressão que lê o marcador de ação da IA só aceita letras e `_`; o id `instalar_7zip` tem número, então o botão do 7-Zip nunca aparece. | Trocar por `[a-z0-9_]+` e testar que todo id de `AiActions.All` casa. |
| M2 | Média | `GameAiAnalysis.cs:86`, `AiExplainState.cs:30`, `ShellViewModel.cs:307-316`, `AssistantViewModel.cs:121-170` | A IA não fica totalmente "inerte" ao desligar: o serviço não confere `Enabled`; os botões "Explicar com IA" só somem ao sair da tela; cartões antigos do chat voltam a funcionar ao religar a IA. | `AiService.AskAsync` recusar quando desligada (exceto o teste de conexão); conferir `Enabled` em `Run`/`Execute`; limpar os cartões ao desligar. |
| M3 | Média | `ShellViewModel.cs:409-661`, `App.Services.cs:324`, `App.ViewModels.cs:462` | Tarefas disparadas sem `try/catch`: se falharem, o usuário nunca recebe resposta (o `CrashGuard` só registra depois). Não derruba o programa, mas falha em silêncio. | Envolver em `try/catch`, avisar no chat e registrar no log. |
| M4 | Média | `RamModeViewModel.cs:200`, `App.Services.cs:95-126` | Com a IA ligada, a lista de programas abertos e os dados de até 8 jogos saem sem um clique específico (ao atualizar a prévia e ao gerar relatório). Depois do tempo limite de 75 s, as requisições seguem sem cancelamento. | Aviso único de consentimento ou chave por recurso; passar o cancelamento adiante. |
| M5 | Média | `LibraryViewModel.cs:272-278` | A chave do SteamGridDB fica em texto puro nas configurações e é salva a cada tecla (disputa com outros salvamentos). | Salvar ao sair do campo e proteger com o mesmo mecanismo da chave da IA. |
| M6 | Média | `AiSettingsViewModel.cs:60-149` | Gravações sem tratamento de erro, salvamento a cada tecla e `TestedOk` que não zera ao apagar a chave ("conexão testada" pode continuar aparecendo). | Tratar exceções, adiar o salvamento e zerar `TestedOk`. |
| L1 | Baixa | `AiPersona.cs:69` | O cartão de confirmação do DNS e do teste não diz qual DNS/perfil será usado. | Mostrar o nome no cartão. |
| L2 | Baixa | `AssistantViewModel.Run` | Nada garante que toda ação que muda o PC tem texto de confirmação. | Teste sobre `AiActions.All`. |
| L3 | Baixa | ações sem confirmação | `analisar_memoria` e `verificar_driver_video` podem ser disparados várias vezes. | Travar enquanto roda. |
| L4 | Baixa | `ShellViewModel.cs:383` | Comentário desatualizado ("só abre telas"). | Atualizar o comentário. |
| L5 | Baixa | `ShellViewModel.cs:678-685` | A navegação da IA usa o título da aba em português; renomear quebra. | Usar ids. |
| L6 | Baixa | `OverlayCatalog.cs:76-77` | A numeração dos modelos pula o 65 e termina em 82, mas há 81 modelos. | Renumerar. |
| L7 | Baixa | `RamModeViewModel.cs:86,95,207` | Mensagem "Pronto" mesmo com erro; conselho antigo da IA fica visível após desligar a IA. | Ajustar mensagens e notificar `AiVisible`. |
| L8 | Baixa | vários | Inscrições sem cancelar, `CancellationTokenSource` sem descartar, `Process.Start` com texto em vez de lista de argumentos, erro engolido em `OpenUpdateUrl`. | Limpezas pontuais. |
| L9 | Baixa | `SettingsPanelViewModel.cs:445-446` | Comentário solto e indentação fora do padrão. | Arrumar. |
| L10 | Baixa | `AssistantViewModel.cs:85` | O histórico enviado à IA inclui mensagens locais; limitado a 6 mensagens de 600 caracteres. | Sem ação urgente. |

### O que está sólido

- **Lista de ações fechada e dupla confirmação:** só ids da lista valem (máx. 6, marcadores inventados são descartados); rótulos e ajuda vêm da lista, não do texto da IA. Nada consegue **ligar** o Modo jogo nem o Modo RAM; os cartões travam as linhas antes de executar.
- **Chave da IA:** DPAPI com entropia; vai em cabeçalho, nunca na URL; mensagens de erro fixas; nenhum log com a chave; campo mascarado; endereços dos provedores fixos (sem SSRF); Ollama só em `localhost`.
- **Sem chave, sem rede.** Os provedores na nuvem falham antes de qualquer requisição.
- **Atualização só ao clicar:** aceita apenas o endereço exato da API do repositório; a página precisa ser `https://github.com/opswesley/...`; abre pelo `explorer.exe` com lista de argumentos; limite de 10 s.
- **`CrashGuard` e `ScreenOperation`:** tratam as exceções não observadas e liberam o estado de ocupado.
- **Encerramento:** para testes, restaura Modo jogo, Modo RAM, perfil de GPU e plano de energia, libera overlay, teclas e sensores; na abertura seguinte desfaz o que ficou ligado após uma queda.
- **Temporizadores e eventos estáticos** são ligados ao anexar e soltos ao sair.
- **Regra do travessão:** nenhum travessão em texto de interface (só em comentários `///`).
- **Bindings** das telas de IA e Ajustes conferem com as propriedades.

### Perguntas em aberto

1. É intencional que só "IA ligada" autorize os envios automáticos (M4)?
2. O que `AiContext.Build`/`Extra` coloca no prompt (nome da máquina, caminhos, seriais)? Está no Core e não foi lido.
3. Os botões de IA de Jogos e Benchmarks conferem `Enabled` na hora do clique ou só pelo valor guardado?
4. "Cancelar" nos Ajustes deveria desfazer também as mudanças de IA (hoje elas valem na hora)?
5. `UpdateChecker` trata limite de requisições (403) e redirecionamentos? Hoje ambos viram "Não consegui verificar agora".
