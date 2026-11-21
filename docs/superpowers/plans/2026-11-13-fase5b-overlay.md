# AfsBench - Fase 5B (Overlay: motor e os 4 primeiros modelos) - Plano

> **Para agentes:** SUB-SKILL OBRIGATÓRIA: usar superpowers:subagent-driven-development (recomendado) ou superpowers:executing-plans, tarefa por tarefa. Os passos usam caixas (`- [ ]`) para acompanhar.

**Objetivo:** overlay por cima do jogo, ligado por um clique na aba Jogos, com seletor (favoritos, cor, canto, tamanho, ventoinhas) e os modelos 3 (Vidro arredondado), 26 (Vidro com a placa), 1 (Painel grande) e 2 (Painel com aviso).

**Arquitetura:** o Core monta um `OverlayData` (números já escolhidos dos sensores + estado do jogo da fase 5A) e anima as ventoinhas (`FanAnimator`, física pura). O App tem um `OverlayViewModel` que transforma os dados em textos de largura fixa e uma janela Avalonia transparente, sem bordas, sempre no topo, que deixa o clique passar (estilos Win32 aplicados pelo `AfsBench.Windows`). Cada modelo é um `DataTemplate`; a placa desenhada é um controle (`GpuCard`) reaproveitado nos modelos que a mostram.

**Tecnologia:** C# .NET 10, Avalonia 12.1.6 (`WindowDecorations`, `TransparencyLevelHint`, `Topmost`, `TryGetPlatformHandle`), CommunityToolkit.Mvvm, xUnit v3, Win32 (`SetWindowLongPtr`, `MonitorFromWindow`).

**Spec:** `docs/superpowers/specs/2026-11-13-jogos-overlay-design.md` (itens 5.5, 5.7 e 5.8; etapa 3 da ordem de entrega). Visual: `docs/superpowers/specs/anexos/2026-11-13-overlay-modelos.html` (modelos 1, 2, 3 e 26). Gargalo e avisos ficam para a 5C.

## Restrições globais

- PT-BR, sem travessão (traço longo); termos técnicos em inglês.
- Nada entra no jogo: janela própria com `WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`, sempre no topo, fora da barra de tarefas e do Alt+Tab.
- Overlay ligado só aparece com jogo ativo (ou na prévia de 10 s); sem jogo, a janela fica escondida e a animação para.
- Atualização dos números: 2 vezes por segundo (junto com o `GameTracker.Updated`). Animação das ventoinhas: no máximo **30 quadros por segundo**, parada quando o overlay está escondido ou o modo é Desligado.
- Sensor ausente: o campo mostra "-" (nunca 0). Consumo da CPU "não confiável" (fase 2) não aparece no overlay.
- Números com largura fixa: algarismos tabulares e `MinWidth` reservada; nada pode mudar de tamanho quando o valor muda.
- Canto: `SuperiorEsquerdo, SuperiorDireito, InferiorEsquerdo, InferiorDireito, TopoCentro, BaseCentro`; margem de **24 px** da borda da área útil do monitor do jogo. Escala de **0,5 a 2,0** (padrão 1,0).
- Cores de destaque prontas: roxo `#B06BFF` (padrão), verde `#2CF58E`, azul `#29C8FF`, laranja `#FF8A1F`, rosa `#FF3D6E`; ou personalizada em hex `#RRGGBB`.
- Ventoinhas: inércia de `atual += (alvo - atual) * min(1, dt * 1,6)`; abaixo de 5 RPM com alvo 0 vira 0 (para de vez); ângulo `+= atual * 0,25 * dt` graus (mesmos números do mockup aprovado).
- Vidro sem desfoque de verdade: fundo escuro translúcido (o desfoque por trás de uma janela custa GPU do jogo e não funciona com cantos de 22 px).
- Nomes curtos das peças: "NVIDIA GeForce RTX 5060" vira "RTX 5060"; "AMD Radeon RX 580 Series" vira "RX 580"; "Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz" vira "XEON E5-2667 V4"; "AMD Ryzen 5 5500" vira "RYZEN 5 5500".

## Foco da revisão

1. **Jogo em outro monitor ou o monitor muda de resolução:** o overlay vai para o monitor onde está a janela do jogo e se reposiciona a cada atualização se o monitor ou a área mudarem. Teste em `OverlayPlacementTests` (Tarefa 3).
2. **Placa sem sensor de ventoinha (GT 710) ou só com %:** modo automático vira manual sozinho quando não há RPM nem %; com só %, mostra "45%". Teste em `OverlayDataTests` e `FanAnimatorTests` (Tarefas 1 e 2).
3. **Escala grande no canto inferior direito:** a janela nunca sai da área útil do monitor (se não couber, encosta na borda). Teste em `OverlayPlacementTests` (Tarefa 3).
4. **Settings editado à mão com valores inválidos** (escala 9, cor "roxo", estilo que não existe): volta ao padrão sem quebrar. Teste em `AppSettingsTests` (Tarefa 2).
5. **Clique no jogo com o overlay em cima:** o clique passa para o jogo. Verificação manual da Tarefa 7 (não dá para testar sem o jogo); a Tarefa 3 testa que os estilos Win32 ficam aplicados.

---

### Tarefa 1: Dados do overlay (`OverlayData`)

**Arquivos:** criar `src/AfsBench.Core/Games/OverlayData.cs`; modificar `src/AfsBench.Core/Testing/SensorPicker.cs`; teste `tests/AfsBench.Core.Tests/Games/OverlayDataTests.cs`.

**Interfaces:**
- Consome: `LiveGameState`, `FpsSummary` (5A), `SensorSnapshot`, `SensorPicker`.
- Produz:
  - `SensorPicker.GpuFanRpm(s)` (GPU, `SensorKind.Fan`, maior valor), `SensorPicker.GpuFanPercent(s)` (GPU, `SensorKind.Other`, unidade "%", nome contém "Fan"), `SensorPicker.RamUsedGb(s)` (componente "/ram", `SensorKind.Data`, nome "Memory Used").
  - `public sealed record OverlayData(string GpuName, string CpuName, double? Fps, double? FrameTimeMs, FpsSummary? Stats, TimeSpan? Recording, double? GpuTemp, double? GpuLoad, double? GpuPower, double? GpuClock, double? FanRpm, double? FanPercent, double? CpuTemp, double? CpuLoad, double? CpuClockGhz, double? RamUsedGb, double? VramUsedGb)`.
  - `public static class OverlayDataBuilder { public static OverlayData Build(SensorSnapshot? s, LiveGameState live, string? gpuName, string? cpuName); public static string ShortGpu(string? name); public static string ShortCpu(string? name); public static OverlayData Sample { get; } }` (`Sample` = números do mockup: 142 FPS, 97/131/168, 1% 88, 74 °C, 98%, 145 W, 2580 MHz, 1450 RPM, CPU 58 °C 41% 3,6 GHz, RAM 9,8 GB, VRAM 5,1 GB).
  - `Stats` = `live.Capture ?? live.Session`.

- [ ] **Passo 1: Testes que falham:** `ShortNames` (Theory com os 4 exemplos das Restrições, mais `null` => "GPU"/"CPU"); `Build_PicksSensorsAndCaptureFirst` (com captura, `Stats` é a da captura); `Build_MissingSensors_AreNull` (snapshot vazio => temperaturas null, nunca 0); `Build_FanPercentOnly` (só "GPU Fan" 45% => `FanRpm` null, `FanPercent` 45).
- [ ] **Passo 2: Rodar e ver falhar** (`dotnet test tests/AfsBench.Core.Tests --filter "FullyQualifiedName~OverlayDataTests"`).
- [ ] **Passo 3: Implementar.**
- [ ] **Passo 4: Rodar e ver passar.**
- [ ] **Passo 5: Commit** `feat: dados do overlay a partir dos sensores e do jogo`

---

### Tarefa 2: Ventoinhas animadas e configurações do overlay

**Arquivos:** criar `src/AfsBench.Core/Games/FanAnimator.cs`, `src/AfsBench.Core/Settings/OverlaySettings.cs`; modificar `src/AfsBench.Core/Settings/AppSettings.cs`; testes `tests/AfsBench.Core.Tests/Games/FanAnimatorTests.cs` e `tests/AfsBench.Core.Tests/Settings/AppSettingsTests.cs`.

**Interfaces:**
- Produz:
  - `public enum FanMode { Automatico, Manual, Desligado }`, `public enum OverlayCorner { SuperiorEsquerdo, SuperiorDireito, InferiorEsquerdo, InferiorDireito, TopoCentro, BaseCentro }`.
  - `public sealed record OverlaySettings { bool Enabled = false; string Style = "vidro"; IReadOnlyList<string> Favorites = ["vidro","vidro-placa","grande","medio"]; string Accent = "#B06BFF"; OverlayCorner Corner = SuperiorDireito; double Scale = 1.0; FanMode Fans = Automatico; int ManualFanPercent = 50; OverlaySettings Normalize(); }` (ids válidos em `OverlaySettings.Styles = ["vidro","vidro-placa","grande","medio"]`; estilo desconhecido vira "vidro"; favoritos desconhecidos somem; cor fora de `#RRGGBB` vira `#B06BFF`; escala presa em 0,5..2,0; manual preso em 0..100).
  - `AppSettings.Overlay { get; init; } = new()`, normalizado dentro de `AppSettings.Normalize()`.
  - `public sealed class FanAnimator { double Rpm { get; } double Angle { get; } bool Stopped { get; } void Step(double dtSeconds, double targetRpm); }` e `public static double FanAnimator.Target(FanMode mode, double? rpm, double? percent, int manualPercent)` (Automático: rpm; sem rpm, `percent * 30`; sem nenhum, como Manual. Manual: `manualPercent * 30`. Desligado: 0). `public static bool FanAnimator.HasSensor(double? rpm, double? percent)`.

- [ ] **Passo 1: Testes que falham:** `StopsCompletelyWithinFourSeconds` (1450 RPM, alvo 0, 120 passos de 1/30 s => `Rpm == 0`, `Stopped`, ângulo não muda mais); `SpeedsUpGradually` (de 0 a 1450: depois de 0,5 s ainda abaixo de 1000); `Target_AutoWithoutSensor_FallsBackToManual`; `Target_AutoPercentOnly_UsesPercent` (45% => 1350); `Target_Off_IsZero`; em `AppSettingsTests`: `Overlay_Normalize_FixesBadValues` (escala 9 => 2, cor "roxo" => "#B06BFF", estilo "xyz" => "vidro", favorito "xyz" removido, manual 300 => 100).
- [ ] **Passo 2: Rodar e ver falhar.**
- [ ] **Passo 3: Implementar.**
- [ ] **Passo 4: Rodar e ver passar** (todo `tests/AfsBench.Core.Tests`).
- [ ] **Passo 5: Commit** `feat: ventoinhas com inércia e configurações do overlay`

---

### Tarefa 3: Janela que deixa o clique passar e posição no monitor do jogo

**Arquivos:** criar `src/AfsBench.Core/Games/OverlayPlacement.cs`, `src/AfsBench.Windows/Games/OverlayNative.cs`; testes `tests/AfsBench.Core.Tests/Games/OverlayPlacementTests.cs`, `tests/AfsBench.Windows.Tests/Games/OverlayNativeTests.cs`.

**Interfaces:**
- Consome: `OverlayCorner` (Tarefa 2).
- Produz:
  - `public readonly record struct PixelRect(int X, int Y, int Width, int Height);`
  - `public static class OverlayPlacement { public const int Margin = 24; public static (int X, int Y) Position(PixelRect workArea, int width, int height, OverlayCorner corner); }` (sempre dentro da área útil; se não couber, encosta em X/Y da área).
  - `public static partial class OverlayNative { public static void MakeClickThrough(nint hwnd); public static bool IsClickThrough(nint hwnd); public static PixelRect? WorkAreaOfProcessWindow(int pid); public static PixelRect PrimaryWorkArea(); }`.

- [ ] **Passo 1: Testes que falham:** `Corners` (Theory: área 1920×1040 em (0,0), janela 400×300: superior direito => (1496, 24), base centro => (760, 716), etc.); `SecondMonitor_UsesItsOffset` (área em (1920,0) => X começa em 1944); `TooBig_StaysInside` (janela 2000×1200 => (0,0)); `MakeClickThrough_SetsStyles` (cria uma janela comum com `CreateWindowExW` no teste, aplica e confere `IsClickThrough`); `WorkArea_DeadPid_IsNull`.
- [ ] **Passo 2: Rodar e ver falhar.**
- [ ] **Passo 3: Implementar** (`GetWindowLongPtrW`/`SetWindowLongPtrW` com `GWL_EXSTYLE`, `SetWindowPos` com `HWND_TOPMOST`, `SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE`; área útil por `MonitorFromWindow` + `GetMonitorInfoW.rcWork`, janela do jogo como em `GameWindowInfo`).
- [ ] **Passo 4: Rodar e ver passar.**
- [ ] **Passo 5: Commit** `feat: posição do overlay no monitor do jogo e janela que não pega clique`

---

### Tarefa 4: `OverlayViewModel`

**Arquivos:** criar `src/AfsBench.App/ViewModels/OverlayViewModel.cs`; teste `tests/AfsBench.App.Tests/OverlayViewModelTests.cs`.

**Interfaces:**
- Consome: `OverlayData`, `OverlaySettings`, `FanAnimator` (Tarefas 1 e 2).
- Produz: `public sealed partial class OverlayViewModel : ObservableObject` com:
  - `void Apply(OverlayData d, OverlaySettings s)`;
  - textos: `GpuName, CpuName, Fps, FrameTime ("7,0 ms"), Min, Average, Max, Low, GpuTemp, GpuLoad, GpuPower, GpuClock, CpuTemp, CpuLoad, CpuClock ("3,6"), Ram ("9,8"), Vram ("5,1"), FanText ("1450", "45%", "PARADA", "GIRANDO")`, `RecordingText` ("● GRAVANDO 00:42" ou null);
  - barras: `GpuLoadFraction, GpuTempFraction (0..1, temperatura/100), CpuLoadFraction, RamFraction`;
  - `string Style`, `IBrush Accent`, `IBrush AccentGlow` (40% de opacidade), `double Scale`, `FanMode Fans`, `double FanTargetRpm`, `bool ShowFans` (falso em Desligado);
  - números ausentes viram "-".

- [ ] **Passo 1: Testes que falham:** `Formats_LikeTheMockup` (`OverlayDataBuilder.Sample` => Fps "142", Min "97", Average "131", Max "168", Low "88", GpuTemp "74", FrameTime "7,0 ms", Ram "9,8"); `Missing_ShowsDash`; `Recording_ShowsTimer`; `FanText_ZeroRpm_IsParada`; `FanText_Manual_IsGirando`; `FanText_PercentOnly`; `Accent_FromSettings` (`#2CF58E` => cor verde).
- [ ] **Passo 2: Rodar e ver falhar.**
- [ ] **Passo 3: Implementar.**
- [ ] **Passo 4: Rodar e ver passar.**
- [ ] **Passo 5: Commit** `feat: textos e cores do overlay`

---

### Tarefa 5: Janela do overlay, placa desenhada e os 4 modelos

**Arquivos:** criar `src/AfsBench.App/Overlay/OverlayWindow.axaml(.cs)`, `src/AfsBench.App/Overlay/GpuCard.axaml(.cs)`, `src/AfsBench.App/Overlay/Styles/VidroView.axaml(.cs)`, `VidroPlacaView`, `GrandeView`, `MedioView`; `src/AfsBench.App/Overlay/OverlayController.cs`.

**Interfaces:**
- Consome: `OverlayViewModel` (4), `OverlayNative`, `OverlayPlacement` (3), `FanAnimator` (2), `OverlayDataBuilder` (1), `GameTracker` e `SettingsStore`.
- Produz:
  - `OverlayWindow`: `WindowDecorations="None"`, `TransparencyLevelHint="Transparent"`, `Background="Transparent"`, `Topmost`, `ShowInTaskbar=False`, `ShowActivated=False`, `CanResize=False`, `SizeToContent="WidthAndHeight"`; ao abrir chama `OverlayNative.MakeClickThrough`; conteúdo escalado por `LayoutTransformControl` com `Scale`; `ContentControl` escolhe o modelo pelo `Style` (`vidro`, `vidro-placa`, `grande`, `medio`).
  - `GpuCard`: desenho da placa do mockup (carenagem prateada, 2 ventoinhas de 9 pás, contatos dourados) em `Path`/`Ellipse`; propriedade `TargetRpm`; um `DispatcherTimer` de 33 ms passa `FanAnimator.Step` e gira as duas ventoinhas; o timer para quando o controle sai da árvore visual ou a janela fica escondida.
  - `public sealed class OverlayController(GameTracker tracker, SettingsStore settings, Func<SensorSnapshot?> latest, Func<(string? Gpu, string? Cpu)> names, Action<Action> post) : IDisposable` com `void Refresh()` (relê as configurações), `void ShowPreview()` (10 s com `OverlayDataBuilder.Sample`), mostra/esconde e reposiciona a janela a cada `tracker.Updated`.
- Modelos (copiar medidas e cores do anexo, com `{Binding Accent}` no lugar do roxo/verde fixo):
  - `vidro` (modelo 3): linhas FPS + frametime + "MÍN · MÉD · MÁX · 1% LOW", CPU, GPU e RAM com anéis.
  - `vidro-placa` (modelo 26): blocos FPS, placa (`GpuCard` + temp/uso/consumo/fans), processador, memória.
  - `grande` (modelo 1): 3 colunas (nome da placa + FPS grande; placa + uso/W/°C/MHz; nome do processador + uso/°C/RAM). Sem gráfico de frametime nesta fase (Ruling: a 5A não guarda a lista de tempos de quadro para desenhar; entra junto com o gargalo na 5C).
  - `medio` (modelo 2): mesmo do 1 com 2 colunas; o espaço do aviso mostra o nome da placa até a 5C trazer os avisos.

- [ ] **Passo 1:** sem teste automático de tela (Avalonia sem modo headless no projeto). Verificação: rodar o AfsBench, clicar em "Mostrar prévia" com cada modelo e tirar print da tela (PowerShell `CopyFromScreen`) para comparar com o anexo. Registrar no ledger o resultado de cada modelo.
- [ ] **Passo 2: Implementar** os controles e o `OverlayController`.
- [ ] **Passo 3:** `dotnet build` sem avisos novos e `dotnet test` verde.
- [ ] **Passo 4:** prévia de cada um dos 4 modelos, conferida pelo print.
- [ ] **Passo 5: Commit** `feat: janela do overlay com placa animada e os modelos 1, 2, 3 e 26`

---

### Tarefa 6: Controles do overlay na aba Jogos

**Arquivos:** modificar `src/AfsBench.App/ViewModels/GamesViewModel.cs`, `src/AfsBench.App/Views/GamesView.axaml`, `src/AfsBench.App/App.axaml.cs`; teste `tests/AfsBench.App.Tests/GamesViewModelTests.cs`.

**Interfaces:**
- Consome: `OverlaySettings`, `OverlayController` (Tarefas 2 e 5).
- Produz em `GamesViewModel`: `bool OverlayEnabled` (liga/desliga e salva), `ObservableCollection<OverlayStyleOption> Styles` (`Id`, `Name`, `IsFavorite`, `IsSelected`), `bool OnlyFavorites`, comandos `SelectStyleCommand`, `ToggleFavoriteCommand`, `SetAccentCommand(string hex)`, `SetCornerCommand(OverlayCorner)`, `double OverlayScale`, `FanMode Fans`, `int ManualFanPercent`, `PreviewCommand`; cada mudança salva em `AppSettings.Overlay` e chama o `Action overlayChanged` recebido no construtor (o App liga em `OverlayController.Refresh`).

- [ ] **Passo 1: Testes que falham:** `ToggleOverlay_SavesAndNotifies`; `Favorite_PersistsAndFilters` (marcar "grande", ligar "só favoritos" => só os favoritos na lista); `SelectStyle_Saves`; `Scale_IsClamped` (3 => 2).
- [ ] **Passo 2: Rodar e ver falhar.**
- [ ] **Passo 3: Implementar** o cartão "Overlay" na aba (botão grande liga/desliga, lista de modelos com estrela, cores, cantos, tamanho, ventoinhas, prévia) e ligar o `OverlayController` no `App.axaml.cs` (descartar ao fechar).
- [ ] **Passo 4: Rodar todos os testes.**
- [ ] **Passo 5: Commit** `feat: controles do overlay na aba Jogos`

---

### Tarefa 7: Verificação com o Lucas e publicação

- [ ] **Passo 1:** `dotnet test` verde e `scripts\publicar.ps1`.
- [ ] **Passo 2 (com o Lucas):** FC 27 em janela sem bordas, overlay ligado: aparece no canto escolhido, números batem com o contador da NVIDIA, ventoinhas giram (e param se a placa entrar em 0 RPM), clique e teclado vão para o jogo, Alt+Tab não mostra o overlay como janela.
- [ ] **Passo 3:** FPS médio do jogo com o overlay ligado e desligado, mesma cena, 60 s cada: diferença menor que 2%. Anotar no ledger.
- [ ] **Passo 4:** a placa de captura mostra o overlay (o Lucas confere na prévia do programa de transmissão).
