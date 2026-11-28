# Guia do ResetExplode (código de referência)

O código-fonte completo do ResetExplode está no GitHub: https://github.com/GustavoReset/ResetExplode (v0.16, commit `ce1d9b3`).
A cópia local que ficava em `referencia/ResetExplode/` saiu do projeto em 28/11/2026, depois de conferido que tudo o que serve já foi
aproveitado; ela continua no histórico do git, no commit anterior a essa remoção.
Ele **não é compilado** junto com o AfsBench: é só material para consultar, copiar e adaptar.

- **Origem:** https://github.com/GustavoReset/ResetExplode, versão v0.16, commit `ce1d9b3` (15/10/2026).
- **Licença:** MIT. Pode copiar e modificar, desde que o aviso de crédito continue no projeto
  (está em [`TERCEIROS.md`](../../TERCEIROS.md)). Todo arquivo do AfsBench que receber código de lá
  ganha um comentário no topo: `// Adaptado de ResetExplode (MIT): <arquivo original>`.
- **O que foi retirado da cópia:** a pasta `Drivers/` (drivers de Arduino, CH340, FTDI etc.),
  que são de outras empresas e não vamos usar.

Como ele foi escrito: tudo em C# com tela WPF. Quase toda a lógica de tela fica numa janela só
(`MainWindow.xaml.cs` e os `MainWindow.*.cs`), e os "motores" ficam em arquivos separados.
**Os motores são o que dá pra aproveitar**; a tela a gente faz do nosso jeito no AfsBench.

---

## 1. Testes de estresse (fase 2)

### CPU e RAM: `StressTester.cs` (153 linhas)
**Como funciona:**
- **CPU:** abre uma thread por núcleo lógico (16 no Xeon). Cada uma fica num laço de contas com
  números decimais (multiplicar-somar, raiz quadrada, seno) e com números inteiros, sobre um bloco
  pequeno de memória que cabe no cache. Isso deixa todos os núcleos em 100%.
- As threads rodam com prioridade "abaixo do normal": a carga continua em 100%, mas a janela não trava.
- **RAM:** separa uma parte da memória livre (padrão 60%, entre 10% e 90%) em blocos de 128 MB.
  A cada passada grava um padrão em tudo e depois relê conferindo. Cada valor diferente conta como
  erro de memória.
- Se a RAM também estiver sendo testada, deixa uma thread a menos de CPU para o teste de memória.

**Vamos aproveitar:** a carga de CPU e a verificação de RAM, quase do jeito que estão.

**Vamos mudar:**
- A RAM nunca pode usar tanto que trave o Windows ou o TikTok LIVE Studio (reservar uma folga fixa).
- Separar "carga de calor" (o que esquenta mais) de "carga de estabilidade" (o que acha erro).

### GPU: `GpuBurn.cs` (438 linhas)
**Como funciona:**
- Estilo FurMark: desenha um "donut peludo" (torus) em Direct3D 11 numa janela própria.
- O pelo é feito desenhando a mesma malha N vezes (96 camadas por padrão), cada camada um pouco
  maior. Isso gera muito trabalho de pintura repetida (overdraw).
- Um programinha da GPU (shader) faz um laço de contas pesadas por pixel; o número de voltas é a
  "intensidade".
- Desenha sem limite de FPS, mas só mostra na tela ~60 vezes por segundo (o resto é calculado fora).
- Escolhe a placa de vídeo pelo nome ou, se não achar, a que tem mais VRAM.
- Configurável: resolução, tela cheia, MSAA, camadas e intensidade.

**Vamos aproveitar:** o desenho e o shader quase inteiros.

**Vamos mudar:** a janela vai ter a identidade do AfsBench, e o teste para sozinho pelo nosso
guarda de segurança (abaixo), não pela janela principal.

### Erros de hardware: `OcCheck.cs` + `HardwareErrors.cs`
**Como funciona:** lê o registro de eventos do Windows desde o início do teste e conta:
- erros **WHEA** (o Windows registra quando CPU, RAM ou PCIe dão erro de hardware);
- **reinícios do driver de vídeo** (NVIDIA eventos 13/153, AMD, e o "driver parou de responder").

**Vamos aproveitar:** inteiro. É ótimo para dizer "terminou sem nenhum erro de hardware".

### ⚠️ Como ele protege as peças (e o problema que achamos)
Fica em `MainWindow.xaml.cs`, linhas ~1420 a ~1620. Uma vez por segundo ele lê a temperatura e para o
teste se:
- CPU passou do limite (padrão **90 °C**, o usuário pode escolher de 40 a 110 °C);
- GPU passou do limite (padrão **85 °C**, de 40 a 100 °C);
- apareceu erro de memória;
- a janela da GPU foi fechada.

**Problema:** se a leitura de temperatura **sumir** (sensor falhou, driver reiniciou, sem PawnIO),
a comparação não dispara e **o teste continua rodando sem proteção nenhuma**.
Outros pontos:
- o limite é fixo (90 °C) para qualquer processador, sem olhar o limite real de cada peça (TjMax);
- deixa subir até 110 °C;
- a proteção depende da janela principal estar respondendo.

**No AfsBench (já está no design):**
- sem leitura de temperatura = o teste **para na hora**;
- o limite parte do que a própria peça informa, com folga;
- você pode baixar o limite, nunca subir acima do da peça;
- um "guarda de segurança" separado da tela, que pode parar qualquer teste;
- peças marcadas como protegidas (a RTX 5060) não entram em teste pesado.

---

## 2. Benchmarks (fase 4)

| Arquivo | O que faz | Nota |
|---|---|---|
| `BenchRenderer.cs` (344) | CPU: renderiza uma cena por path tracing (tipo Cinebench) com sementes fixas | amostras por segundo ÷ 10.000 |
| `GpuGameBench.cs` (641) | GPU: cena 3D em Direct3D 11 parecida com jogo | FPS médio × 10 |
| `GpuRtBench.cs` (776) + `MainWindow.Rt.cs` | Ray tracing (DXR 1.1, Direct3D 12): aquecimento + 3 passadas, nota pela mediana, mostra a variação entre passadas (confiável abaixo de 3%) | presets Normal/Alto/Extremo em 1080p/1440p/4K |
| `GameSimBench.cs` (229) | CPU: simula entidades de jogo (física, colisão, thread principal + ajudantes) | FPS médio da simulação |
| `MemoryBench.cs` (182) | Latência da RAM (256 MB, maior que o cache), banda de leitura e cópia (melhor de 3) e "carregamento de mapa" (arquivo grande + muitos pequenos, sem cache do Windows) | ns e GB/s |
| `DiskBench.cs` (168) | Sequencial e 4K, leitura e escrita, com arquivo temporário apagado no fim | MB/s |

**Vamos aproveitar:** as cargas e as cenas. **Vamos mudar:** nomes e notas próprios do AfsBench,
e histórico salvo no nosso banco para comparar peças.

---

## 3. Jogos, FPS e gargalo (fase 5)

- **`FrameMonitor.cs` (130):** mede o FPS de qualquer jogo sem mexer nele, igual ao PresentMon: escuta
  pelo ETW (registro de eventos do Windows) os avisos de "quadro entregue" (DirectX 9 a 12). Jogos em
  Vulkan/OpenGL só aparecem em alguns casos. **Aproveitar inteiro.**
- **`BottleneckAnalyzer.cs` (143):** a cada segundo decide o que limita o FPS, nesta ordem:
  VRAM ≥ 97% → limite térmico da GPU ou CPU ≥ 95 °C → GPU ≥ 90% → (CPU) → RAM ≥ 92% → limitado por FPS.
  **Aproveitar** e acrescentar as regras do monitor (60 Hz) e o "inconclusivo" do nosso design.
- **`GameCatalog.cs` (142):** estimativa de FPS para 32 jogos, com valores de referência aproximados.
- **`HowManyFpsClient.cs` (95):** consulta o site HowManyFPS (precisa de chave pedida por e-mail; guarda em cache).
- **`GameLibrary.cs`, `Vdf.cs`, `GameLauncher.cs`:** acha jogos da Steam e de outras lojas e abre com um perfil.
- **`OverlayWindow.xaml.cs` + `OverlayMetrics.cs`:** overlay por cima do jogo (fica para depois, combinado).

---

## 4. Otimização e ferramentas (fase 3 e depois)

- **`WindowsTweaks.cs` (233):** ajustes do Windows para jogos. Guarda o valor original na primeira vez
  e tem "Restaurar originais". **Aproveitar a lista de ajustes e a ideia de guardar o original.**
- **`Optimizer.cs` (211):** lista programas que podem ser fechados para liberar recursos.
- **`StartupManager.cs` (225):** programas que abrem com o Windows (ligar, desligar, remover com backup).
- **`AppInstaller.cs` (128):** instala apps pelo winget.
- **`DriverManager.cs` (454):** lista drivers, verifica e instala o da NVIDIA.
- **`NetworkTest.cs` (242):** latência, jitter, perda de pacotes, DNS, velocidade e bufferbloat.
- **`BatteryInfo.cs`:** bateria e energia (notebook).

## 5. Informação do hardware (já feito no AfsBench, só para comparar)

`SystemInfoCollector.cs`, `GpuInfoCollector.cs` (estilo GPU-Z), `GpuSpecDb.cs` (banco de especificações
que a placa não informa), `Dxgi.cs` (VRAM real e nível do Direct3D 12), `DiskHealth.cs`, `DriveMap.cs`,
`SensorMonitor.cs` (LibreHardwareMonitor), `Nvml.cs` (biblioteca da NVIDIA).
**Vale aproveitar depois:** `GpuSpecDb.cs` e `Dxgi.cs`, para completar a tela de placa de vídeo.

## 6. Não vamos usar

RGB (`CorsairSdk*.cs`, `LightBackends.cs`, `MainWindow.Integ.cs`), Arduino/serial (`MakerDrivers.cs`,
`UsbCleaner.cs`, `MainWindow.Maker.cs`), overclock da GPU (`MainWindow.Oc.cs`, só a parte de erros
serve) e a parte visual (`*.xaml`, `Theme.xaml`, `ThemeManager.cs`).

## 7. Problemas de segurança que NÃO podem vir junto

O programa roda como administrador, então qualquer arquivo que ele carregue ou execute precisa vir de
um lugar que só o administrador pode alterar.
- `CorsairSdkInstaller.cs`, `DriverManager.cs`, `MakerDrivers.cs`, `MemoryBench.cs` usam a **pasta
  temporária** do usuário para baixar ou extrair coisas. No AfsBench: só na pasta do programa
  ou em `%LocalAppData%\AfsBench`, e conferindo a assinatura antes de executar (como já fazemos com o PawnIO).
- `Nvml.cs` carrega a `nvml.dll` pelo nome, deixando o Windows procurar onde quiser (inclusive no PATH).
  O AfsBench já restringe a busca de DLLs à pasta do programa e ao System32.
- Configuração lida de `%AppData%` sem validar. O AfsBench já valida e corrige tudo que lê.

## 8. Bibliotecas que ele usa (e que vamos adicionar quando copiarmos)

| Biblioteca | Para quê | Licença |
|---|---|---|
| Vortice.Direct3D11 / Direct3D12 / D3DCompiler / Dxc 3.8.3 | testes e benchmarks de GPU | MIT |
| Microsoft.Diagnostics.Tracing.TraceEvent 3.2.8 | FPS dos jogos pelo ETW | MIT |
| LibreHardwareMonitorLib, System.Management | já usamos | MPL-2.0 / MIT |
