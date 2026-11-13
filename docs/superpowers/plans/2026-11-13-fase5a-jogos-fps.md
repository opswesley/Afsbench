# AfsBench - Fase 5A (FPS em jogos, resumo da partida e captura pelo Insert) - Plano

> **Para agentes:** SUB-SKILL OBRIGATÓRIA: usar superpowers:subagent-driven-development (recomendado) ou superpowers:executing-plans, tarefa por tarefa. Os passos usam caixas (`- [ ]`) para acompanhar.

**Objetivo:** medir o FPS de qualquer jogo sem injeção, gravar sozinho o resumo de cada partida e gravar capturas de benchmark pela tecla Insert, mostrando tudo numa aba "Jogos" nova.

**Arquitetura:** o Windows entrega cada quadro do jogo pelo ETW (`EtwFrameSource`, adaptado do `FrameMonitor.cs` do ResetExplode). Um orquestrador puro no Core (`GameTracker`) recebe esses quadros, as leituras de sensores e o processo em primeiro plano; ele decide quando um jogo começou e terminou, junta as estatísticas e salva um JSON por partida e por captura. A tela só lê o estado do `GameTracker`. O overlay (fase 5B) vai usar o mesmo estado.

**Tecnologia:** C# .NET 10, Avalonia 12.1.6, CommunityToolkit.Mvvm, xUnit v3, Microsoft.Diagnostics.Tracing.TraceEvent 3.2.8 (novo), Win32 Raw Input.

**Spec:** `docs/superpowers/specs/2026-11-13-jogos-overlay-design.md` (itens 5.1 a 5.4, 5.7 e 5.8; etapas 1 e 2 da ordem de entrega). Overlay, gargalo e modelos ficam para os planos 5B e 5C.

## Restrições globais

- Interface em PT-BR; termos técnicos (FPS, GPU, VRAM, Clock) em inglês. Nunca usar o travessão (traço longo) em textos; usar ":" ou "-".
- Sem injeção, sem gancho no processo do jogo, sem ler memória do jogo.
- A tecla de captura nunca é engolida: leitura passiva por Raw Input com `RIDEV_INPUTSINK`. Padrão: Insert (`0x2D`).
- Jogo ativo: processo em primeiro plano entregando **20 FPS ou mais por 5 s seguidos**. Fim: **10 s** sem quadros ou o processo fecha.
- Partida: ignora os **primeiros 15 s** de quadros; descartada se tiver **menos de 60 s** medidos.
- Captura: não ignora nada; descartada se tiver **menos de 10 s**. Só com jogo ativo.
- Mínimo = pior média de 1 s; máximo = melhor média de 1 s; médio = quadros / tempo; 1% e 0,1% low = mesma fórmula do `SessionStats` (média dos quadros mais lentos convertida em FPS).
- FPS agora: quadros do último **0,5 s**, atualizado 2 vezes por segundo.
- Sensor ausente nunca vira zero (padrão do `MetricStats`).
- Lista de exclusão (nomes de processo, sem ".exe", sem diferenciar maiúsculas): `AfsBench, dwm, explorer, ShellExperienceHost, StartMenuExperienceHost, SearchHost, TextInputHost, chrome, msedge, firefox, opera, brave, Discord, obs64, obs32, TikTok LIVE Studio, Streamlabs OBS, steamwebhelper, EpicGamesLauncher, Battle.net`.
- Código copiado do ResetExplode leva `// Adaptado de ResetExplode (MIT): <arquivo original>` e o pacote novo entra em `TERCEIROS.md`.
- Dados em `%LocalAppData%\AfsBench\jogos\sessoes\` e `...\jogos\capturas\`, um JSON por registro, gravados com `JsonFileStore` e source generator.

## Foco da revisão

1. **Alt+Tab no meio da partida:** o jogo perde o primeiro plano por alguns segundos. Esperado: a partida continua (os quadros do jogo continuam chegando pelo pid dele); só acaba com 10 s sem quadros ou o processo fechando. Teste em `GameDetectorTests` (Tarefa 2).
2. **Jogo que trava o FPS em 30 ou fica no menu a 15 FPS:** abaixo de 20 FPS nunca inicia; depois de iniciado, cair para 15 FPS não encerra a partida. Teste em `GameDetectorTests` (Tarefa 2).
3. **Insert sem jogo, ou Insert apertado duas vezes rápido:** sem jogo, não grava e avisa; a segunda tecla em menos de 10 s descarta com aviso, nunca salva captura vazia. Teste em `GameTrackerTests` (Tarefa 4).
4. **Jogo fecha enquanto a captura grava:** a captura é encerrada e salva (se tiver 10 s ou mais) junto com a partida. Teste em `GameTrackerTests` (Tarefa 4).
5. **Outro programa de FPS aberto (Afterburner/RTSS, PresentMon) ou sessão de ETW recusada:** o AfsBench mostra "Medição de FPS indisponível: <motivo>" na aba Jogos e o resto do programa segue. Teste em `GamesViewModelTests` (Tarefa 6) com uma fonte de quadros falsa que falha ao iniciar.

---

### Tarefa 1: Estatísticas de quadros (`FpsAccumulator`)

**Arquivos:**
- Criar: `src/AfsBench.Core/Games/FpsAccumulator.cs`
- Modificar: `src/AfsBench.Core/Testing/SessionStats.cs` (tirar a fórmula do low para um helper público compartilhado)
- Teste: `tests/AfsBench.Core.Tests/Games/FpsAccumulatorTests.cs`

**Interfaces:**
- Produz:
  - `public static class FrameTimeMath { public static double? LowFps(IReadOnlyList<double> frameTimesMs, double fraction); }` em `Core/Testing/SessionStats.cs` (o `SessionStats` passa a usar este helper).
  - `public sealed record FpsSummary(double Min, double Average, double Max, double OnePercentLow, double PointOnePercentLow, TimeSpan Measured);`
  - `public sealed class FpsAccumulator(TimeSpan ignoreFirst)` com `void AddPresent(double timestampMs)`, `FpsSummary? Summary()` (null sem ao menos 1 s medido) e `TimeSpan Measured { get; }`.
  - `public static double? CurrentFps(IReadOnlyList<double> recentTimestampsMs, double nowMs)` em `FpsAccumulator` (quadros dentro de `nowMs - 500`; null com menos de 2 quadros).

- [ ] **Passo 1: Escrever os testes que falham**

```csharp
[Fact] public void Constant60Fps_GivesSixtyEverywhere()
{   var acc = new FpsAccumulator(TimeSpan.Zero);
    for (var i = 0; i <= 600; i++) acc.AddPresent(i * 1000.0 / 60);   // 10 s a 60 FPS
    var s = acc.Summary()!;
    Assert.Equal(60, s.Average, 0.5); Assert.Equal(60, s.Min, 0.5); Assert.Equal(60, s.Max, 0.5);
    Assert.Equal(60, s.OnePercentLow, 0.5); Assert.Equal(10, s.Measured.TotalSeconds, 0.1); }

[Fact] public void MinIsWorstOneSecondAverage_NotASingleHitch()
// 10 s a 100 FPS com um único quadro de 200 ms no meio: Min fica perto de 80 (o segundo do soluço), nunca 5.

[Fact] public void IgnoresFramesInsideTheFirstWindow()
// ignoreFirst 15 s: 15 s a 10 FPS (carregamento) e depois 10 s a 120 FPS => Min >= 119, Measured = 10 s.

[Fact] public void LessThanOneSecond_ReturnsNull()

[Fact] public void CurrentFps_UsesLastHalfSecond()
// timestamps a 50 FPS por 2 s e depois 144 FPS por 1 s; CurrentFps(..., ultimo) ~ 144 (+-3).
```

- [ ] **Passo 2: Rodar e ver falhar**

Rodar: `dotnet test tests/AfsBench.Core.Tests --filter "FullyQualifiedName~FpsAccumulatorTests"`
Esperado: falha de compilação (`FpsAccumulator` não existe).

- [ ] **Passo 3: Implementar**

Guardar os tempos de quadro (diferença entre presents) e um contador de quadros por segundo inteiro desde o primeiro quadro aceito; Min/Max saem dos segundos completos. Não guardar a lista inteira de timestamps (só tempos de quadro como `float` em `List<float>`, para uma partida de 2 h a 144 FPS caber em ~4 MB).

- [ ] **Passo 4: Rodar e ver passar** (mesmo comando, mais `--filter "FullyQualifiedName~SessionStats"` para garantir que o teste de GPU não mudou).

- [ ] **Passo 5: Commit** `feat: estatísticas de FPS de jogos (mín, méd, máx, 1% e 0,1% low)`

---

### Tarefa 2: Detecção do jogo (`GameDetector`)

**Arquivos:**
- Criar: `src/AfsBench.Core/Games/GameDetector.cs`
- Teste: `tests/AfsBench.Core.Tests/Games/GameDetectorTests.cs`

**Interfaces:**
- Produz:
  - `public sealed record ForegroundApp(int Pid, string ProcessName);`
  - `public abstract record GameEvent { public sealed record Started(int Pid, string ProcessName) : GameEvent; public sealed record Stopped(int Pid) : GameEvent; }`
  - `public sealed class GameDetector(IReadOnlySet<string> excluded)` com `GameEvent? Tick(DateTimeOffset now, ForegroundApp? foreground, Func<int, double> fpsLastSecond, Func<int, bool> processAlive)` e `int? ActivePid { get; }`.
  - `public static IReadOnlySet<string> GameDetector.DefaultExcluded` (a lista das Restrições globais).

- [ ] **Passo 1: Testes que falham** (relógio manual, um `Tick` por segundo)
  - `StartsAfterFiveSecondsAtTwentyFps`: 4 ticks a 25 FPS = null; 5º tick = `Started(pid, "game")`.
  - `NeverStartsBelowTwentyFps`: 30 ticks a 15 FPS = sempre null.
  - `ExcludedProcess_NeverStarts`: foreground "chrome" a 144 FPS por 30 s = null.
  - `AltTab_DoesNotStop`: depois de iniciado, foreground vira "explorer" por 8 s com o jogo ainda a 60 FPS = nenhum `Stopped`.
  - `LowFpsAfterStart_DoesNotStop`: iniciado, cai para 15 FPS por 30 s = nenhum `Stopped`.
  - `StopsAfterTenSecondsWithoutFrames`: iniciado, 0 FPS: 9 ticks null, 10º = `Stopped(pid)`.
  - `StopsWhenProcessExits`: `processAlive(pid)` = false => `Stopped` no mesmo tick.
  - `ForegroundSwitchResetsTheFiveSeconds`: 3 s no jogo A, 3 s no jogo B => nada iniciado ainda.
- [ ] **Passo 2: Rodar e ver falhar** (`--filter "FullyQualifiedName~GameDetectorTests"`).
- [ ] **Passo 3: Implementar** em `Core/Games/GameDetector.cs`.
- [ ] **Passo 4: Rodar e ver passar.**
- [ ] **Passo 5: Commit** `feat: detecção de jogo ativo pelo FPS do processo em primeiro plano`

---

### Tarefa 3: Registros e armazenamento (`GameStore`) e configurações

**Arquivos:**
- Criar: `src/AfsBench.Core/Games/GameRecords.cs`, `src/AfsBench.Core/Games/GameStore.cs`
- Modificar: `src/AfsBench.Core/Settings/AppSettings.cs` (novos campos + `Normalize`)
- Teste: `tests/AfsBench.Core.Tests/Games/GameStoreTests.cs`, `tests/AfsBench.Core.Tests/Settings/AppSettingsTests.cs` (novo)

**Interfaces:**
- Consome: `FpsSummary` (Tarefa 1), `MetricRecord` (`Core/Testing/ResultStore.cs`).
- Produz:
  - `public sealed record GameInfo(string ExeName, string Name, int? Width, int? Height, int? RefreshHz);`
  - `public sealed record GameSessionRecord(string Id, GameInfo Game, string? Gpu, string? Cpu, DateTimeOffset StartedAt, DateTimeOffset EndedAt, FpsSummary Fps, IReadOnlyList<MetricRecord> Metrics);`
  - `public sealed record CaptureRecord(string Id, GameInfo Game, string? Note, string? Gpu, string? Cpu, DateTimeOffset StartedAt, DateTimeOffset EndedAt, FpsSummary Fps);`
  - `public sealed class GameStore(AppPaths paths)`: `string Save(GameSessionRecord r)`, `string Save(CaptureRecord r)`, `IReadOnlyList<GameSessionRecord> LoadSessions()`, `IReadOnlyList<CaptureRecord> LoadCaptures()` (mais recentes primeiro), `void UpdateNote(string captureId, string? note)`, `void DeleteCapture(string captureId)`.
  - Em `AppSettings`: `IReadOnlyDictionary<string, string> GameNames` (exe -> nome dado pelo Lucas), `IReadOnlyDictionary<string, string> GameNotes` (exe -> última anotação), `int CaptureKey = 0x2D`. `Normalize` descarta chaves vazias, anotações com mais de 200 caracteres são cortadas e `CaptureKey` fora de 0x01..0xFE volta para 0x2D.

- [ ] **Passo 1: Testes que falham**
  - `SaveAndLoad_RoundTripsSessionAndCapture` (pasta temporária; ids e números iguais depois de ler).
  - `LoadCaptures_NewestFirst`.
  - `UpdateNote_ChangesOnlyThatCapture` e `DeleteCapture_RemovesFile`.
  - `CorruptedFile_IsSkipped` (arquivo com `{` sozinho não derruba `LoadCaptures`).
  - Em `AppSettings`: `Normalize_ResetsInvalidCaptureKey` (0 e 300 viram 0x2D) e `Normalize_TrimsLongNotes`.
- [ ] **Passo 2: Rodar e ver falhar.**
- [ ] **Passo 3: Implementar.** Id = `yyyy-MM-dd_HHmmss_<exe>` (nome de arquivo também); contexto JSON próprio `GameJsonContext` com os dois tipos.
- [ ] **Passo 4: Rodar e ver passar.**
- [ ] **Passo 5: Commit** `feat: registros de partidas e capturas salvos em JSON`

---

### Tarefa 4: Orquestrador (`GameTracker`)

**Arquivos:**
- Criar: `src/AfsBench.Core/Games/GameTracker.cs`, `src/AfsBench.Core/Games/IGamePlatform.cs`
- Teste: `tests/AfsBench.Core.Tests/Games/GameTrackerTests.cs`

**Interfaces:**
- Consome: `FpsAccumulator` (1), `GameDetector`, `ForegroundApp`, `GameEvent` (2), `GameStore`, registros e `AppSettings` (3), `SessionStats`/`Metric`/`MetricRecord` (fase 2), `SensorSnapshot`.
- Produz:
  - `public interface IFrameSource : IDisposable { event Action<int, double>? Present; string? Start(); }` (pid, timestamp em ms; `Start` devolve null ou o motivo da falha).
  - `public interface IGameWindowInfo { ForegroundApp? Foreground(); bool IsAlive(int pid); GameInfo Describe(int pid, string processName); }` (nome do produto, título, tamanho da área da janela, taxa do monitor; nunca lança).
  - `public sealed record LiveGameState(GameInfo? Game, double? CurrentFps, double? FrameTimeMs, FpsSummary? Session, FpsSummary? Capture, TimeSpan? CaptureElapsed);`
  - `public sealed class GameTracker(IFrameSource frames, IGameWindowInfo windows, GameStore store, Func<AppSettings> settings, Func<(string? Gpu, string? Cpu)> hardware, TimeProvider time)`:
    - `string? Start()` (inicia a fonte e um timer de 500 ms; devolve o erro da fonte);
    - `void OnSnapshot(SensorSnapshot s)` (soma nos sensores da partida ativa);
    - `CaptureResult ToggleCapture()` com `public enum CaptureResult { Started, Saved, NoGame, TooShort }`;
    - `LiveGameState Live { get; }`;
    - eventos `Action<GameSessionRecord>? SessionSaved`, `Action<CaptureRecord>? CaptureSaved`, `Action<LiveGameState>? Updated` (a cada 500 ms).
  - O nome do jogo: `settings().GameNames[exe]` se existir; senão `windows.Describe(...)`. A anotação inicial de uma captura: `settings().GameNotes[exe]`.

- [ ] **Passo 1: Testes que falham** (com `FakeTimeProvider`, uma fonte de quadros falsa que dispara `Present` e um `IGameWindowInfo` falso)
  - `GameStartsAndSessionIsSavedWhenItEnds`: 80 s a 60 FPS e depois 11 s sem quadros => `SessionSaved` uma vez, `Fps.Measured` ~ 65 s (80 - 15).
  - `ShortSession_IsDiscarded`: 40 s de jogo => nenhum `SessionSaved`.
  - `SensorsGoIntoTheSession`: snapshots com GPU 70 e 80 °C => `Metrics` tem GpuTemp mín 70, máx 80.
  - `Capture_NoGame_ReturnsNoGame`.
  - `Capture_TwiceQuickly_IsTooShortAndNotSaved` (Foco da revisão 3).
  - `Capture_StartedAndStopped_SavesWithRememberedNote`: `GameNotes["game"] = "meu preset ultra"` => `CaptureRecord.Note` igual.
  - `GameClosesDuringCapture_SavesBoth` (Foco da revisão 4).
  - `RenamedGame_UsesNameFromSettings`.
  - `LiveState_ShowsCaptureWhileRecording`: durante a captura `Live.Capture` e `CaptureElapsed` preenchidos; depois de parar voltam a null.
- [ ] **Passo 2: Rodar e ver falhar.**
- [ ] **Passo 3: Implementar.** `Present` chega na thread do ETW: guardar em fila com lock e processar no timer de 500 ms (mesma ideia do `FrameMonitor`: contador por pid no último segundo para o `GameDetector`, últimos timestamps do jogo ativo para o FPS agora). Salvar fora do lock.
- [ ] **Passo 4: Rodar e ver passar.**
- [ ] **Passo 5: Commit** `feat: orquestrador de partidas e capturas de jogos`

---

### Tarefa 5: Peças do Windows (ETW, janela do jogo, tecla)

**Arquivos:**
- Criar: `src/AfsBench.Windows/Games/EtwFrameSource.cs` (adaptado de `FrameMonitor.cs`), `src/AfsBench.Windows/Games/GameWindowInfo.cs`, `src/AfsBench.Windows/Games/RawKeyListener.cs`
- Modificar: `Directory.Packages.props` e `src/AfsBench.Windows/AfsBench.Windows.csproj` (TraceEvent 3.2.8), `TERCEIROS.md`
- Teste: `tests/AfsBench.Windows.Tests/Games/GameWindowInfoTests.cs`

**Interfaces:**
- Consome: `IFrameSource`, `IGameWindowInfo`, `ForegroundApp`, `GameInfo` (Tarefas 2 a 4).
- Produz:
  - `public sealed class EtwFrameSource : IFrameSource` (sessão `"AfsBench-Quadros"`, provedores DXGI `CA11C036-0102-4A2D-A6AD-F03CFED5D3C9` evento 42 e D3D9 `783ACA0A-790E-4D7F-8451-AA850511C6B9` evento 1; dispara `Present(pid, TimeStampRelativeMSec)`; sem fila própria nem estatística).
  - `public sealed class GameWindowInfo : IGameWindowInfo` (`GetForegroundWindow`, `GetWindowThreadProcessId`, `GetClientRect`, `MonitorFromWindow` + `EnumDisplaySettings` para a taxa; nome: `FileVersionInfo.ProductName`, depois título da janela, depois nome do processo).
  - `public sealed class RawKeyListener : IDisposable` com `event Action<int>? KeyDown` (código virtual) e `void Start()`: janela só de mensagens numa thread própria, `RegisterRawInputDevices` com `RIDEV_INPUTSINK` (teclado, uso 0x06), ignora repetição de tecla segurada.

- [ ] **Passo 1: Testes que falham**
  - `Describe_CurrentProcess_ReturnsAName` (descreve o próprio processo de teste: `Name` não vazio, nunca lança).
  - `Describe_DeadPid_DoesNotThrow` (pid que não existe: devolve `GameInfo` com o nome do processo e tamanhos null).
  - `IsAlive_DeadPid_IsFalse`.
- [ ] **Passo 2: Rodar e ver falhar.**
- [ ] **Passo 3: Implementar** as três classes. ETW e tecla não têm teste automático (precisam de jogo e teclado de verdade): ficam para a verificação da Tarefa 7.
- [ ] **Passo 4: Rodar e ver passar** (`dotnet test tests/AfsBench.Windows.Tests --filter "FullyQualifiedName~GameWindowInfoTests"`) e `dotnet build` sem avisos novos.
- [ ] **Passo 5: Commit** `feat: quadros pelo ETW, informações da janela do jogo e tecla passiva`

---

### Tarefa 6: Aba "Jogos"

**Arquivos:**
- Criar: `src/AfsBench.App/ViewModels/GamesViewModel.cs`, `src/AfsBench.App/Views/GamesView.axaml(.cs)`
- Modificar: `src/AfsBench.App/ViewModels/ShellViewModel.cs` (item "Jogos", cabeçalho "JOGOS"), `src/AfsBench.App/App.axaml.cs` (criar `GameStore`, `EtwFrameSource`, `GameWindowInfo`, `RawKeyListener`, `GameTracker`; ligar `engine.SnapshotReady` em `tracker.OnSnapshot`; tecla configurada chama `ToggleCapture`; descartar tudo ao fechar)
- Teste: `tests/AfsBench.App.Tests/GamesViewModelTests.cs`

**Interfaces:**
- Consome: `GameTracker`, `LiveGameState`, `CaptureResult`, `GameStore`, registros, `SettingsStore`.
- Produz: `public sealed partial class GamesViewModel(GameTracker tracker, GameStore store, SettingsStore settings, Action<Action> post)` com:
  - `string Status` ("Nenhum jogo detectado", "Jogando: <nome> · 1920×1080 · 144 Hz", "● GRAVANDO 00:42", ou "Medição de FPS indisponível: <motivo>");
  - `string CurrentFps`, `string SessionLine` ("MÍN 97 · MÉD 131 · MÁX 168 · 1% LOW 88");
  - `ObservableCollection<CaptureRow> Captures` (data, jogo, resolução, anotação editável, mín, méd, máx em destaque, 1% low numa coluna menor, placa e processador) e `ObservableCollection<SessionRow> Sessions`;
  - comandos `ToggleCaptureCommand` (mesmo efeito da tecla), `DeleteCaptureCommand`, `RenameGameCommand`;
  - editar a anotação de uma linha chama `store.UpdateNote` e grava `GameNotes[exe]`.

- [ ] **Passo 1: Testes que falham**
  - `FrameSourceFails_ShowsUnavailableReason` (Foco da revisão 5).
  - `CaptureSaved_AddsRowOnTop`.
  - `ToggleWithoutGame_ShowsHint` ("Abra um jogo para gravar").
  - `EditNote_PersistsAndRemembersForTheGame`.
  - `Live_RecordingShowsTimer` (`CaptureElapsed` 42 s => `Status` "● GRAVANDO 00:42").
- [ ] **Passo 2: Rodar e ver falhar.**
- [ ] **Passo 3: Implementar** o ViewModel e a tela no visual atual (cartões pretos, borda fina, roxo nos destaques): estado no topo, tabela de gravações, histórico de partidas embaixo. Números com algarismos tabulares.
- [ ] **Passo 4: Rodar todos os testes** (`dotnet test`) e ver passar.
- [ ] **Passo 5: Commit** `feat: aba Jogos com tabela de gravações e histórico de partidas`

---

### Tarefa 7: Verificação real e publicação

- [ ] **Passo 1:** `dotnet test` (tudo verde) e `scripts\publicar.ps1`, gerando `publish\AfsBench`.
- [ ] **Passo 2 (com o Lucas no PC):** abrir pelo `publish\AfsBench`, jogar um jogo DirectX em janela sem bordas por 2 minutos, apertar Insert, jogar 30 s, apertar Insert, fechar o jogo. Esperado: o status mostra o jogo e a resolução; a captura aparece na tabela; a partida aparece no histórico com uns 105 s medidos; o Insert continua funcionando dentro do jogo.
- [ ] **Passo 3:** com Afterburner/RTSS aberto ao mesmo tempo, repetir rápido: a medição continua ou aparece o aviso de indisponível, sem travar.
- [ ] **Passo 4:** comparar o FPS médio do jogo com o AfsBench aberto e fechado (mesma cena, 60 s): diferença menor que 2%. Anotar o resultado no log de verificação deste plano.
- [ ] **Passo 5: Commit** do que a verificação ajustar.
