# ResetExplode x AfsBench: o que tirar dele e plano de ação (14/11/2026)

Comparação feita lendo os dois códigos inteiros por área (ResetExplode v0.16 em `referencia/ResetExplode/`,
AfsBench na branch `fase1-fundacao`). Jogos, FPS, overlay e gargalo já tinham sido comparados antes
(ver `2026-11-14-qa-e-reset.md`); aqui entra o resto.

## 1. Placar rápido

| Área | Quem está na frente | Por quê |
|---|---|---|
| FPS em jogos | **AfsBench** | filtro por evento, DxgKrnl (pega Minecraft), sem contar quadro duplicado, aguenta OBS aberto |
| Overlay | **AfsBench** | 30 modelos, prévia, favoritos, ventoinhas; o dele é uma lista de linhas |
| Gargalo ao vivo | **AfsBench** | mediana, histerese, NVML térmico, conselho por gargalo |
| Estresse CPU/RAM/GPU | **AfsBench** | guarda de segurança separada, para sem leitura de temperatura, peça protegida |
| Velocidade da RAM | empate | o nosso já veio dele (`MemorySpeed.cs`) |
| Benchmarks | **ResetExplode** | 6 testes prontos; o AfsBench não tem nenhum (fase 4) |
| Otimização | **ResetExplode** | ajustes com "restaurar originais" e fechar apps; o AfsBench não tem (fase 3) |
| Relatório para compartilhar | **ResetExplode** | HTML de arquivo único, sem número de série; o nosso só salva JSON |
| Tela da placa de vídeo | **ResetExplode** | estilo GPU-Z com banco de specs e DXGI |
| Tela inicial | **ResetExplode** | gráfico de 15 min, eventos recentes, "saúde do PC" |
| Abertura e travamento | **AfsBench** | o dele melhorou na v0.16, mas a tela dele ainda é um arquivo de 1.700 linhas |

## 2. O que tirar dele (por ordem de valor para a live)

### 2.1 Benchmarks (fase 4): o maior ganho
- **`GpuRtBench.cs` + `MainWindow.Rt.cs`: ray tracing em DirectX 12.** A RTX 5060 tem núcleos de RT, então é
  conteúdo bom para a live. Trazer o motor quase inteiro.
- **O jeito dele de dar nota confiável** (é a melhor ideia do código todo, e vale para TODOS os benchmarks):
  aquecimento sem medir, 3 passadas iguais, nota pela mediana, variação entre passadas e selo de
  "resultado confiável" abaixo de 3%. Histórico só compara mesmo preset e resolução.
- **`GpuGameBench.cs`: cena de jogo em DirectX 11** (terreno, 40 mil árvores, sombras). Detalhe importante:
  **pausa os sensores durante o teste**, porque ler o driver causava engasgos no 1% low. Vale testar se o
  nosso monitoramento (LibreHardwareMonitor) também atrapalha.
- **`BenchRenderer.cs`: CPU estilo Cinebench** (path tracing, multi e single core, sementes fixas = nota repetível).
- **`GameSimBench.cs`: "CPU de jogo"** (30 mil unidades, thread principal + ajudantes). Mostra bem por que o
  Xeon perde em jogo mesmo com 16 threads: dá história para a live.
- **`DiskBench.cs`: disco** sequencial e 4K, sem cache do Windows, arquivo apagado no fim.
- **Mudar ao trazer:** nomes e notas próprios, histórico no nosso banco, janela de GPU separada da interface,
  a guarda de segurança vigiando durante o benchmark (ele não vigia), e o arquivo de teste do `MemoryBench`
  fora da pasta temporária.

### 2.2 Otimização reversível (fase 3)
- **`WindowsTweaks.cs`:** a ideia de **guardar o valor original na primeira mudança** e o botão
  "Restaurar originais". Encaixa no nosso objetivo de perfis temporários. Lista útil: Modo de Jogo, Game DVR,
  otimizações para jogos em janela, aceleração do mouse, HAGS, plano de energia.
- **`Optimizer.cs`:** lista de processos que **nunca** se fecham (já pronta e boa), lista de apps seguros para
  sugerir (OneDrive, Teams, Widgets, Adobe...) e fechar com janela sem forçar.
- **Mudar ao trazer:** no AfsBench vira **perfil que se desfaz sozinho** (ao fechar o programa ou acabar a live),
  com diário do que mudou. Limpar a memória em espera só com aviso, e nada de mexer em segurança.

### 2.3 Relatório em HTML (estava previsto na fase 2 e não foi feito)
- **`ReportBuilder.cs`:** um HTML de arquivo único que abre em qualquer navegador, com sistema, placa de vídeo,
  discos, sensores (mín/máx) e benchmarks, e que **tira números de série** por privacidade.
- **No AfsBench:** juntar com o que já temos (resultado dos testes, partidas de jogo, gargalo da partida).
  Fica ótimo para postar o resultado depois da live.

### 2.4 Tela da placa de vídeo
- **`GpuSpecDb.cs`** (shaders, ROPs, TMUs, barramento, que a placa não informa) e **`Dxgi.cs`** (VRAM real,
  nível do DirectX 12). Completa a aba Hardware. Marcar o que vem do banco como "dado de fábrica", não leitura.

### 2.5 Tela inicial
- **`MainWindow.Dash.cs`:** gráfico de área CPU x GPU dos últimos 15 min, eventos recentes (benchmarks e testes
  salvos) e uma lista de "saúde do PC" (temperatura, erros de hardware, disco). Boa capa para abrir a live.
  Copiar só a ideia; o visual é nosso.

### 2.6 Menores
- **`Nvml.cs`:** além do térmico, ler o **motivo do corte por energia** (power cap). Vira um gargalo novo
  "GPU NO LIMITE DE ENERGIA" e um item de overlay tipo "PerfCap". Continua só leitura.
- **`OverlayMetrics.cs`:** catálogo de itens. Dá para fazer **um modelo "Personalizado"** onde o Lucas marca o
  que aparece (hotspot, clock, VRAM, hora...), sem mexer nos 30 modelos.
- **`BottleneckAnalyzer.cs` (sessão):** análise por tempo escolhido (1, 3 ou 5 min) com a porcentagem de cada
  gargalo. O nosso já faz por partida; a versão por tempo serve para quem quer medir um trecho.
- **`GameCatalog.cs` / `HowManyFpsClient.cs`:** estimativa de FPS. Só se aparecer sempre como **estimativa**
  e separada do FPS medido (anti-objetivo do projeto). Baixa prioridade.
- **`NetworkTest.cs`** (ping, jitter, perda, bufferbloat) e **avisos de USB** (`ToastWindow`): fora do escopo
  atual; anotar para o futuro.

## 3. Melhorias aplicáveis ao que já existe no AfsBench
1. **Benchmark com sensores pausados:** medir se o polling dos sensores derruba o 1% low em jogo. Se derrubar,
   espaçar a leitura enquanto há jogo (ou durante benchmark).
2. **Tecla para esconder o overlay** (pendente): usar o nosso `RawKeyListener`, não o `RegisterHotKey` dele
   (que rouba a tecla do jogo).
3. **Hotspot e VRAM total no overlay** (pendente): ele já lê os dois; o nosso tem o sensor, só falta mostrar.
4. **Gargalo por energia** pela NVML (item 2.6).
5. **Aviso de tela cheia exclusiva** errado em Vulkan/OpenGL sem bordas e a dica de Hz (pendentes da QA).
6. **Janela do gargalo em segundos**, não em número de leituras (pendente da QA).

## 4. O que NÃO copiar (de novo, para não esquecer)
- DLL, driver ou instalador extraído na pasta temporária (`CorsairSdkInstaller`, `DriverManager`, `MakerDrivers`).
- NVML carregada pelo nome, e qualquer função que **muda** energia ou clock (`MainWindow.Oc.cs`).
- `RegisterHotKey` (tira a tecla do jogo).
- Índices de desempenho fixos apresentados como medida.
- RGB, Arduino/COM, overclock, instalar drivers e apps: fora do objetivo do AfsBench.
- A organização da tela dele (uma janela gigante com tudo dentro).

## 5. Plano de ação

**Etapa 0: fechar o que está aberto (curta)**
- Testar em jogo a versão das 03:14 (FPS, overlay, gargalo térmico, nome pelas lojas).
- Medir quanto o overlay custa de FPS (meta: menos de 2%).
- Corrigir os 5 pendentes da QA (tecla de esconder, hotspot/VRAM, aviso Vulkan, janela em segundos, dica de Hz).
- Decidir se a `fase1-fundacao` vai para a `main`.

**Etapa 1: relatório HTML (pequena, aproveita tudo que já existe)**
- Relatório de arquivo único: hardware, último teste de estresse, partidas e gargalo, sem números de série.

**Etapa 2: benchmarks (fase 4, a maior)**
- Primeiro a base: histórico, nota por mediana de 3 passadas, selo "confiável", guarda de segurança ligada.
- Depois os testes, nesta ordem: CPU estilo Cinebench, CPU de jogo, cena de jogo GPU, ray tracing, disco.
- Cada teste novo roda primeiro com o Lucas no PC (regra do projeto).

**Etapa 3: otimização reversível (fase 3)**
- Perfis temporários com diário e restauração automática; lista de apps para fechar com a lista de proteção dele.

**Etapa 4: telas extras**
- Tela inicial com gráfico de 15 min e saúde do PC; aba da placa de vídeo com banco de specs e DXGI.
- Gargalo por energia e modelo de overlay "Personalizado".

**Depois:** estimativa de FPS (sempre marcada como estimativa), teste de rede.
