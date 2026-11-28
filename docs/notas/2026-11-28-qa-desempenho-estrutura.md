# QA de desempenho e estrutura do AfsBench (28/11/2026)

Como foi feito:
- Dois agentes (Sonnet) leram o código, sem mudar nada:
  - um focou no desempenho em PC modesto (CPU antiga de 4 núcleos, 8 GB de RAM, HD, vídeo integrado), com o programa parado e rodando junto com um jogo;
  - o outro na organização do código e do projeto.
- Os pontos principais eu conferi no código. Os números marcados "est." são estimativas, não medições.
- Não repete o que já está na QA geral (`2026-11-27-qa-geral.md`).

## Parte 1: desempenho em PC modesto

### Altos (o que mais pesa)

1. **O overlay redesenha 30 vezes por segundo durante o jogo inteiro** (Overlay/GpuCard.cs:20, 101-110)
   - A ventoinha animada da placa de vídeo, que aparece em uns 11 modelos de overlay, faz a janela transparente do overlay ser desenhada de novo a cada 33 ms.
   - Nessas janelas há sombras e brilhos com desfoque, que são caros.
   - Num PC com vídeo integrado, o jogo e o overlay disputam a mesma placa.
   - Correção: animar a ventoinha a 5-10 quadros por segundo e criar um "modo leve" do overlay, sem sombras e sem animação, ligado sozinho em vídeo integrado.
2. **Brilho com desfoque nos números do overlay, recalculado a cada atualização**
   - Quase todos os modelos têm o efeito de sombra no texto ligado à cor de destaque. Exemplos: AnelView, ArcoView, BuildView, CarbonoView, GrandeView, MedioView, NaveView, VitrineView.
   - Também há sombras grandes no fundo.
   - Cada número que muda refaz o desfoque.
   - Correção: tirar o efeito dos números que mudam o tempo todo e usar contorno simples ou um brilho pronto.
3. **A aba Sensores trabalha a cada segundo, mesmo escondida** (SensorsViewModel.cs:109, 131, 266)
   - Ela reagrupa e compara de 150 a 400 leituras na linha da tela, com buscas lentas (cada leitura procura na lista inteira).
   - Com a aba aberta, refaz o tamanho de centenas de linhas por segundo, porque a lista não é virtualizada (não desenha só o que está visível).
   - Est.: alguns ms até mais de 10 ms por segundo numa CPU antiga.
   - Correção: pular esse trabalho quando a aba não está aberta, usar busca por dicionário e virtualizar a lista.
4. **Biblioteca desenha todas as capas de uma vez, cada uma com sombra desfocada** (LibraryView.axaml:122-127; o mesmo em EstimateView.axaml:229-234)
   - Com mais de 100 jogos, são mais de 100 sombras a cada rolagem ou passada do mouse.
   - É a tela parada mais pesada para vídeo integrado.
   - Correção: lista virtualizada e cartões sem sombra (ou uma sombra simples).
5. **Ao abrir um jogo, o programa varre todos os processos do PC a cada 1,5 s por até 3 minutos** (GameLauncher.cs:166, 218-240)
   - Para cada processo (centenas), ele pergunta qual é o arquivo .exe.
   - Isso acontece justo enquanto o jogo carrega, a hora em que o PC está mais ocupado.
   - Correção: procurar só pelo nome do .exe do jogo e aumentar o intervalo aos poucos.
6. **A aba Jogos lê todo o histórico do disco de 2 a 4 vezes ao abrir o programa, na linha da tela** (GamesViewModel.cs:~330-376, GameStore.cs:61-62)
   - Quanto mais você joga, mais demora. Num HD, a janela trava logo depois de abrir.
   - Cada partida vira uma linha na tela, sem limite.
   - Correção: ler uma vez só, fora da linha da tela, e mostrar as últimas 200 partidas com "ver mais".

### Médios

7. **Os sensores são lidos a cada 1 s sempre, mesmo com a janela minimizada e sem jogo** (App.axaml.cs:703, LhmSensorProvider.cs:42-69)
   - Correção: ler a cada 3-5 s quando a janela está minimizada e nada está rodando, e voltar a 1 s com a janela aberta, num jogo ou num teste.
8. **Histórico de 600 leituras completas guardado na memória sem ninguém usar** (MonitoringEngine.cs:12, 24, 93) **(conferido)**
   - Est.: cerca de 120 mil objetos e dezenas de MB de RAM à toa.
   - Correção: remover.
9. **Início faz leituras pesadas a cada 30 s, mesmo escondido** (OverviewViewModel.cs:190-210, 434; HardwareErrorLog.cs:15-40)
   - Lê todos os processos, faz duas buscas no log de eventos do Windows (lento num HD), o plano de energia e o registro.
   - Correção: só atualizar com o Início aberto, ou a cada 5 minutos.
10. **Mapa da máquina consulta USB e rede pelo Windows a cada 30 s, para sempre** (App.axaml.cs:338, MachineLayoutProbe.cs:82, 212, 258)
    - Correção: atualizar só quando um dispositivo é plugado (o aviso de USB já existe) ou a cada 5 minutos.
11. **Tudo começa ao mesmo tempo ao abrir o programa**
    - Ao mesmo tempo, o programa:
      - lê o inventário completo pelo Windows (só para comparar se o PC mudou);
      - abre os sensores;
      - monta o mapa da máquina;
      - liga o aviso de USB;
      - varre as lojas de jogos e abre todas as capas;
      - lê o histórico de jogos.
    - Num HD com 4 núcleos, tudo isso briga pelo disco nos primeiros segundos.
    - Correção: escalonar. Primeiro a janela e os sensores; o inventário depois de 10-15 s; a Biblioteca só quando você abrir a aba.
12. **Capas de jogo ficam abertas na memória para sempre** (LibraryViewModel.cs:208-228, GameCoverProvider.cs:~45-60)
    - Est.: uns 350 KB por jogo, ou seja, 35 MB com 100 jogos, mesmo sem abrir a Biblioteca.
    - Correção: abrir só as capas visíveis e guardar as últimas 30.
13. **Galeria procura o mesmo painel na tela a cada redesenho** (LibraryView.axaml.cs:23, EstimateView.axaml.cs:22, GamesView.axaml.cs:30)
    - Correção: achar o painel uma vez e reagir só quando o tamanho da janela muda.
14. **Durante o jogo, o programa consulta o processo do jogo e procura a janela dele 2 vezes por segundo** (GameWindowInfo.cs:26-39, OverlayNative.cs:45-46, OverlayController.cs:140-152)
    - Correção: guardar o resultado e só consultar de novo quando a janela em primeiro plano mudar.
15. **O overlay pede "fique por cima" ao Windows a cada atualização** (OverlayController.cs:~120-136)
    - Isso pode forçar o Windows a recompor a tela, o que atrapalha jogos em tela cheia sem borda.
    - Correção: só pedir quando a janela em primeiro plano muda.
16. **A captura de FPS fica ligada o tempo todo, mesmo sem jogo, com 64 MB de memória reservada** (EtwFrameSource.cs:55) **(conferido)**
    - Ela recebe e trava uma fila para cada quadro de qualquer programa (navegador, vídeo, área de trabalho).
    - Correção: reservar 8-16 MB e ignorar rápido os programas que não são jogo.
17. **Não há opção para PC fraco** (Program.cs:46-51)
    - Não dá para desligar o desenho pela placa de vídeo (útil com driver de vídeo ruim) nem os efeitos.
    - Correção: um "Modo leve" nas Configurações (sem efeitos e com desenho simples), mais ajustes do .NET para gastar menos no começo.

### Baixos

18. **O pacote leva 105 MB de arquivos de depuração que ninguém usa** (libSkiaSharp.pdb 84 MB, libHarfBuzzSharp.pdb 21 MB) **(conferido)**
    - A pasta publicada tem 339 MB.
    - Correção: uma opção no publicar.ps1 para não incluir esses arquivos.
19. **Microsoft.Windows.SDK.NET.dll com 55 MB, que parece não ser usada** **(conferido o tamanho)**
    - Ela vem pela versão de Windows escolhida no projeto.
    - Correção: testar com a versão genérica do Windows. Também dá para tirar as pastas arm64 e x86 da captura de FPS (uns 8 MB).
20. **Sem "enxugar" o .NET no pacote**
    - Daria para cortar partes não usadas do .NET (trimming), mas isso pode quebrar telas.
    - É opcional e precisa testar com cuidado.
21. **Log abre o arquivo a cada linha, e um sensor com defeito grava um aviso por segundo** (FileLogger.cs:29-35, MonitoringEngine.cs:76-80)
    - Correção: repetir o mesmo aviso no máximo uma vez por minuto.
22. **A escolha do sensor certo (temperatura da CPU, da GPU etc.) varre todas as leituras de novo a cada pedido**
    - Isso dá cerca de 60 varreduras por segundo somando as telas.
    - Correção: calcular uma vez por leitura e guardar.
23. **Pequenas alocações a cada leitura** (LhmSensorProvider.cs:62-69, MonitoringEngine.cs:97, OverviewViewModel.cs:546-552)
    - Listas e textos novos a cada segundo; pouco, mas constante.
24. **Gráfico de tempo de quadro do overlay cria objetos novos a cada desenho** (FrameTimeGraph.cs:34-60)
25. **Cada troca de aba recria a tela inteira** (App.axaml:20-29)
    - Opcional: guardar as 2 ou 3 telas mais usadas.
26. **Aviso de USB faz uma consulta completa ao Windows a cada mudança de dispositivo** (DeviceWatcher.cs:42-48)
    - Bluetooth e hubs podem disparar várias seguidas.
    - Correção: esperar 3-5 s antes de consultar.

### O que já está bem feito
- Gráficos pequenos com memória fixa e que só trabalham com a tela aberta.
- Ventoinhas animadas que param quando a janela está escondida.
- Capas abertas já reduzidas (240 px), não no tamanho original.
- Sensores lidos fora da linha da tela, com proteção contra erro.
- Rastreador de jogos fora da linha da tela, sem se atropelar, gravando no disco fora da trava.
- Coisas pesadas do começo já vão para depois de a janela abrir.
- Bindings compilados (ligação rápida entre tela e dados), ReadyToRun (programa já pré-compilado) e só o idioma português no pacote.

## Parte 2: estrutura do código

### Altos
1. **App.axaml.cs (776 linhas) faz tudo:** monta o programa inteiro e ainda tem lógica, como abrir o Explorer, repetido duas vezes.
   - Correção: separar a montagem numa classe própria e passar "abrir pasta/link" para um serviço.
2. **BenchmarksViewModel.cs (1095 linhas) é a maior classe do projeto.**
   - Correção: dividir em partes (rodar, histórico, opções de cada teste, exportar).
3. **O mesmo código repetido em várias telas** (Memória, Testes, Jogos, Programas, Placa de vídeo, Drivers, Otimização):
   - cancelar, "ocupado", mensagem de status e erro, tempo limite.
   - Muitos bugs da QA geral (telas presas em "Lendo...", botões que derrubam sem internet) vêm dessa repetição.
   - Correção: uma peça comum para "rodar uma operação" que todas as telas usam.

### Médios
4. MemoryViewModel (664), TestsViewModel (647), AppsViewModel (630), GamesViewModel (605) e OverviewViewModel (560) também são grandes. Mesma correção do item 2.
5. **Telas chamando o Windows direto:**
   - 9 arquivos de tela usam peças do Windows sem passar por uma "interface" (contrato), por exemplo AppsViewModel abrindo link.
   - Isso dificulta testar e, no futuro, rodar no Linux.
6. **Rodar programas externos (winget, netsh, pnputil, Explorer) está repetido em 9 arquivos**, cada um do seu jeito.
   - Correção: uma peça só, com tempo limite, cancelamento e leitura da saída. Isso resolve de uma vez vários bugs de "sem tempo limite" da QA geral.
7. **Arquivos JSON gravados de 5 jeitos diferentes**: JsonFileStore, ReportBuilder, ResultBundle, GpuChild e DnsSwitcher.
   - O JsonFileStore já faz o salvamento seguro; os outros deveriam usá-lo. Isso resolve o backup do DNS que pode corromper.
8. **Detalhes do Windows dentro do Core (a parte que devia servir para qualquer sistema):**
   - nomes de processos do Windows em Optimization.cs:192;
   - regras de ".exe" em ExeNameCleaner, GameRecords e LaunchProfile.
9. **Nomes misturados em português e inglês no código** (Pinceis, Canetas, ConferenciaFinalTests), e textos da tela dentro do Core ("LIMITADO PELA CPU" em BottleneckAnalyzer.cs:129).
   - Correção: código em inglês, textos da tela em português num lugar só (facilita traduzir um dia).

### Baixos
10. Duas listas guardadas em memória compartilhada sem trava (ArtBase.cs:71-72, GpuArt.cs:138). Risco pequeno de erro raro.
11. Arquivos grandes no Windows: GpuRaytrace 784, GpuScene 644, DriverUpdates 561, MachineLayoutProbe 541. Só os dois últimos valem dividir.
12. Pasta ViewModels misturada com conversores e ajudantes; dá para separar em pastas próprias.
13. Testes acessando partes internas do código. Melhor testar pelo que é público.

## Parte 3: estrutura do projeto

### Altos
1. **Cópias de trabalho e branches acumuladas** **(conferido)**
   - 4 cópias travadas em `.claude/worktrees`, 7 em `D:\Afsbench-wt`.
   - Branches antigas: fase1, fase3, fase4, fase6, 7 fix/* e 4 worktree-agent-*.
   - Correção: conferir se tudo está na master e apagar (pedir sua confirmação antes).
2. **O projeto do ResetExplode inteiro copiado dentro do git** (`referencia/ResetExplode/`, 80 arquivos, 1,3 MB) **(conferido)**
   - Ele inclui uma automação do GitHub (`.github/workflows/publicar.yml`) que pode rodar sem querer se o projeto for para o GitHub.
   - Correção: tirar do git e deixar só um LEIA-ME com o link e a versão usada. O crédito continua no TERCEIROS.md.

### Médios
3. **Pasta `.superpowers/` com 629 MB** de rascunhos, planos e imagens antigas. Não vai para o git, mas ocupa disco e backup. Dá para limpar o que for antigo.
4. **Sobras no projeto:** pastas `TestResults/` na raiz e nos projetos.
5. **Sem regras de estilo de código** (.editorconfig) **(conferido)**
   - Avisos já viram erro na compilação (bom), mas não há regras de nomes e estilo nem análise extra.
6. **Sem verificação automática** (CI: compilar e rodar os testes sozinho a cada mudança).
   - Faz sentido quando o projeto for para o GitHub.
7. **Pasta docs bagunçada:** notas com data e sem data, imagens soltas, várias subpastas.
   - Sugestão: docs/planos, docs/qa, docs/design, docs/imagens e um índice.
8. **O .gitignore não ignora** `.claude/worktrees/`, `.serena/`, `*.log` e `.idea/` **(conferido)**.

### Baixos
9. Testes da parte de telas num arquivo enorme (ViewModelTests, 601 linhas) e um "ConferenciaFinalTests" com nome que não diz o que testa.
10. A versão do Windows escrita em 4 arquivos de projeto; dá para escrever num lugar só (facilita o Linux depois).

## Parte 4: preparar para o Linux (depois)
- **O que já ajuda:**
  - O Core já não depende do Windows.
  - O Avalonia (a parte das telas) roda no Linux.
- **O que trava:**
  - a parte das telas está presa ao Windows;
  - tudo de sensor, teste de GPU (Direct3D), captura de FPS (ETW), winget, DNS e otimização é só Windows.
- **Caminho:**
  - um "contrato" de serviços do sistema, com uma versão Windows e, depois, uma Linux;
  - mostrar na tela "só no Windows" para o que não existir no Linux.
- **Equivalentes no Linux:**
  - Vulkan ou OpenGL para os testes de GPU;
  - leituras do sistema (hwmon) para os sensores;
  - apt ou flatpak no lugar do winget.

## Ordem sugerida
1. **Rápido e sem risco:**
   - tirar os 105 MB de depuração do pacote;
   - remover o histórico de 600 leituras sem uso;
   - limpar cópias de trabalho e branches (com sua confirmação);
   - completar o .gitignore.
2. **Mais impacto no PC fraco:**
   - overlay mais leve (ventoinha mais lenta, sem desfoque nos números, "modo leve");
   - Sensores sem trabalhar escondido;
   - Biblioteca virtualizada.
3. **Abrir mais rápido:**
   - escalonar o começo;
   - ler o histórico de jogos uma vez só;
   - Biblioteca só quando abrir a aba.
4. **Peças comuns no código:**
   - "rodar programa externo";
   - "rodar operação na tela";
   - JSON sempre pelo JsonFileStore.
   - Isso corrige vários bugs da QA geral de uma vez.
5. **Dividir as classes gigantes:** App.axaml.cs e BenchmarksViewModel.
6. **Linux, mais para frente:** o contrato de serviços do sistema.
