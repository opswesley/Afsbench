# AfsBench — Fase 1 (Fundação) — Plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Um programa Avalonia que abre como administrador, mostra a última configuração salva, analisa o hardware completo (incluindo monitores) com um clique, avisa quando uma peça mudou e mostra sensores em tempo real sem pesar.

**Architecture:** Três projetos: `AfsBench.Core` (modelos, regras, motor de monitoramento, persistência — sem nada de Windows, para não fechar a porta do Linux), `AfsBench.Windows` (WMI, APIs de vídeo, LibreHardwareMonitor) e `AfsBench.App` (Avalonia, MVVM). A interface só recebe dados prontos; leitura de sensores roda em segundo plano.

**Tech Stack:** C# / .NET 10 LTS, Avalonia (última estável), CommunityToolkit.Mvvm, LibreHardwareMonitorLib, System.Management, xUnit. Versões exatas fixadas em `Directory.Packages.props` no Task 1.

**Spec:** `docs/superpowers/specs/2026-11-13-afsbench-design.md`

**Fora desta fase** (vem nas próximas): testes de estresse, limites de segurança, peças protegidas (só o campo de configuração existe agora), estatísticas de sessão/FPS, perfis de otimização, benchmarks, jogos. **Visual final:** esta fase usa um tema provisório escuro com acento roxo; o visual definitivo é escolhido por telas de exemplo antes da fase de interface.

## Global Constraints

- Windows 10 e 11, 64 bits. `net10.0` no Core; `net10.0-windows` em Windows e App.
- Executa sempre como administrador (`requireAdministrator` no manifesto).
- Todo texto visível em português do Brasil; termos técnicos (CPU, GPU, VRAM, FPS, Clock, BIOS, SMART, PCIe) ficam em inglês. Identificadores de código em inglês.
- Formatação pt-BR: vírgula decimal (`63,5 °C`), datas `dd/MM/yyyy`.
- Leitura ausente aparece como **"sem leitura"** — nunca 0, nunca inventada.
- Nada sai da máquina. Dados em `%LocalAppData%\AfsBench\`.
- Metas: abrir em < 1 s; < 1% de CPU monitorando; ~150 MB de RAM.
- Bibliotecas nativas só da pasta do programa ou System32 — nunca de pastas temporárias ou do PATH.
- Arquivos pequenos e com uma responsabilidade; nada de "janela principal que faz tudo".

## Review Focus

1. **Peça antiga sem sensores (GT 710, placa X99)** → campos aparecem como "sem leitura", sem erro. Teste no Task 2 (`Format_NullValue_ShowsSemLeitura`) e Task 9 (`SensorRow_NullValue_ShowsSemLeitura`).
2. **Arquivo de configuração/inventário corrompido ou editado à mão** → programa abre com padrões, guarda cópia do arquivo ruim, valores fora da faixa são corrigidos. Testes no Task 3.
3. **Sensor/provedor dá erro no meio da leitura** (driver reiniciando, peça desconectada) → monitoramento continua, o sensor some ou vira "sem leitura". Teste no Task 4 (`Engine_ProviderThrows_KeepsRunning`).
4. **Programa aberto sem administrador** (ex.: `dotnet run` de um terminal comum) → abre mesmo assim e mostra aviso de que temperaturas precisam de administrador. Teste no Task 9 (`Shell_NotAdmin_ShowsWarning`).
5. **Várias GPUs / vários monitores / pentes em ordem diferente** → todos listados; a impressão digital não muda só porque o Windows listou em outra ordem. Teste no Task 2 (`Fingerprint_IgnoresEnumerationOrder`).

---

## Estrutura de arquivos

```
AfsBench.sln
Directory.Build.props            # Nullable, warnings como erro, LangVersion
Directory.Packages.props         # versões centralizadas
.gitignore
src/AfsBench.Core/
  Hardware/Inventory.cs          # records do inventário
  Hardware/HardwareFingerprint.cs
  Hardware/IInventoryCollector.cs
  Formatting/Units.cs            # formatação pt-BR e "sem leitura"
  Storage/AppPaths.cs
  Storage/JsonFileStore.cs       # leitura/escrita segura de JSON
  Storage/InventoryStore.cs
  Settings/AppSettings.cs
  Settings/SettingsStore.cs
  Sensors/SensorReading.cs       # SensorReading, SensorKind, SensorSnapshot
  Sensors/ISensorProvider.cs
  Sensors/RingBuffer.cs
  Sensors/MonitoringEngine.cs
src/AfsBench.Windows/
  Inventory/WmiMappings.cs       # códigos WMI → texto (funções puras)
  Inventory/WmiInventoryCollector.cs
  Inventory/DisplayCollector.cs  # monitores via user32 + WmiMonitorID
  Sensors/LhmSensorProvider.cs
  Security/NativeLoadHardening.cs
  AdminStatus.cs
src/AfsBench.App/
  app.manifest
  Program.cs, App.axaml(.cs)
  Theme/Provisional.axaml
  Logging/FileLogger.cs
  ViewModels/ShellViewModel.cs, HardwareViewModel.cs, SensorsViewModel.cs, SensorRowViewModel.cs
  Views/ShellView.axaml, HardwareView.axaml, SensorsView.axaml
tests/AfsBench.Core.Tests/
tests/AfsBench.Windows.Tests/    # testes com hardware real: [Trait("Category","Hardware")]
tests/AfsBench.App.Tests/
```

---

### Task 1: Ferramentas e esqueleto da solução

**Files:**
- Create: `AfsBench.sln`, `Directory.Build.props`, `Directory.Packages.props`, `.gitignore`, os 3 projetos `src/*` e 3 projetos `tests/*`
- Test: `tests/AfsBench.Core.Tests/SmokeTests.cs`

**Interfaces:**
- Produces: projetos compilando; `dotnet test` funcionando.

- [ ] **Step 1: Verificar/instalar .NET 10 SDK.** `dotnet --list-sdks` hoje falha (SDK não instalado). **Pedir ao Lucas antes de instalar**: `winget install Microsoft.DotNet.SDK.10`. Esperado depois: uma linha `10.0.x`.
- [ ] **Step 2: Instalar templates Avalonia** (`dotnet new install Avalonia.Templates`) e criar a solução com os projetos acima. `AfsBench.App` a partir de `avalonia.mvvm`, removendo o que vier de exemplo.
- [ ] **Step 3: `Directory.Build.props`**: `Nullable=enable`, `TreatWarningsAsErrors=true`, `ImplicitUsings=enable`, `LangVersion=latest`. **`Directory.Packages.props`**: gerenciamento central com as últimas versões estáveis de Avalonia, CommunityToolkit.Mvvm, LibreHardwareMonitorLib, System.Management, Microsoft.Extensions.Logging.Abstractions, Microsoft.Extensions.TimeProvider.Testing, xunit.v3 (precisa de `Assert.SkipUnless`), xunit.runner.visualstudio, Microsoft.NET.Test.Sdk. Referências: Windows → Core; App → Core + Windows; cada teste → seu projeto.
- [ ] **Step 4: Teste de fumaça**

```csharp
[Fact] public void Solution_Builds() => Assert.True(true);
```

- [ ] **Step 5:** `dotnet build -c Release` → `0 Warning(s) 0 Error(s)`; `dotnet test` → 1 aprovado.
- [ ] **Step 6: Commit** `chore: esqueleto da solução AfsBench`

---

### Task 2: Modelos do inventário, impressão digital e formatação pt-BR

**Files:**
- Create: `src/AfsBench.Core/Hardware/Inventory.cs`, `HardwareFingerprint.cs`, `IInventoryCollector.cs`, `Formatting/Units.cs`
- Test: `tests/AfsBench.Core.Tests/HardwareFingerprintTests.cs`, `UnitsTests.cs`

**Interfaces:**
- Produces (todos `sealed record`, campos opcionais anuláveis = "sem leitura"):
  - `HardwareInventory(DateTimeOffset CollectedAt, OsInfo Os, MotherboardInfo Board, IReadOnlyList<CpuInfo> Cpus, IReadOnlyList<MemoryModule> Memory, IReadOnlyList<DiskInfo> Disks, IReadOnlyList<GpuInfo> Gpus, IReadOnlyList<MonitorInfo> Monitors)`
  - `OsInfo(string Name, string Version, string Build, string Architecture)`
  - `MotherboardInfo(string? Manufacturer, string? Model, string? BiosVendor, string? BiosVersion, DateOnly? BiosDate)`
  - `CpuInfo(string Name, string? Manufacturer, int Cores, int Threads, int? BaseClockMhz, int? MaxClockMhz, int? L2CacheKb, int? L3CacheKb, string? Socket, IReadOnlyList<string> InstructionSets)`
  - `MemoryModule(string? Slot, long CapacityBytes, string? Type, int? SpeedMts, int? ConfiguredSpeedMts, string? Manufacturer, string? PartNumber, string? SerialNumber)`
  - `DiskInfo(string Model, string? SerialNumber, long SizeBytes, string? MediaType, string? BusType, string? HealthStatus, int? TemperatureC, int? PowerOnHours, int? WearPercent)`
  - Chipset da placa-mãe, PCIe da GPU, HDR/VRR do monitor: **fora desta fase** (não há fonte simples e confiável via WMI; entram junto com as páginas detalhadas).
  - `GpuInfo(string Name, string? PnpDeviceId, long? VramBytes, string? DriverVersion, DateOnly? DriverDate)`
  - `MonitorInfo(string? Manufacturer, string? Model, string? SerialNumber, int Width, int Height, int CurrentRefreshHz, int MaxRefreshHz, string? AdapterName)`
  - `interface IInventoryCollector { Task<HardwareInventory> CollectAsync(CancellationToken ct); }`
  - `static class HardwareFingerprint { static string Compute(HardwareInventory inv); }` — hash SHA-256 (hex) só sobre **identidade**: modelo da placa-mãe, nomes das CPUs, (capacidade+part number+serial) de cada pente, (modelo+serial) de cada disco, PnpDeviceId/nome de cada GPU, (modelo+serial) de cada monitor. Cada lista ordenada antes do hash. Não entram: datas, versões de driver/BIOS, refresh atual, espaço livre.
  - `static class Units { static string Format(double? value, string unit, int decimals = 0); static string FormatBytes(long? bytes); }` — cultura `pt-BR`; `null` → `"sem leitura"`; espaço antes da unidade, exceto `%`: `"63,5 °C"`, `"98%"`, `"2805 MHz"`. `FormatBytes` em base 1024 com sufixo GB/TB/MB: `"16 GB"`, `"1,8 TB"`.

- [ ] **Step 1: Testes que falham**

```csharp
[Fact] public void Fingerprint_SameInventory_SameHash()
    => Assert.Equal(HardwareFingerprint.Compute(Sample()), HardwareFingerprint.Compute(Sample()));

[Fact] public void Fingerprint_GpuSwapped_Changes()
    => Assert.NotEqual(HardwareFingerprint.Compute(Sample()),
        HardwareFingerprint.Compute(Sample() with { Gpus = [new GpuInfo("NVIDIA GeForce GT 710", "PCI\\VEN_10DE&DEV_128B", null, null, null)] }));

[Fact] public void Fingerprint_IgnoresEnumerationOrder()
{
    var a = Sample();
    var b = a with { Memory = a.Memory.Reverse().ToList(), Monitors = a.Monitors.Reverse().ToList(), Gpus = a.Gpus.Reverse().ToList() };
    Assert.Equal(HardwareFingerprint.Compute(a), HardwareFingerprint.Compute(b));
}

[Fact] public void Fingerprint_IgnoresVolatileFields()
{
    var a = Sample();
    var b = a with { CollectedAt = a.CollectedAt.AddDays(3),
                     Gpus = a.Gpus.Select(g => g with { DriverVersion = "999.99" }).ToList(),
                     Monitors = a.Monitors.Select(m => m with { CurrentRefreshHz = 75 }).ToList() };
    Assert.Equal(HardwareFingerprint.Compute(a), HardwareFingerprint.Compute(b));
}

[Fact] public void Format_NullValue_ShowsSemLeitura() => Assert.Equal("sem leitura", Units.Format(null, "°C"));
[Fact] public void Format_UsesBrazilianDecimal() => Assert.Equal("63,5 °C", Units.Format(63.5, "°C", 1));
[Fact] public void FormatBytes_16GiB() => Assert.Equal("16 GB", Units.FormatBytes(17_179_869_184));
```

`Sample()` é um helper no arquivo de teste: R5 5500, 2 pentes DDR4 8 GB, 1 SSD NVMe, RTX 5060 (`PCI\VEN_10DE&DEV_2D05`), 2 GPUs (uma integrada fictícia) e 2 monitores, um deles 60 Hz.

- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~Fingerprint|FullyQualifiedName~Units"` → FALHA (tipos não existem).
- [ ] **Step 3: Implementar** os records, `HardwareFingerprint.Compute` e `Units` conforme Interfaces.
- [ ] **Step 4:** mesmo comando → todos aprovados.
- [ ] **Step 5: Commit** `feat(core): inventário, impressão digital e formatação pt-BR`

---

### Task 3: Persistência segura (inventário e configurações)

**Files:**
- Create: `src/AfsBench.Core/Storage/AppPaths.cs`, `JsonFileStore.cs`, `InventoryStore.cs`, `Settings/AppSettings.cs`, `Settings/SettingsStore.cs`
- Test: `tests/AfsBench.Core.Tests/InventoryStoreTests.cs`, `SettingsStoreTests.cs`

**Interfaces:**
- Consumes: `HardwareInventory` (Task 2).
- Produces:
  - `sealed class AppPaths(string root)` com `Root`, `InventoryFile` (`inventory.json`), `SettingsFile` (`settings.json`), `LogsDir` (`logs`); `static AppPaths Default` = `%LocalAppData%\AfsBench`.
  - `static class JsonFileStore { static T? TryLoad<T>(string path); static void Save<T>(string path, T value); }` — `System.Text.Json` com source generator (`AfsBenchJsonContext`), sem desserialização polimórfica. Escrita atômica (arquivo `.tmp` + `File.Move(overwrite: true)`). JSON inválido → move o arquivo para `<nome>.corrompido-<yyyyMMddHHmmss>.json` e retorna `null`.
  - `sealed class InventoryStore(AppPaths paths) { HardwareInventory? Load(); void Save(HardwareInventory inv); }`
  - `sealed record AppSettings { int MonitoringIntervalMs { get; init; } = 1000; string Theme { get; init; } = "escuro"; IReadOnlyList<string> ProtectedComponentIds { get; init; } = []; }` — `AppSettings Normalize()` corrige: intervalo para [250, 5000]; tema fora de {"escuro","claro"} → "escuro"; lista `null` (JSON com `null` explícito) → vazia; IDs vazios/duplicados removidos.
  - `sealed class SettingsStore(AppPaths paths) { AppSettings Load(); void Save(AppSettings s); }` — `Load` sempre devolve `Normalize()`d; arquivo ausente ou corrompido → padrões.

- [ ] **Step 1: Testes que falham** (cada teste usa uma pasta temporária própria)

```csharp
[Fact] public void Inventory_RoundTrip() { store.Save(Sample()); Assert.Equal(HardwareFingerprint.Compute(Sample()), HardwareFingerprint.Compute(store.Load()!)); }
[Fact] public void Inventory_Missing_ReturnsNull() => Assert.Null(store.Load());
[Fact] public void Inventory_Corrupted_ReturnsNullAndKeepsCopy()
{
    File.WriteAllText(paths.InventoryFile, "{ isso não é json");
    Assert.Null(store.Load());
    Assert.Single(Directory.GetFiles(paths.Root, "inventory.corrompido-*.json"));
}
[Fact] public void Settings_OutOfRange_IsClamped()
{
    File.WriteAllText(paths.SettingsFile, """{"MonitoringIntervalMs": 5, "Theme": "rosa"}""");
    var s = settingsStore.Load();
    Assert.Equal(250, s.MonitoringIntervalMs); Assert.Equal("escuro", s.Theme); Assert.Empty(s.ProtectedComponentIds);
}
[Fact] public void Settings_Corrupted_ReturnsDefaults()
{
    File.WriteAllText(paths.SettingsFile, "\0\0\0");
    Assert.Equal(1000, settingsStore.Load().MonitoringIntervalMs);
}
```

- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~Store"` → FALHA.
- [ ] **Step 3: Implementar** conforme Interfaces.
- [ ] **Step 4:** mesmo comando → aprovados.
- [ ] **Step 5: Commit** `feat(core): persistência segura de inventário e configurações`

---

### Task 4: Sensores e motor de monitoramento

**Files:**
- Create: `src/AfsBench.Core/Sensors/SensorReading.cs`, `ISensorProvider.cs`, `RingBuffer.cs`, `MonitoringEngine.cs`
- Test: `tests/AfsBench.Core.Tests/RingBufferTests.cs`, `MonitoringEngineTests.cs`

**Interfaces:**
- Produces:
  - `enum SensorKind { Temperature, Load, Clock, Power, Voltage, Fan, Data, SmallData, Throughput, Other }`
  - `sealed record SensorReading(string Id, string ComponentName, string ComponentType, SensorKind Kind, string Name, double? Value, string Unit)` — `ComponentType` ∈ {"CPU","GPU","Memória","Placa-mãe","Disco"}.
  - `sealed record SensorSnapshot(DateTimeOffset At, IReadOnlyList<SensorReading> Readings)`
  - `interface ISensorProvider : IDisposable { IReadOnlyList<SensorReading> Poll(); }`
  - `sealed class RingBuffer<T>(int capacity) { void Add(T item); int Count; IReadOnlyList<T> ToList(); }` — sobrescreve o mais antigo; `ToList` em ordem cronológica.
  - `sealed class MonitoringEngine(ISensorProvider provider, ILogger<MonitoringEngine> log, TimeProvider time) : IAsyncDisposable` com `event Action<SensorSnapshot>? SnapshotReady; void Start(TimeSpan interval); Task StopAsync(); SensorSnapshot? Latest; int ConsecutiveFailures;` — laço com `PeriodicTimer` numa `Task` de fundo; histórico em `RingBuffer<SensorSnapshot>` de 600 posições. Exceção em `Poll()` → registra no log, incrementa `ConsecutiveFailures`, **não** publica snapshot, continua.

- [ ] **Step 1: Testes que falham** (`FakeProvider` com fila de respostas/exceções; `FakeTimeProvider` de `Microsoft.Extensions.TimeProvider.Testing`)

```csharp
[Fact] public void RingBuffer_OverCapacity_KeepsNewestInOrder()
{ var b = new RingBuffer<int>(3); foreach (var i in new[]{1,2,3,4,5}) b.Add(i); Assert.Equal([3,4,5], b.ToList()); }

[Fact] public async Task Engine_PublishesSnapshotEachTick()
{ /* start 1 s, avançar o tempo 3 s */ Assert.Equal(3, received.Count); }

[Fact] public async Task Engine_ProviderThrows_KeepsRunning()
{ /* fake: ok, throw, ok */ Assert.Equal(2, received.Count); Assert.Equal(0, engine.ConsecutiveFailures); }

[Fact] public async Task Engine_NullValue_IsPublishedAsNull()
{ /* fake devolve leitura com Value=null */ Assert.Null(received[0].Readings[0].Value); }

[Fact] public async Task Engine_StopAsync_StopsTicking()
{ /* parar, avançar 5 s */ Assert.Equal(countBeforeStop, received.Count); }
```

- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~RingBuffer|FullyQualifiedName~MonitoringEngine"` → FALHA.
- [ ] **Step 3: Implementar.** `ConsecutiveFailures` zera após um `Poll()` bem-sucedido.
- [ ] **Step 4:** mesmo comando → aprovados.
- [ ] **Step 5: Commit** `feat(core): motor de monitoramento com buffer limitado`

---

### Task 5: Tradução de códigos WMI (funções puras)

**Files:**
- Create: `src/AfsBench.Windows/Inventory/WmiMappings.cs`
- Test: `tests/AfsBench.Windows.Tests/WmiMappingsTests.cs`

**Interfaces:**
- Produces `static class WmiMappings`:
  - `string? MemoryType(uint smbiosMemoryType)` — 24→"DDR3", 26→"DDR4", 34→"DDR5", 0/desconhecido→`null`.
  - `string? DiskMediaType(ushort mediaType)` — `MSFT_PhysicalDisk.MediaType`: 3→"HDD", 4→"SSD", outros→`null`.
  - `string? DiskBusType(ushort busType)` — 7→"USB", 11→"SATA", 17→"NVMe", 8→"RAID", outros→`null`.
  - `string? DiskHealth(ushort healthStatus)` — 0→"Saudável", 1→"Atenção", 2→"Crítico".
  - `long? GpuVram(uint? wmiAdapterRam, long? registryQwMemorySize)` — prefere o registro (`HardwareInformation.qwMemorySize`); o valor WMI trava em 4 GB, então só é usado se o registro faltar **e** o valor for < 4 294 967 295.
  - `DateOnly? ParseCimDate(string? cim)` — `"20240315000000.000000+000"` → 15/03/2024; inválido → `null`.
  - `string? Clean(string? s)` — tira espaços; `""`, `"To Be Filled By O.E.M."`, `"Default string"`, `"Unknown"` → `null` (comum em placas X99 chinesas).

- [ ] **Step 1: Testes que falham**

```csharp
[Theory, InlineData(26u,"DDR4"), InlineData(34u,"DDR5"), InlineData(0u,null)]
public void MemoryType_Maps(uint code, string? expected) => Assert.Equal(expected, WmiMappings.MemoryType(code));
[Fact] public void GpuVram_PrefersRegistry() => Assert.Equal(8L<<30, WmiMappings.GpuVram(4_294_967_295, 8L<<30));
[Fact] public void GpuVram_WmiCapped_NoRegistry_IsNull() => Assert.Null(WmiMappings.GpuVram(4_294_967_295, null));
[Fact] public void GpuVram_SmallCard_UsesWmi() => Assert.Equal(2L<<30, WmiMappings.GpuVram(2_147_483_648, null));
[Fact] public void ParseCimDate_Valid() => Assert.Equal(new DateOnly(2024,3,15), WmiMappings.ParseCimDate("20240315000000.000000+000"));
[Theory, InlineData("To Be Filled By O.E.M."), InlineData("Default string"), InlineData("  ")]
public void Clean_Placeholder_IsNull(string s) => Assert.Null(WmiMappings.Clean(s));
[Fact] public void DiskBusType_Nvme() => Assert.Equal("NVMe", WmiMappings.DiskBusType(17));
```

- [ ] **Step 2:** `dotnet test tests/AfsBench.Windows.Tests --filter "FullyQualifiedName~WmiMappings"` → FALHA.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4:** mesmo comando → aprovados.
- [ ] **Step 5: Commit** `feat(windows): tradução de códigos WMI`

---

### Task 6: Coletor de inventário do Windows (incluindo monitores)

**Files:**
- Create: `src/AfsBench.Windows/Inventory/WmiInventoryCollector.cs`, `DisplayCollector.cs`
- Test: `tests/AfsBench.Windows.Tests/InventoryCollectorHardwareTests.cs` (`[Trait("Category","Hardware")]`)

**Interfaces:**
- Consumes: records do Task 2, `WmiMappings` do Task 5.
- Produces:
  - `sealed class WmiInventoryCollector(DisplayCollector displays) : IInventoryCollector`. Fontes: `Win32_OperatingSystem`, `Win32_BaseBoard`, `Win32_BIOS`, `Win32_Processor` (+ `System.Runtime.Intrinsics.X86.*.IsSupported` para `InstructionSets`: SSE4.2, AVX, AVX2, AVX-512F, FMA), `Win32_PhysicalMemory`, `root\Microsoft\Windows\Storage: MSFT_PhysicalDisk` + `MSFT_StorageReliabilityCounter` (temperatura, horas ligado, desgaste — precisa de administrador; sem permissão ficam `null`), `Win32_VideoController` + chave de registro da classe de vídeo (`HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\NNNN\HardwareInformation.qwMemorySize`, casando por `MatchingDeviceId`). Cada consulta WMI roda em `Task.Run`, com timeout de 10 s; uma consulta que falha deixa só aquela seção vazia/`null` (e registra no log), nunca derruba a análise.
  - `sealed class DisplayCollector { IReadOnlyList<MonitorInfo> Collect(); }` — `EnumDisplayDevices` (adaptador + monitor ativo), `EnumDisplaySettings(ENUM_CURRENT_SETTINGS)` para resolução/Hz atual, varredura de `EnumDisplaySettings(i)` para o maior Hz suportado **na resolução atual**; fabricante/modelo/serial via `root\wmi: WmiMonitorID` (arrays de `ushort` → string). P/Invoke via `LibraryImport`.
  - HDR e faixa de VRR: **fora desta fase** (campos não existem ainda).

- [ ] **Step 1: Testes de hardware (falham)** — rodam nesta máquina (R5 5500 + RTX 5060)

```csharp
[Fact, Trait("Category","Hardware")] public async Task Collect_FindsThisMachine()
{
    var inv = await new WmiInventoryCollector(new DisplayCollector()).CollectAsync(default);
    Assert.Contains(inv.Cpus, c => c.Name.Contains("Ryzen"));
    Assert.Contains(inv.Gpus, g => g.Name.Contains("RTX 5060") && g.VramBytes >= 7L << 30);
    Assert.NotEmpty(inv.Memory); Assert.NotEmpty(inv.Disks);
    Assert.NotNull(inv.Board.Model);
}
[Fact, Trait("Category","Hardware")] public void Displays_HaveRefreshRate()
{
    var m = new DisplayCollector().Collect();
    Assert.NotEmpty(m); Assert.All(m, x => { Assert.True(x.CurrentRefreshHz > 0); Assert.True(x.MaxRefreshHz >= x.CurrentRefreshHz); });
}
[Fact, Trait("Category","Hardware")] public async Task Collect_IsFast()
{ var sw = Stopwatch.StartNew(); await new WmiInventoryCollector(new DisplayCollector()).CollectAsync(default); Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5)); }
```

- [ ] **Step 2:** `dotnet test tests/AfsBench.Windows.Tests --filter "Category=Hardware"` → FALHA.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4:** mesmo comando → aprovados. Imprimir o inventário coletado no output do teste e conferir à mão contra o Gerenciador de Tarefas (modelo da placa, pentes, discos, monitor 60 Hz).
- [ ] **Step 5: Commit** `feat(windows): coletor de inventário e monitores`

---

### Task 7: Provedor de sensores LibreHardwareMonitor + segurança de carregamento

**Files:**
- Create: `src/AfsBench.Windows/Sensors/LhmSensorProvider.cs`, `Security/NativeLoadHardening.cs`, `AdminStatus.cs`
- Test: `tests/AfsBench.Windows.Tests/LhmSensorProviderHardwareTests.cs`, `LhmMappingTests.cs`

**Interfaces:**
- Consumes: `ISensorProvider`, `SensorReading`, `SensorKind` (Task 4).
- Produces:
  - `sealed class LhmSensorProvider : ISensorProvider` — `Computer` com CPU, GPU, Memória, Placa-mãe, Armazenamento ligados; `Open()` no construtor; `Poll()` chama `Update()` em cada hardware (e sub-hardware) e converte cada sensor. `Id` = `sensor.Identifier.ToString()`. `Value` = `null` se o sensor devolver `null` ou `NaN`.
  - `static SensorKind LhmMapping.Map(LibreHardwareMonitor.Hardware.SensorType t)` e `static string LhmMapping.ComponentType(HardwareType t)` (públicos para teste).
  - `static class NativeLoadHardening { static void Apply(); }` — `SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_APPLICATION_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32)`; chamado como primeira linha de `Program.Main`. Mais `[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]` em Windows e App.
  - `static class AdminStatus { static bool IsElevated(); }`

- [ ] **Step 1: Investigar o driver.** Ler as notas da versão fixada do LibreHardwareMonitorLib: as versões recentes usam o driver **PawnIO** para temperatura de CPU/placa-mãe. Se ele precisar ser instalado à parte, **parar e perguntar ao Lucas** antes de instalar qualquer driver; anotar a conclusão em `docs/notas/sensores.md`.
- [ ] **Step 2: Testes que falham**

```csharp
[Theory, InlineData(SensorType.Temperature, SensorKind.Temperature), InlineData(SensorType.Load, SensorKind.Load), InlineData(SensorType.Clock, SensorKind.Clock), InlineData(SensorType.Power, SensorKind.Power)]
public void Map_SensorType(SensorType t, SensorKind k) => Assert.Equal(k, LhmMapping.Map(t));
[Fact] public void ComponentType_GpuNvidia() => Assert.Equal("GPU", LhmMapping.ComponentType(HardwareType.GpuNvidia));

[Fact, Trait("Category","Hardware")] public void Poll_ReadsGpuTemperature()
{ using var p = new LhmSensorProvider(); var r = p.Poll(); Assert.Contains(r, x => x.ComponentType=="GPU" && x.Kind==SensorKind.Temperature && x.Value is > 15 and < 110); }

[Fact, Trait("Category","Hardware")] public void Poll_ReadsCpuTemperature_WhenElevated()
{ Assert.SkipUnless(AdminStatus.IsElevated(), "precisa de administrador");
  using var p = new LhmSensorProvider(); Assert.Contains(p.Poll(), x => x.ComponentType=="CPU" && x.Kind==SensorKind.Temperature && x.Value is > 15 and < 110); }

[Fact, Trait("Category","Hardware")] public void Poll_IsCheap()
{ using var p = new LhmSensorProvider(); p.Poll(); var sw = Stopwatch.StartNew(); for (var i=0;i<10;i++) p.Poll(); Assert.True(sw.ElapsedMilliseconds/10 < 50); }
```

- [ ] **Step 3:** `dotnet test tests/AfsBench.Windows.Tests --filter "FullyQualifiedName~Lhm"` → FALHA.
- [ ] **Step 4: Implementar.**
- [ ] **Step 5:** rodar o mesmo comando num terminal **como administrador** → todos aprovados (o de CPU não pode ser pulado).
- [ ] **Step 6: Commit** `feat(windows): sensores via LibreHardwareMonitor e carregamento seguro de DLLs`

---

### Task 8: Casca do aplicativo (janela, navegação, tema provisório, logs, administrador)

**Files:**
- Create: `src/AfsBench.App/app.manifest`, `Program.cs`, `App.axaml(.cs)`, `Theme/Provisional.axaml`, `Logging/FileLogger.cs`, `ViewModels/ShellViewModel.cs`, `Views/ShellView.axaml`
- Test: `tests/AfsBench.App.Tests/ShellViewModelTests.cs`

**Interfaces:**
- Consumes: `AppPaths`, `SettingsStore` (Task 3), `AdminStatus` (Task 7).
- Produces:
  - `ShellViewModel(Func<bool> isElevated, HardwareViewModel hardware, SensorsViewModel sensors)` com `ObservableObject CurrentPage`, `IReadOnlyList<NavItem> NavItems` (`NavItem(string Title, string Icon, ObservableObject Page)`), `bool ShowAdminWarning`, `string AdminWarningText = "Sem permissão de administrador: temperaturas de CPU e da placa-mãe não vão aparecer."`. Itens de navegação desta fase: "Visão geral" (aponta para Hardware por enquanto), "Hardware", "Sensores". (Os demais itens entram nas fases deles.)
  - `FileLogger` — `ILoggerProvider` simples gravando em `AppPaths.LogsDir\afsbench-yyyyMMdd.log`, mantendo os 7 arquivos mais recentes; registra só nível Information ou acima; não registra números de série.
  - Manifesto: `requireAdministrator`, `supportedOS` Windows 10/11, `dpiAwareness PerMonitorV2`.
  - `Program.Main`: `NativeLoadHardening.Apply()` → cultura `pt-BR` em `CultureInfo.DefaultThreadCurrentCulture/UICulture` → Avalonia. Composição manual de dependências em `App.OnFrameworkInitializationCompleted` (sem contêiner de DI nesta fase).
  - Tema provisório: fundo `#0E0B14`, superfície `#1A1424`, acento `#8B5CF6`, texto `#F3F0FA`; Fluent escuro do Avalonia por baixo. Tudo em recursos nomeados (`Afs.Background`, `Afs.Surface`, `Afs.Accent`, `Afs.Text`) para o visual final só trocar valores.
  - Telemetria do Avalonia/qualquer envio de rede: desligado.

- [ ] **Step 1: Testes que falham**

```csharp
[Fact] public void Shell_NotAdmin_ShowsWarning() => Assert.True(new ShellViewModel(() => false, Hw(), Sens()).ShowAdminWarning);
[Fact] public void Shell_Admin_HidesWarning() => Assert.False(new ShellViewModel(() => true, Hw(), Sens()).ShowAdminWarning);
[Fact] public void Shell_NavItems_InPortuguese() => Assert.Equal(["Visão geral","Hardware","Sensores"], new ShellViewModel(() => true, Hw(), Sens()).NavItems.Select(n => n.Title));
```

- [ ] **Step 2:** `dotnet test tests/AfsBench.App.Tests` → FALHA.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4:** testes aprovados; `dotnet run --project src/AfsBench.App` pede UAC e abre a janela com a barra lateral e o tema provisório. O caso sem administrador é provado pelo teste `Shell_NotAdmin_ShowsWarning`.
- [ ] **Step 5: Commit** `feat(app): casca com navegação, tema provisório, logs e aviso de administrador`

---

### Task 9: Telas de Hardware e Sensores

**Files:**
- Create: `ViewModels/HardwareViewModel.cs`, `SensorsViewModel.cs`, `SensorRowViewModel.cs`, `Views/HardwareView.axaml`, `Views/SensorsView.axaml`
- Test: `tests/AfsBench.App.Tests/HardwareViewModelTests.cs`, `SensorsViewModelTests.cs`

**Interfaces:**
- Consumes: `IInventoryCollector`, `InventoryStore`, `HardwareFingerprint` (Tasks 2–3), `MonitoringEngine`, `SensorSnapshot` (Task 4), `Units` (Task 2).
- Produces:
  - `HardwareViewModel(IInventoryCollector collector, InventoryStore store, ILogger log)`:
    - `HardwareInventory? Inventory`, `bool IsBusy`, `bool HardwareChanged`, `string? StatusText`.
    - `Task InitializeAsync()` — carrega o salvo **imediatamente** (tela aparece com ele); depois, em segundo plano, coleta e compara impressões digitais; se diferente → `HardwareChanged = true`, `StatusText = "Detectei hardware diferente do salvo. Quer analisar de novo?"` (não substitui o salvo sozinho). Sem salvo → `StatusText = "Nenhuma análise ainda. Clique em Analisar."`.
    - `IAsyncRelayCommand AnalyzeCommand` ("Analisar") — `IsBusy` durante; salva; `HardwareChanged = false`; erro → `StatusText = "Não foi possível concluir a análise. Detalhes no log."`.
    - Tela: seções Sistema, Placa-mãe, Processador, Memória (um cartão por pente), Armazenamento (um por disco), Placa de vídeo, Monitores. Campos `null` usam `Units`/"sem leitura".
  - `SensorRowViewModel(string id)` com `Name`, `ComponentName`, `ValueText` (observáveis).
  - `SensorsViewModel(MonitoringEngine engine, Action<Action> postToUi)` — mantém `ObservableCollection<SensorGroup>` agrupado por componente. A cada snapshot: **atualiza linhas existentes por `Id`**, adiciona novas, remove as que sumiram; nunca recria a coleção. `postToUi` = `Dispatcher.UIThread.Post` no app; execução direta nos testes. O motor roda o tempo todo enquanto o app está aberto (será a base da tela de live), no intervalo das configurações.

- [ ] **Step 1: Testes que falham** (fakes de coletor e store em pasta temporária)

```csharp
[Fact] public async Task Init_ShowsSavedImmediately_ThenFlagsChange()
{ store.Save(Sample()); collector.Next = Sample() with { Gpus = [Gt710()] };
  await vm.InitializeAsync(); Assert.NotNull(vm.Inventory); Assert.True(vm.HardwareChanged); }
[Fact] public async Task Init_SameHardware_NoFlag()
{ store.Save(Sample()); collector.Next = Sample(); await vm.InitializeAsync(); Assert.False(vm.HardwareChanged); }
[Fact] public async Task Analyze_SavesAndClearsFlag()
{ collector.Next = Sample(); await vm.AnalyzeCommand.ExecuteAsync(null); Assert.NotNull(store.Load()); Assert.False(vm.HardwareChanged); Assert.False(vm.IsBusy); }
[Fact] public async Task Analyze_CollectorThrows_ShowsMessage()
{ collector.Throw = true; await vm.AnalyzeCommand.ExecuteAsync(null); Assert.Equal("Não foi possível concluir a análise. Detalhes no log.", vm.StatusText); Assert.False(vm.IsBusy); }

[Fact] public void Sensors_UpdatesRowsInPlace()
{ Push(Reading("cpu/temp", 50)); var row = vm.Groups[0].Rows[0]; Push(Reading("cpu/temp", 63.5));
  Assert.Same(row, vm.Groups[0].Rows[0]); Assert.Equal("63,5 °C", row.ValueText); }
[Fact] public void SensorRow_NullValue_ShowsSemLeitura() { Push(Reading("gpu/hotspot", null)); Assert.Equal("sem leitura", vm.Groups[0].Rows[0].ValueText); }
[Fact] public void Sensors_RemovesVanishedSensor() { Push(Reading("a",1), Reading("b",2)); Push(Reading("a",1)); Assert.Single(vm.Groups[0].Rows); }
```

- [ ] **Step 2:** `dotnet test tests/AfsBench.App.Tests` → FALHA.
- [ ] **Step 3: Implementar** ViewModels e Views.
- [ ] **Step 4:** testes aprovados; abrir o app e conferir: inventário completo desta máquina; sensores atualizando a cada 1 s sem piscar a lista.
- [ ] **Step 5: Commit** `feat(app): telas de Hardware e Sensores`

---

### Task 10: Pacote portátil e verificação das metas de desempenho

**Files:**
- Create: `scripts/publicar.ps1`, `scripts/medir-desempenho.ps1`, `docs/notas/desempenho-fase1.md`

**Interfaces:**
- Consumes: app completo.
- Produces: pasta `publish/AfsBench/` autocontida (`dotnet publish src/AfsBench.App -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true`; **sem** single-file que extrai DLLs para pasta temporária).

- [ ] **Step 1:** `scripts/publicar.ps1` gera a pasta; conferir que `AfsBench.exe` abre num terminal sem .NET no PATH.
- [ ] **Step 2:** `scripts/medir-desempenho.ps1`: inicia o exe, mede tempo até a janela principal aparecer (`MainWindowHandle != 0`), depois amostra `TotalProcessorTime` e `WorkingSet64` por 60 s na tela de Sensores. Saída esperada: tempo de abertura < 1 s (com inventário salvo), CPU média < 1%, RAM ≤ ~150 MB.
- [ ] **Step 3:** Se alguma meta falhar: medir com `dotnet-counters`/`dotnet-trace`, corrigir a causa (não relaxar a meta sem perguntar ao Lucas), repetir.
- [ ] **Step 4:** Registrar os números medidos em `docs/notas/desempenho-fase1.md`.
- [ ] **Step 5: Commit** `chore: pacote portátil e medição de desempenho da fase 1`
