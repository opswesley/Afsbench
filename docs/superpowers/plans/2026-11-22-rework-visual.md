# Rework visual do AfsBench: plano de execução

> **Para agentes:** use superpowers:subagent-driven-development (recomendado) ou superpowers:executing-plans para
> executar tarefa por tarefa. Os passos usam caixas `- [ ]`.

**Objetivo:** trocar a cara inteira do AfsBench pelo visual aprovado: dock, abas em pílula, 5 ambientes de cor, fonte
Onest, ícones, desenhos das peças e cada tela refeita conforme o modelo, sem perder nenhuma função.

**Arquitetura:**
- Primeiro vem a fundação: tokens de cor por ambiente, fonte e ícones embutidos, controles comuns (quadro, linha do
  último minuto, gaveta, abas, desenhos de peça), dock com abas e o painel de Configurações.
- Depois cada View é refeita em cima disso, uma área por vez, mantendo ViewModels e núcleo. Lógica nova (classificar
  avisos, veredito da rede, marcos de estabilidade, endereços das redes) entra em funções puras testáveis no Core ou
  no ViewModel.

**Tecnologia:** C# .NET 10, Avalonia 12 (bindings compilados), CommunityToolkit.Mvvm, xUnit.

**Documento:** `docs/superpowers/specs/2026-11-22-rework-visual-design.md`. As telas estão em `docs/design-salvo/`;
cada tarefa de tela cita o HTML de referência, que deve ser aberto e copiado em medidas, cores e textos.

## Regras gerais
- Textos da tela em PT-BR simples, **sem travessão "—"** (use ":" ou "-"), sem CAIXA ALTA em rótulo.
- Nada é baixado em tempo de execução: a fonte Onest, os ícones (Lucide, ISC) e os ícones dos programas (Simple
  Icons, CC0) ficam embutidos como recurso.
- Nunca testar no PC do Lucas o que muda o sistema: modo jogo, DNS, drivers, winget, HAGS, perfis de GPU, purge de
  memória, perfil de abertura. Leitura pode.
- Sem executável temporário, DLL só por caminho absoluto, e validação de toda entrada externa.
- Trabalhar direto na `master`, com um commit por tarefa. A mensagem termina com
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Sem push. Publicar só no fim, com o AfsBench fechado, por `scripts/publicar.ps1` (o Lucas faz).
- Arquivos copiados do ResetExplode mantêm o cabeçalho "Adaptado de ResetExplode (MIT)".
- O Core fica sem P/Invoke e sem registro (pensando no Linux no futuro).
- Comando de verificação de toda tarefa:
  `dotnet build src/AfsBench.App -c Debug` sem erro e `dotnet test` com tudo passando (hoje são 640 testes).

## Foco da revisão (o que o documento não diz, mas não pode quebrar)
1. **PC sem leitura de um sensor** (sem PawnIO, sem administrador, notebook sem ventoinha informada): o quadro mostra
   "sem leitura" e a linha do último minuto fica vazia, sem travar nem mostrar 0. O teste fica na Tarefa 4.
2. **Configuração com ambiente ou modo inválido** (arquivo editado à mão ou de versão antiga): volta para "noite" e
   "escuro". O teste fica na Tarefa 1.
3. **Fechar o painel de Configurações clicando fora ou no X** depois de clicar em outro ambiente: volta ao ambiente e
   ao modo de antes. O teste fica na Tarefa 6.
4. **PC sem placa dedicada ou com só a integrada:**
   - a aba Placa de vídeo some quando não há `GpuViewModel`;
   - os desenhos não mostram adesivo NVIDIA;
   - a placa-mãe não desenha placa no x16.

   Os testes ficam nas Tarefas 5 e 7.
5. **Janela de 1366 de largura:** nada é cortado sem reticências, e o dock esconde os nomes abaixo de 1500 de largura.
   O teste fica na Tarefa 5 (regra do dock); a conferência visual fica na Tarefa 30.

---

## Mapa de arquivos

**App: tema e controles**
- `src/AfsBench.App/Theme/Ambientes.cs` (novo): tabela dos 5 ambientes × escuro/claro.
- `src/AfsBench.App/Theme/ThemeManager.cs`: aplica ambiente e modo.
- `src/AfsBench.App/Theme/Rework.axaml` (novo): estilos base.
- `src/AfsBench.App/Theme/Icons.axaml` (novo): geometrias Lucide e das redes.
- `src/AfsBench.App/Assets/Fonts/Onest-*.ttf` (novo).
- `src/AfsBench.App/Controls/` (novo):
  - `Tile.axaml(.cs)`, `SparkLine.cs`, `Drawer.axaml(.cs)`, `PillTabs` (estilo);
  - `Art/CpuArt.cs`, `Art/RamArt.cs`, `Art/GpuArt.cs`, `Art/DiskArt.cs`, `Art/MotherboardArt.cs`, `Art/LaptopArt.cs`.

**App: navegação e configurações**
- `src/AfsBench.App/ViewModels/Navigation.cs` (novo): `NavArea` e `NavTab`.
- `src/AfsBench.App/ViewModels/ShellViewModel.cs`: áreas e abas no lugar de `NavItems`.
- `src/AfsBench.App/Views/ShellView.axaml`: dock e abas no lugar do menu lateral.
- `src/AfsBench.App/ViewModels/SettingsPanelViewModel.cs` e `Views/SettingsPanel.axaml` (novos).

**Core: funções puras novas**
- `src/AfsBench.Core/Settings/AppSettings.cs`: `Ambiente` e modo "sistema".
- `src/AfsBench.Core/Hardware/MachineLayout.cs` (novo): o que os desenhos precisam.
- `src/AfsBench.Core/Hardware/PartWarnings.cs` (novo): avisos em laranja das Peças.
- `src/AfsBench.Core/Presentation/PartArtSpec.cs` (novo): marca e estilo de cada desenho.
- `src/AfsBench.Core/Network/NetworkVerdict.cs` (novo).
- `src/AfsBench.Core/Testing/StabilityMilestones.cs` (novo).
- `src/AfsBench.Core/Social/SocialLinks.cs` (novo).

**Windows**
- `src/AfsBench.Windows/Inventory/MachineLayoutProbe.cs` (novo): leitores só de leitura.
- `src/AfsBench.Windows/Apps/Winget.cs`: catálogo novo.
- `src/AfsBench.App/Assets/AppIcons/*.png` (novo).

**Telas:** todas as `src/AfsBench.App/Views/*.axaml` são refeitas. Os ViewModels ganham só o que cada tarefa pede.

**Testes:** `tests/AfsBench.Core.Tests`, `tests/AfsBench.App.Tests`, `tests/AfsBench.Windows.Tests`, no padrão dos
arquivos que já existem.

---

## Fase 1: Fundação

### Tarefa 1: Ambiente e modo nas configurações

**Arquivos:**
- Modificar `src/AfsBench.Core/Settings/AppSettings.cs`.
- Teste em `tests/AfsBench.Core.Tests/AppSettingsTests.cs` (o arquivo existente).

**Interfaces que gera:**
- `AppSettings.Ambiente : string`, padrão `"noite"`.
- `AppSettings.Ambientes : IReadOnlyList<string> = ["noite","cobre","vidro","papel","blocos"]`.
- `Theme` aceita `"escuro"`, `"claro"` e `"sistema"`.

- [ ] **Passo 1:** escrever o teste `Normalize_AmbienteInvalido_VoltaParaNoite`:
  - `new AppSettings { Ambiente = "rosa", Theme = "azul" }.Normalize()` dá `Ambiente == "noite"` e `Theme == "escuro"`;
  - `Theme = "sistema"` continua `"sistema"`;
  - `Ambiente = "vidro"` continua.
- [ ] **Passo 2:** rodar `dotnet test tests/AfsBench.Core.Tests --filter Normalize_Ambiente` e ver que falha.
- [ ] **Passo 3:** implementar. Adicionar `Ambiente` e incluir "sistema" em `Themes`. O `Normalize` corrige os dois.
- [ ] **Passo 4:** rodar o teste e ver que passa. Rodar todos os testes do Core.
- [ ] **Passo 5:** commit `feat: configurações guardam o ambiente de cor e o modo Igual ao Windows`.

### Tarefa 2: Ambientes e troca ao vivo

**Arquivos:**
- Criar `src/AfsBench.App/Theme/Ambientes.cs`.
- Modificar `src/AfsBench.App/Theme/ThemeManager.cs` e `src/AfsBench.App/App.axaml(.cs)`.
- Teste em `tests/AfsBench.App.Tests/ThemeTests.cs`.

**Interfaces que usa:** `AppSettings.Ambiente` e `Theme` (Tarefa 1).

**Interfaces que gera:**
- `record AmbientePalette(string Bg, string Card, string Field, string Line, string Muted, string Text, string A, string B, string C, string? BackgroundGradient, bool Glass)`.
- `static class Ambientes`:
  - `AmbientePalette Get(string ambiente, bool light)`;
  - `IReadOnlyList<(string Id, string Name)> All`, com os nomes "Noite azul", "Grafite e cobre", "Vidro",
    "Papel e tinta" e "Cor por peça".
- `ThemeManager.Apply(string ambiente, string modo, bool systemIsLight)`.
- `ThemeManager.IsLight(string modo, bool systemIsLight) : bool`.
- **Chaves de pincel:**
  - variáveis: `Afs.Bg`, `Afs.Card`, `Afs.Field`, `Afs.Line`, `Afs.Muted`, `Afs.Text`, `Afs.AccentA`, `Afs.AccentB`,
    `Afs.AccentC`;
  - fixas: `Afs.Ok #5FE0A2`, `Afs.Warn #FFB347`, `Afs.Bad #FF6B86`, `Afs.Cpu #9B7BFF`, `Afs.Ram #3FD6C6`,
    `Afs.Gpu #FF9A52`, `Afs.Disk #5C9DFF`, `Afs.Game #FFD166`.
- As chaves antigas (`Afs.Background`, `Afs.Panel`, `Afs.Accent` e as outras) apontam para as novas até a Tarefa 30.

- [ ] **Passo 1:** escrever os testes.
  - `Ambientes_NoiteEscuro_TemAsCoresDoModelo`: `Bg #0a1228`, `Card #101b38`, `Field #17244a`, `Line #283766`,
    `Muted #8c9ac4`, `Text #e9eeff`, `A #3ed6ff`, `B #ff8a5c`, `C #7cf0b0`.
  - `Ambientes_TodosTemClaroEEscuro`: os 5 ids × 2 modos existem.
  - `IsLight_Sistema_SegueOWindows`.
- [ ] **Passo 2:** ver os testes falharem.
- [ ] **Passo 3:** copiar as cores exatas do objeto `AMB` de `docs/design-salvo/aparencia/ambientes.html` (linhas 424
  a 451; "blocos" é "Cor por peça"). O gradiente de fundo e o vidro entram como `BackgroundGradient` e `Glass`.
- [ ] **Passo 4:** `App.axaml.cs` aplica na abertura e ouve `PlatformSettings.ColorValuesChanged` quando o modo é
  "sistema". Os testes passam.
- [ ] **Passo 5:** commit `feat: cinco ambientes de cor, claro e escuro, trocados na hora`.

### Tarefa 3: Fonte, ícones e estilos base

**Arquivos:**
- Criar `src/AfsBench.App/Assets/Fonts/Onest-{Regular,Medium,SemiBold,Bold,ExtraBold}.ttf` (OFL; pegar uma vez
  no repositório oficial do Onest e guardar junto o `OFL.txt`).
- Criar `src/AfsBench.App/Theme/Icons.axaml` e `src/AfsBench.App/Theme/Rework.axaml`.
- Modificar `App.axaml` e o `.csproj` (`AvaloniaResource`).

**Interfaces que gera:**
- **Fonte:** `FontFamily` recurso `Afs.Font` = `avares://AfsBench/Assets/Fonts#Onest`.
- **Ícones:** `StreamGeometry` com chave `Icon.<nome>`, para todos os ícones usados nos modelos:
  - dock: home, cpu, thermometer, gauge, gamepad, wrench, brush, file-down;
  - peças: memory, gpu, disk, network, monitor;
  - ações: play, stop, save, download, refresh, search, check, x, alert, shield, power, swap, chevron-down,
    external, list, layers, repeat, bolt, fan, clock, hourglass;
  - redes: twitch, youtube, tiktok.

  Os paths dos ícones vêm dos SVG dos modelos.
- **Classes de estilo:**
  - `Border.card` (fundo `Afs.Card`, canto 18);
  - `Border.field` (canto 12);
  - `TextBlock.h1` (22 bold), `TextBlock.small` (11.5 `Afs.Muted`), `TextBlock.num` (tabular);
  - `Button.primary` (`Afs.AccentA`), `Button.soft` (`Afs.Field`), `Button.danger`;
  - `Border.tag` com variantes `.ok`, `.warn` e `.bad`;
  - `ToggleSwitch` com a cara da chave dos modelos;
  - `ListBox.pills` (abas em pílula: fundo `Afs.Card`, item ativo com fundo `Afs.Text` e texto `Afs.Bg`).
  - Tudo copiado das classes `.pc`, `.btn`, `.tag`, `.subtabs` e `.tog` dos HTML de `docs/design-salvo`.

- [ ] **Passo 1:** escrever o teste `Icons_TodasAsChavesUsadasExistem` em `tests/AfsBench.App.Tests/ResourceTests.cs`:
  lê os `.axaml` de `src/AfsBench.App/Views` e `Controls` por texto, junta todo `Icon.xxx` citado e confere que cada
  um está em `Theme/Icons.axaml`.
- [ ] **Passo 2:** ver o teste falhar (o arquivo de ícones ainda não existe).
- [ ] **Passo 3:** criar os arquivos e ligar no `App.axaml`.
- [ ] **Passo 4:** o build passa e o teste passa.
- [ ] **Passo 5:** commit `feat: fonte Onest, ícones e estilos base do visual novo`.

### Tarefa 4: Quadro e linha do último minuto

**Arquivos:**
- Criar `src/AfsBench.App/Controls/SparkLine.cs` e `src/AfsBench.App/Controls/Tile.axaml(.cs)`.
- Teste em `tests/AfsBench.App.Tests/SparkLineTests.cs`.

**Interfaces que gera:**
- `SparkLine : Control`, com as propriedades `Values : IReadOnlyList<double?>`, `Min : double`, `Max : double` e
  `Stroke : IBrush`.
- `static IReadOnlyList<Point> SparkLine.Points(IReadOnlyList<double?> values, double min, double max, Size size)`,
  com média móvel de 4 pontos. Pontos nulos cortam a linha e nunca viram 0.
- `Tile : TemplatedControl`, com as propriedades:
  - `IconKey`, `Accent : IBrush`, `Title`, `Value : string?` (nulo mostra "sem leitura" em itálico apagado);
  - `Unit`, `Sub`, `Spark : IReadOnlyList<double?>?`, `SparkMin`, `SparkMax`, `Footer : object?` (para régua ou
    botões).

- [ ] **Passo 1:** escrever os testes.
  - `Points_EscalaFixa_NaoEstica`: `[50, 50]`, min 0, max 100, altura 60 dá y igual ao meio (30 ± margem 6).
  - `Points_ValorNulo_NaoViraZero`: `[10, null, 10]` não gera ponto no índice 1.
  - `Points_Vazio_DevolveVazio`.
- [ ] **Passo 2:** ver os testes falharem.
- [ ] **Passo 3:** implementar.
  - O `Tile` copia o `.qt` / `.q` dos modelos: canto 18, padding 16×18, número 52, unidade 18 apagada.
  - O `SparkLine` desenha uma polilinha de 2.5 px com ponta redonda, sem área pintada.
- [ ] **Passo 4:** os testes passam.
- [ ] **Passo 5:** commit `feat: quadro e linha do último minuto`.

### Tarefa 5: Dock e abas no lugar do menu lateral

**Arquivos:**
- Criar `src/AfsBench.App/ViewModels/Navigation.cs`.
- Modificar `ShellViewModel.cs`, `Views/ShellView.axaml(.cs)` e `App.axaml.cs`.
- Teste em `tests/AfsBench.App.Tests/ViewModelTests.cs`.

**Interfaces que gera:**
- `record NavTab(string Title, ObservableObject Page)`.
- `record NavArea(string Title, string IconKey, IReadOnlyList<NavTab> Tabs)`, com `bool HasTabs => Tabs.Count > 1`.
- `ShellViewModel.Areas : IReadOnlyList<NavArea>`, `SelectedArea`, `SelectedTab`, `CurrentPage`.
- `ShellViewModel.ShowDockLabels(double width) : bool`, que é `width >= 1500`.
- Saem `NavItems`, `SelectedNav`, `Side*`, `ToggleThemeCommand` e `ThemeButtonText`.
- O relatório vira `ReportMenuOpen` e os comandos `ReportCommand` e `GamesReportCommand` (o segundo chama o
  `GamesViewModel.ExportReportAsync` que já existe).

- [ ] **Passo 1:** escrever os testes.
  - `Areas_OrdemEAbas`: com todos os ViewModels, as áreas são Início, Hardware, Testes, Benchmarks, Jogos e
    Ferramentas. As abas de Hardware são Peças, Sensores e Placa de vídeo. Testes tem Ao vivo e Memória RAM.
    Benchmarks tem Benchmarks e Resultados. Jogos tem Agora, Overlay, Histórico, Biblioteca e FPS esperado.
    Ferramentas tem Otimização, Rede, Programas, Drivers e Overclock na BIOS.
  - `Areas_Inicio_SemAbas`: `Areas[0].HasTabs == false`.
  - `Areas_BateriaSoComBateria`: Bateria entra em Hardware só com `BatteryViewModel`.
  - `Areas_SemGpu_SemAbaPlacaDeVideo`.
  - `ShowDockLabels_1366_EscondeNomes`.
  - Os testes atuais de relatório continuam passando.
- [ ] **Passo 2:** ver os testes falharem.
- [ ] **Passo 3:** implementar.
  - Overlay e Agora: as abas de Jogos hoje vivem dentro do `GamesView`. O `GamesViewModel` já tem `ShowTabCommand`;
    a aba ativa da área Jogos passa a vir do Shell, e o `GamesView` mostra só a parte da aba pedida.
  - **Dock:** como no modelo `docs/design-salvo/navegacao/dock-modelo-C.html`.
    - Pílula clara no item ativo.
    - Ícones do pincel (abre a gaveta da Tarefa 6) e do relatório (abre o menu Relatório completo / Relatório de
      jogos).
  - **Topo:** título da área e as abas em `ListBox.pills`.
  - **Avisos:** os avisos de administrador e PawnIO continuam no topo, como faixa.
- [ ] **Passo 4:** os testes passam e o build passa.
- [ ] **Passo 5:** commit `feat: navegação por dock embaixo e abas em pílula`.

### Tarefa 6: Painel de Configurações

**Arquivos:**
- Criar `ViewModels/SettingsPanelViewModel.cs`, `Views/SettingsPanel.axaml(.cs)` e `Controls/Drawer.axaml(.cs)`.
- Modificar `ShellViewModel.cs` e `App.axaml.cs`.
- Teste em `tests/AfsBench.App.Tests/SettingsPanelTests.cs`.

**Interfaces que usa:** `ThemeManager.Apply` (Tarefa 2) e `AppSettings` (Tarefa 1).

**Interfaces que gera:**
- `Drawer : ContentControl`, com `IsOpen` e o evento `Dismissed` (clicar fora, X ou Esc). Abre pela direita, com
  580 de largura, sobre um véu escuro. Vai ser reusado na Biblioteca.
- `SettingsPanelViewModel(AppSettings current, Action<string,string> preview, Action<AppSettings> save)`, com:
  - `Mode` ("escuro", "claro" ou "sistema");
  - `Ambiente`, `Choose(string ambiente)`, `SetMode(string)`;
  - `ApplyCommand`, `CancelCommand`, `Tab` ("aparencia", "geral", "teclas" ou "avisos").
- **Abas:**
  - Geral: intervalo de leitura e avisos de dispositivo USB (`DeviceToasts`);
  - Teclas: `CaptureKey` e `OverlayKey` (a lógica de captura de tecla do `GamesViewModel` é movida para cá);
  - Avisos: componentes protegidos (`ProtectedComponentIds`).

- [ ] **Passo 1:** escrever os testes.
  - `Choose_AplicaPrevia_SemSalvar`: chamar `preview` com ("vidro", "escuro") sem chamar `save`.
  - `Cancel_VoltaAoDeAntes`: depois de `Choose("papel")` e `SetMode("claro")`, o `Cancel` chama `preview` com o
    ambiente e o modo do começo e não salva.
  - `Apply_Salva`: `save` recebe `Ambiente = "papel"`.
  - `Dismissed_ContaComoCancelar`.
- [ ] **Passo 2:** ver os testes falharem.
- [ ] **Passo 3:** implementar.
  - Copiar `docs/design-salvo/aparencia/painel-configuracoes.html`.
  - Modo em segmento Escuro / Claro / Igual ao Windows.
  - 5 cartões com mini prévia: um retângulo do fundo com 3 blocos nas cores do ambiente.
  - Aplicar e Cancelar embaixo.
  - O fundo da gaveta é opaco (`Afs.Card` sem transparência, mesmo no Vidro).
- [ ] **Passo 4:** os testes passam.
- [ ] **Passo 5:** commit `feat: painel de Configurações com prévia ao vivo dos ambientes`.

### Tarefa 7: Desenhos das peças (processador, memória, placa de vídeo, disco)

**Arquivos:**
- Criar `src/AfsBench.Core/Presentation/PartArtSpec.cs`.
- Criar `src/AfsBench.App/Controls/Art/{CpuArt,RamArt,GpuArt,DiskArt}.cs`.
- Teste em `tests/AfsBench.Core.Tests/PartArtSpecTests.cs`.

**Interfaces que gera:**
- `record CpuArtSpec(string Brand, string Model, CpuStyle Style)`, com `enum CpuStyle { Aluminio, IntelCore, Ryzen, Generico }`.
  - `static CpuArtSpec PartArtSpec.Cpu(string? name)`: Xeon é `Aluminio` com `Brand "XEON"`, Core é `IntelCore`,
    Ryzen é `Ryzen`, o resto é `Generico`.
- `record GpuArtSpec(string Label, GpuVendor Vendor, int Fans, bool Integrated)`.
  - `static GpuArtSpec PartArtSpec.Gpu(string? name, long? vramBytes)`: integrada quando o nome tem "Graphics",
    "Iris", "UHD", "Vega" ou "Radeon(TM) Graphics", ou quando não há VRAM dedicada. Tem 2 ventoinhas por padrão e 3
    em "4080", "4090", "5080", "5090", "7900".
- `record RamArtSpec(IReadOnlyList<string> Labels, bool SoDimm)`.
- `record DiskArtSpec(bool HasHdd, bool HasSsd, bool HasNvme)`.
- Controles `CpuArt`, `RamArt`, `GpuArt` e `DiskArt`, com propriedade `Spec`, `Accent` e `Spinning` (só GpuArt).
  São desenhados com `DrawingContext` a partir do SVG de `art_parts`, que está dentro de
  `docs/design-salvo/benchmarks/benchmarks-C.html`:
  - Xeon todo em alumínio;
  - memória preta com dissipador grafite e um filete da cor;
  - GPU com 9 pás lisas que giram quando `Spinning`, sem a risca laranja;
  - HD aberto e SSD SATA com os conectores na borda curta.

- [ ] **Passo 1:** escrever os testes.
  - `Cpu_Xeon_Aluminio` ("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz" dá `Aluminio` e `Model "E5-2667 v4"`).
  - `Cpu_Ryzen`.
  - `Gpu_Rtx5060_DuasVentoinhas`.
  - `Gpu_IrisXe_Integrada`.
  - `Gpu_SemNome_Generica`.
- [ ] **Passo 2:** ver os testes falharem.
- [ ] **Passo 3:** implementar as specs e os 4 controles.
- [ ] **Passo 4:** os testes passam. Para conferir o visual, abrir uma janela de teste (`AFSBENCH_ARTPREVIEW=1`, só
  em Debug) com os 4 desenhos lado a lado e comparar com o modelo.
- [ ] **Passo 5:** commit `feat: desenhos de processador, memória, placa de vídeo e disco`.

---

## Fase 2: Dados novos do hardware (só leitura)

### Tarefa 8: Leitor do layout da máquina

**Arquivos:**
- Criar `src/AfsBench.Core/Hardware/MachineLayout.cs` e `src/AfsBench.Windows/Inventory/MachineLayoutProbe.cs`.
- Testes em `tests/AfsBench.Core.Tests/MachineLayoutTests.cs` e `tests/AfsBench.Windows.Tests/MachineLayoutProbeTests.cs`.

**Interfaces que gera:**
- `record MachineLayout`, com:
  - `int? MemorySlots`, `bool IsLaptop`, `PcieLink? Gpu`, `IReadOnlyList<PcieLink> ExtraCards`;
  - `int M2Used`, `int? M2Total`, `int SataUsed`, `int Usb3InUse`, `int Usb2InUse`, `bool? UsbSpeedKnown`;
  - `NetLink? Network`, `IReadOnlyList<MonitorLink> Monitors`;
  - `DateTime? InstalledAt`, `DateTime? BootAt`, `bool? Uefi`, `bool? SecureBoot`, `string? Tpm`.
- `record PcieLink(string Name, int? Current, int? Max)`.
- `record MonitorLink(string Name, string Connection, int NowHz, int? MaxHz, bool Internal)`.
- `record NetLink(string Name, bool Wired, long? SpeedBps)`.
- `static string MachineLayout.ConnectionName(int videoOutputTechnology, IReadOnlyList<string> gpuOutputs)`:
  - 10 → "DisplayPort", 5 → "HDMI", 4 → "DVI", negativo → "Interna";
  - se o tipo não está nas saídas da GPU (adaptador), devolve a primeira saída da GPU em que cabe um adaptador,
    na ordem DisplayPort, HDMI.
- `static bool MachineLayout.IsLaptopChassis(IEnumerable<int> chassisTypes)`: verdadeiro para 8, 9, 10, 14, 30, 31
  e 32.
- `MachineLayoutProbe.Read() : MachineLayout`. Cada parte é lida num try separado; se falhar, fica nula e não derruba
  as outras. As fontes:
  - `Win32_PhysicalMemoryArray.MemoryDevices`;
  - `DEVPKEY_PciDevice_CurrentLinkWidth` e `MaxLinkWidth` via SetupAPI;
  - `WmiMonitorConnectionParams` (root\wmi);
  - `Win32_OperatingSystem` (`InstallDate`, `LastBootUpTime`);
  - `Win32_SystemEnclosure`;
  - `Confirm-SecureBootUEFI` equivale à chave `HKLM\SYSTEM\CurrentControlSet\Control\SecureBoot\State\UEFISecureBootEnabled`
    (leitura);
  - `Win32_Tpm` (root\cimv2\security\microsofttpm);
  - USB: `Win32_PnPEntity` com `USB\` e o hub pai 3.x ou 2.0;
  - rede física: `Get-NetAdapter` equivale a `MSFT_NetAdapter` com `Virtual = false` e sem nome contendo
    "Radmin", "WARP", "VPN" ou "TAP".

- [ ] **Passo 1:** escrever os testes no Core.
  - `ConnectionName_DviNaRtx5060_ViraDisplayPort`: `(4, ["HDMI","DisplayPort"])` dá "DisplayPort".
  - `ConnectionName_Hdmi`.
  - `ConnectionName_Interna`.
  - `IsLaptopChassis_Desktop3_Falso`.
  - `IsLaptopChassis_Notebook10_Verdadeiro`.
- [ ] **Passo 2:** escrever no Windows o teste `Read_NaoLanca`: `Read()` devolve um objeto (em CI pode vir tudo nulo).
- [ ] **Passo 3:** ver os testes falharem, implementar e ver passarem.
- [ ] **Passo 4:** ligar no `App.axaml.cs` como `Lazy<MachineLayout>`, lido em segundo plano na abertura e relido a
  cada 30 s para USB e rede.
- [ ] **Passo 5:** commit `feat: leitura do layout da máquina para os desenhos`.

---

## Fase 3: Telas

Todas as tarefas desta fase seguem o mesmo molde:
- abrir o HTML de referência e reproduzir medidas, cores (pelas chaves `Afs.*`) e textos exatamente;
- trocar a View inteira;
- manter os bindings e comandos que já existem;
- escrever teste só para a lógica nova (listada em cada tarefa);
- build e testes passando;
- conferir em 1920 e 1366;
- commit.

### Tarefa 9: Início (Resumo, Modelo A) e as redes
**Referência:** `docs/design-salvo/inicio/modelo-A.html`.

**Arquivos:**
- Criar `Controls/Art/MotherboardArt.cs`, `Controls/Art/LaptopArt.cs` e `src/AfsBench.Core/Social/SocialLinks.cs`.
- Modificar `Views/OverviewView.axaml` e `ViewModels/OverviewViewModel.cs`.

**Interfaces que gera:**
- `static class SocialLinks`, com:
  - `IReadOnlyList<(string Name, string IconKey, Uri Url)> All`:
    - ("Twitch", "Icon.twitch", https://www.twitch.tv/afslucas);
    - ("YouTube", "Icon.youtube", https://www.youtube.com/c/@aflucas);
    - ("TikTok", "Icon.tiktok", https://www.tiktok.com/@afslucas);
  - `bool IsAllowed(Uri u)`: `https` e o endereço é um destes três.
- `OverviewViewModel.OpenSocialCommand(string name)`: abre pelo navegador padrão. Usar o mesmo jeito do `RevealFile`
  (sem herdar administrador); nunca `Process.Start` de texto livre.
- `MotherboardArt` desenha a partir de `MachineLayout` + inventário:
  - soquete com marca e modelo;
  - DIMM acesos ou vazios;
  - GPU no x16 com a etiqueta da largura atual (sem placa se não houver dedicada);
  - x1 e x4 extras;
  - M.2 livre ou ocupado;
  - SATA acesos;
  - painel traseiro com USB 3 azul e 2 branco acesos em ordem;
  - LED do RJ45;
  - 24 pinos e EPS 8 pinos com cabos;
  - chipset, chip da BIOS e áudio.
- `LaptopArt`:
  - tela com a resolução e os Hz;
  - adesivo do processador, e adesivo NVIDIA só com dedicada;
  - portas laterais e LED de carga.

**O que a tela tem:**
- **Topo:** "Início", selo "Tudo tranquilo" e os três ícones das redes, 34×34 com dica do nome. Os botões de atalho
  do modelo não entram.
- **Linha 1:** Processador, Memória (pentes por slot e simulador 2/4/8) e Placa de vídeo (6 quadros).
- **Linha 2:**
  - placa-mãe desenhada com a ficha, "Conectado agora" e a dica de canais;
  - Monitores;
  - Discos;
  - Sistema.
- **Notebook:** usa o `LaptopArt`. A integrada mostra uso, clock e "da RAM em uso", e a bateria vai no Sistema.

**Testes (Core):**
- `SocialLinks_SoOsTres`;
- `SocialLinks_HttpNaoPassa`;
- `SocialLinks_OutroSiteNaoPassa`.

**Commit:** `feat: Início com a placa-mãe desenhada e as redes do Lucas`.

### Tarefa 10: Hardware > Peças
**Referência:** `docs/design-salvo/hardware/pecas-todas-fichas.html`.

**Arquivos:**
- Criar `src/AfsBench.Core/Hardware/PartWarnings.cs`.
- Modificar `Views/HardwareView.axaml` e `ViewModels/HardwareViewModel.cs`.

**Interfaces que gera:**
- `static IReadOnlyList<string> PartWarnings.HotValues(HardwareInventory inv, MachineLayout layout)`: chaves dos
  valores pintados de laranja, com estes casos:
  - "ram.speed" quando a velocidade em uso é menor que a nominal;
  - "gpu.pcie" quando `Current < Max`;
  - "monitor.hz:<nome>" quando agora é menor que o máximo;
  - "disk.free:<letra>" quando a unidade tem menos de 10% livre.

**O que a tela tem:** 4 colunas.
- Coluna 1: Processador e Rede.
- Coluna 2: Placa de vídeo e Sistema.
- Coluna 3: Memória e Monitores.
- Coluna 4: Discos e Placa-mãe.

Cada cartão tem desenho pequeno e ficha em partes. Os botões Copiar ficha e Ler de novo (o `AnalyzeCommand` de hoje)
ficam no topo.

**Testes:** `HotValues_Ram2400de3200_Avisa`, `HotValues_Pcie8de16_Avisa`, `HotValues_DiscoCom31de465_Avisa` e
`HotValues_TudoOk_Vazio`.

**Commit:** `feat: Peças com todas as fichas juntas e avisos em laranja`.

### Tarefa 11: Hardware > Sensores
**Referência:** `docs/design-salvo/hardware/sensores-por-peca.html`.

**Interfaces que gera:**
- `enum SensorKind { Temperatura, Clock, Uso, Energia, Ventoinha, Tensao }`.
- `static SensorKind SensorKinds.Of(string unit, string name)` em `AfsBench.Core/Sensors/`:
  - "°C" é Temperatura;
  - "MHz" e "GHz" são Clock;
  - "%" e "GB" são Uso;
  - "W" é Energia;
  - "rpm" é Ventoinha;
  - "V" é Tensão.
- `SensorRowViewModel` ganha `Min`, `Max` e `Kind`. O `SensorsViewModel` ganha `ResetMinMaxCommand` e `Search`.

**O que a tela tem:**
- 3 colunas: Processador | Placa de vídeo e Discos | Placa-mãe, Memória e Rede.
- Cada cartão tem as leituras separadas por tipo e as colunas agora, mín. e máx.
- "sem leitura" em itálico quando não há valor.

**Testes:** `Of_Celsius_Temperatura`, `Of_Rpm_Ventoinha` e `MinMax_AtualizaEZera`.

**Commit:** `feat: Sensores por peça com mínimo e máximo`.

### Tarefa 12: Hardware > Placa de vídeo
**Referência:** `docs/design-salvo/placa-video/placa-video-deslizante.html`.

**O que a tela tem:**
- Desenho (`GpuArt` girando) e ficha à esquerda.
- 6 `Tile` ao vivo.
- Perfis num seletor deslizante com 4 paradas, a partir dos perfis que o `GpuTuningViewModel` já tem. O "Parrudo"
  fica apagado com a dica "não disponível nesta placa" quando o limite máximo é igual ao padrão.
- 4 quadros de efeito.
- Gráfico do consumo dos últimos 2 minutos com a linha tracejada do limite do perfil.
- Botões Aplicar e Voltar ao padrão.

**Teste (App):** `Perfis_ParrudoIndisponivel_QuandoMaxIgualPadrao`.

**Commit:** `feat: Placa de vídeo com seletor deslizante de perfil`.

### Tarefa 13: Testes > Ao vivo
**Referência:** `docs/design-salvo/testes/testes-ao-vivo-quadros.html`.

**O que a tela tem:**
- Lista de testes à esquerda, por nível, com ícone da peça e tempo.
- Topo com o nível, o nome, a barra por etapas, o tempo que falta grande e Parar.
- Faixa verde de limite.
- 9 `Tile`:
  - temperaturas com régua até o limite;
  - FPS;
  - usos;
  - clock da placa;
  - consumos;
  - clock do processador.
- As linhas do último minuto usam escala fixa: temperatura 30 a 100, uso 0 a 105, FPS 0 a 300, consumo 0 a 160,
  clock da GPU 0 a 3200 e da CPU 0 a 4.

**Teste (App):** `UltimoMinuto_GuardaSo60Segundos`.

**Commit:** `feat: Testes ao vivo com quadros`.

### Tarefa 14: Testes > Memória RAM
**Referência:** `docs/design-salvo/testes/memoria-quadros.html`.

**O que a tela tem:**
- À esquerda: `RamArt`, slot por slot (com A1 vazio tracejado e o aviso em laranja quando roda abaixo), total, livre
  para o teste e o último teste completo.
- À direita: topo com progresso, erros e Parar, e 6 quadros (erros, conferido, falta, passada, padrão, velocidade).
- A "Velocidade da RAM" sai desta tela (vai para a Tarefa 15).

**Commit:** `feat: Memória RAM com os pentes e os quadros do teste`.

### Tarefa 15: Banda e Latência como benchmarks; estabilidade sem limite

**Arquivos:**
- `src/AfsBench.Core/Benchmarks/Benchmark.cs` e `src/AfsBench.Core/Testing/StabilityMilestones.cs`.
- Os runners que já existem.
- Testes no Core.

**Interfaces que gera:**
- `BenchmarkPart.Memoria`.
- `BenchmarkCatalog.RamBandwidth` ("ram-banda-v1", "Memória: banda", unidade "GB/s").
- `BenchmarkCatalog.RamLatency` ("ram-latencia-v1", "Memória: latência", "ns", `LowerIsBetter: true`).
- Os dois rodam a medição de velocidade que já existe hoje no `MemoryViewModel`.
- `static (int Reached, string Label) StabilityMilestones.Level(TimeSpan ran)`, com os marcos 10 ("o básico passou"),
  30 ("estável") e 60 ("peça usada confirmada").
- Texto fixo: "30 minutos sem nenhum problema = peça estável. Para peça usada, vale deixar 1 hora."
- **Estabilidade sem limite:** é um `BenchmarkDefinition` especial com `Open: true`, que usa o motor dos testes de
  estresse (CPU e GPU) até Parar. Grava "N min sem problema", a máxima e os erros no histórico de benchmarks.
- **Estabilidade da memória:** chama o teste completo de Testes > Memória RAM (12 min) e grava o resultado.

**Testes:**
- `Level_42min_Estavel`;
- `Level_5min_PoucoTempo`;
- `Catalog_TemBandaELatencia`;
- `Latencia_MenorEMelhor`.

**Commit:** `feat: banda e latência da memória como benchmarks e estabilidade sem limite de tempo`.

### Tarefa 16: Benchmarks
**Referência:** `docs/design-salvo/benchmarks/benchmarks-C.html`.

**O que a tela tem:**
- Herói com o desenho grande da peça, a ficha e 4 miniaturas (Processador, Memória, Placa de vídeo, Disco).
- Linhas de teste com nome, nota grande, histórico em linha, variação e Rodar.
- "Rodar os N testes de nota", que não inclui a estabilidade.
- Linha de estabilidade com marcos e "Iniciar".
- Seletores de unidade e de tamanho no Disco.

**Commit:** `feat: Benchmarks com desenho grande e testes por peça`.

### Tarefa 17: Benchmarks > Resultados
**Referência:** `docs/design-salvo/resultados/resultados-destaque.html`.

**Interfaces que gera:** `BundleComparison.Compare` passa a gerar duas linhas por jogo, "FPS médio" e "1% mais
baixo". O `CompareLine.Change` com 3% já existe.

**O que a tela tem:**
- Topo com as duas situações, as peças de cada uma e a peça que mudou em amarelo.
- Botão de inverter.
- Exportar e Importar no topo.
- Tabela em duas colunas, por peça e jogos, com linha verde ou vermelha quando muda e apagada quando é igual.

**Teste (Core):** `Compare_Jogo_TemLinhaDe1PorCentoBaixo`.

**Commit:** `feat: Resultados lado a lado com destaque`.

### Tarefa 18: Jogos > Agora
**Referência:** `docs/design-salvo/jogos/agora-quadros.html`.

**O que a tela tem:**
- Faixa com a capa (a `GameArt` que já existe), o nome, o tempo, Gravar e a tecla.
- Aviso de gargalo.
- Quadros:
  - FPS agora com a linha do último minuto, escala 150 a 400 ou a faixa do jogo;
  - médio, 1% mais baixo, mínimo e máximo;
  - thread mais usada, uso da placa e temperaturas.
- Coluna "Ajustes deste jogo".

**Commit:** `feat: Jogos > Agora com quadros`.

### Tarefa 19: Jogos > Overlay e Histórico
**Referências:** `docs/design-salvo/jogos/overlay-decisao.md` e `historico-tabelas.html`.

**O que muda:** só o estilo.
- **Overlay:** a mesma galeria com 31 modelos, estrela de favorito, filtro e os ajustes de hoje.
- **Histórico:** as duas tabelas, com a capa pequena por linha, a anotação editável e o gargalo em etiqueta laranja.

**Commit:** `feat: Overlay e Histórico com o visual novo`.

### Tarefa 20: Jogos > Biblioteca
**Referência:** `docs/design-salvo/jogos/biblioteca-capas.html`.

**O que a tela tem:**
- Grade de capas 2:3 com o FPS médio no canto e a etiqueta "perfil".
- Passando o mouse aparecem Jogar e Perfil.
- Filtros por loja (a partir de `LibraryRow.Store`) e busca.
- Chaves Overlay ao jogar e Modo jogo ao jogar.
- "Adicionar jogo" como a última capa.
- O editor de perfil (o `LaunchProfileEditor` que já existe) dentro do `Drawer` da Tarefa 6.

**Teste (App):** `Filtro_PorLoja`.

**Commit:** `feat: Biblioteca de capas com perfil em gaveta`.

### Tarefa 21: Jogos > FPS esperado
**Referência:** `docs/design-salvo/jogos/fps-esperado-capas-e-tabela.html`.

**Interfaces que gera:** `EstimateViewModel.View` ("capas" ou "tabela", guardado nas configurações como
`AppSettings.EstimateView`) e `MonitorHz : int?`, que vem de `MachineLayout.Monitors` principal.

**O que a tela tem:**
- Coluna "Simular com", com os desenhos, a régua de quem segura o FPS e os ajustes.
- Visão de capas (padrão) com o FPS grande e a etiqueta de origem.
- Botão Capas / Tabela.
- Tabela com barra e risco nos Hz do monitor.
- Banco de FPS num menu no topo.

**Teste (App):** `View_PadraoCapas_ETrocaETrocaDeVolta`.

**Commit:** `feat: FPS esperado em capas com troca para a tabela`.

### Tarefa 22: Ferramentas > Otimização
**Referência:** `docs/design-salvo/ferramentas/otimizacao-quadros.html`.

**O que a tela tem:**
- Quadro grande do modo jogo (botão de energia, frase e botão).
- Quadros:
  - Ajustes do modo jogo;
  - Fechar ao ligar, com "nunca fecha";
  - Placa de vídeo (HAGS), com "precisa reiniciar";
  - Memória em espera, com barra;
  - Abrem com o Windows.

Não testar no PC do Lucas.

**Commit:** `feat: Otimização em quadros`.

### Tarefa 23: Ferramentas > Rede
**Referência:** `docs/design-salvo/ferramentas/rede-veredito.html`.

**Interfaces que gera:** `static (bool Ok, string Title, string Detail) NetworkVerdict.From(ConnectionResult r)` em
`AfsBench.Core/Network/`, com estas regras:
- **Ok:** ping até 40 ms, perda 0% e upload de 8 Mb/s ou mais. O título é "Aguenta jogo e live juntos".
- **Upload abaixo de 8:** "A live pode travar: o upload é baixo".
- **Perda acima de 0:** "A conexão perde pacotes".
- **Ping com internet cheia acima de +30 ms:** entra no detalhe a frase "O único ponto: o ping sobe N ms quando
  alguém baixa algo pesado na mesma rede."

**Testes:** `Verdict_ConexaoBoa_Ok`, `Verdict_UploadBaixo_NaoOk`, `Verdict_Bufferbloat_EntraNoDetalhe`.

**O que a tela tem:** veredito, 6 quadros, DNS e rota com o salto do pulo em laranja (o maior aumento entre saltos).
Não testar o DNS no PC do Lucas.

**Commit:** `feat: Rede com veredito para live`.

### Tarefa 24: Ferramentas > Programas
**Referências:** `docs/design-salvo/ferramentas/programas-abas.html` e `programas-decisao.md`.

**Arquivos:** `src/AfsBench.Windows/Apps/Winget.cs`, `src/AfsBench.App/Assets/AppIcons/`, `Views/AppsView.axaml` e
`ViewModels/AppsViewModel.cs`.

**Interfaces que gera:**
- **Catálogo:**
  - categorias novas "Dev" e "Antes e depois de formatar";
  - itens "Firefox Developer Edition" e "WhatsApp";
  - toda a lista do `programas-decisao.md`.
- **IDs do winget:** conferir cada um com `winget show --id <id> --exact` (só lê). O que não existir no winget sai da
  lista, e isso é anotado no commit.
- `CatalogApp.IconKey`: nome do PNG embutido em `Assets/AppIcons`, 64×64, vindo do Simple Icons (CC0) e pego uma
  vez. O arquivo `Assets/AppIcons/LICENSE.txt` guarda a origem.
- **Ícone do programa instalado:** vem do .exe (a `GameArt.Icon` que já existe), e é a primeira opção.
- `AppsViewModel.Tab` ("instalar" ou "atualizar") e `UpdatesCount`.

**Testes (Windows):**
- `Catalog_TemDevEFormatar`;
- `Catalog_IdsUnicos`;
- `Catalog_TodoIconKeyExiste` (confere os arquivos).

**O que a tela tem:**
- Abas Instalar / Atualizar (N).
- Lista em 5 colunas por categoria, com ícone, caixa e selo "instalado".
- Busca no winget.
- Faixa do driver de vídeo.

Não rodar instalação nem atualização no PC do Lucas.

**Commit:** `feat: Programas com abas, ícones e as categorias Dev e Antes e depois de formatar`.

### Tarefa 25: Ferramentas > Drivers
**Referência:** `docs/design-salvo/ferramentas/drivers-video-destaque.html`.

**O que a tela tem:**
- Driver de vídeo grande no topo, com `GpuArt`, instalado → mais novo, segmento Game Ready / Studio, Instalar,
  Verificar e Site oficial.
- Quadros Placa-mãe, Windows Update e Cópia de segurança, com a data da última cópia.
- Lista dos instalados com etiqueta de assinatura.

Não instalar nada no PC do Lucas.

**Commit:** `feat: Drivers com a placa de vídeo em destaque`.

### Tarefa 26: Ferramentas > Overclock na BIOS
**Referência:** `docs/design-salvo/ferramentas/overclock-quadros.html`.

**Interfaces que gera:** `OcGuideResult.Level : OcLevel` (`Nenhum`, `Limitado`, `Bom`, `Livre`), calculado em
`OcGuide.Build` a partir dos `Checks`:
- nenhum sim é `Nenhum`;
- só memória e energia é `Limitado`;
- multiplicador sim é `Bom`;
- multiplicador e memória livres é `Livre`.

**O que a tela tem:**
- Quadros do veredito com a barra de 4 níveis, do Processador e da Placa-mãe.
- "O que dá e o que não dá", com o aviso fixo no fim, em texto pequeno apagado:
  "Overclock é por sua conta e risco. Os passos são só orientação: o AfsBench e quem o fez não se responsabilizam por
  defeito, perda de garantia ou dado perdido."
- Passo a passo com o caminho da BIOS em fonte mono.

**Testes:** `Level_XeonX99_Limitado` e `Level_KnaZ_Bom`.

**Commit:** `feat: Overclock na BIOS em quadros com aviso de conta e risco`.

### Tarefa 27: Hardware > Bateria (só notebook)
Segue o estilo de Sensores: um cartão com saúde, capacidade, ciclos, carga, se está na tomada e o tempo estimado, a
partir do `BatteryViewModel` que já existe.

**Commit:** `feat: Bateria com o visual novo`.

---

## Fase 4: Acabamento

### Tarefa 28: Relatórios com o visual novo
`relatorio.html` e `relatorio-jogos.html` usam as cores do ambiente "Noite azul" escuro e a fonte Onest embutida em
base64 no próprio HTML. A estrutura não muda.

**Teste:** os testes de `ReportBuilder` que já existem passam.

**Commit:** `feat: relatórios com as cores do visual novo`.

### Tarefa 29: Limpeza
- Apagar `Theme/Provisional.axaml`, as chaves de pincel antigas, os glifos Segoe MDL2 e os estilos do menu lateral.
- Procurar "—" em `src/**/*.axaml` e `src/**/*.cs` (textos da tela) e trocar por ":" ou "-".
- Procurar rótulo em caixa alta (`Text="[A-ZÁÉÍÓÚÇÃÕ ]{4,}"`) e trocar por frase normal.

**Teste:** `Textos_SemTravessao` em `ResourceTests` (lê os `.axaml` e falha se achar "—").

**Commit:** `chore: tira o visual antigo e os travessões`.

### Tarefa 30: Conferência final
- Abrir cada tela em 1920×1040, 1600×900 e 1366×768, nos 5 ambientes × claro/escuro.
- Conferir com os HTML de referência e corrigir cortes e alinhamentos.
- Conferir o PC sem PawnIO (rodar sem administrador): tudo mostra "sem leitura" sem travar.
- Rodar `dotnet test` com tudo passando e anotar a quantidade.
- Não publicar. Avisar o Lucas que está pronto para ele publicar com o AfsBench fechado.

**Commit:** `chore: ajustes finais do rework visual`.

---

## Ordem e paralelismo
- **Fase 1 em série:** 1 → 2 → 3 → 4 → 5 → 6, e a 7 depois da 3.
- **Fase 2** (Tarefa 8) depois da 1, em paralelo com a 2 a 7.
- **Fase 3:** depois da 5, 6 e 7. As telas são independentes entre si (arquivos diferentes), exceto:
  - 15 antes de 16;
  - 8 antes de 9, 10 e 21;
  - 6 antes de 20.
- **Fase 4:** no fim.
