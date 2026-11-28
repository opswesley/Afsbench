using AfsBench.App.Logging;
using AfsBench.App.Overlay;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Reports;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using AfsBench.Windows;
using AfsBench.Windows.Drivers;
using AfsBench.Windows.Games;
using AfsBench.Windows.Inventory;
using AfsBench.Windows.Sensors;
using AfsBench.Windows.Testing;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Sharing;
using AfsBench.Core.Benchmarks.Engines;
using AfsBench.Windows.Benchmarks;
using AfsBench.Core.Optimization;
using AfsBench.Windows.Optimization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace AfsBench.App;

public partial class App : Application
{
    /// <summary>O Windows está no modo claro? Sem a informação, assume escuro.</summary>
    private bool SystemIsLight() =>
        PlatformSettings?.GetColorValues().ThemeVariant == Avalonia.Platform.PlatformThemeVariant.Light;

    private ILoggerFactory? loggerFactory;
    private MonitoringEngine? engine;
    private LhmSensorProvider? sensorProvider;
    private TestsViewModel? tests;
    private MemoryViewModel? memory;
    private CpuRamStress? cpuRamLoad;
    private GpuBurn? gpuLoad;
    private GameTracker? gameTracker;
    private RawKeyListener? captureKeys;
    private OverlayController? overlay;
    private NvmlReader? nvml;
    private BenchmarksViewModel? benchmarks;
    private OptimizationSession? optimization;
    private AfsBench.Windows.Devices.DeviceWatcher? devices;
    private AfsBench.App.Devices.ToastWindow? toast;
    private ILogger? optimizationLog;
    private MachineLayoutService? machineLayout;
    private bool shutDown;

    /// <summary>Layout da máquina para os desenhos (slots, PCIe, USB, rede, monitores). Current fica nulo até a primeira leitura.</summary>
    public MachineLayoutService? MachineLayout => machineLayout;

    private long initializeMs;
    private long windowOpenedMs;

    public override void Initialize()
    {
        initializeMs = Program.MsSinceProcessStart;
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var paths = AppPaths.Default;
            var settings = new SettingsStore(paths).Load();
            loggerFactory = LoggerFactory.Create(b => b.AddProvider(new FileLoggerProvider(paths.LogsDir)));
            var log = loggerFactory.CreateLogger<App>();
            // Erro que nenhuma tela tratou: vai para o log e vira um aviso, em vez de o programa sumir sem registro.
            AfsBench.App.Logging.CrashGuard.Install(loggerFactory.CreateLogger("Erros"), message =>
            {
                toast ??= new AfsBench.App.Devices.ToastWindow();
                toast.Notify("Algo deu errado", $"O AfsBench continuou aberto e anotou o erro no log. ({message})", "Icon.alert");
            });
            // Explorer pelo caminho completo (C:\Windows\explorer.exe), nunca procurado pelo PATH.
            var explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            // O Explorer já aberto mostra o arquivo; abrir o navegador daqui o deixaria rodando como administrador.
            void RevealInExplorer(string file)
            {
                try { System.Diagnostics.Process.Start(explorerPath, $"/select,\"{file}\""); }
                catch (Exception ex) { log.LogWarning(ex, "Não foi possível mostrar o relatório na pasta"); }
            }
            // As redes do Início pelo Explorer (abre o navegador padrão como o usuário, não como administrador). Só os
            // endereços fixos do SocialLinks passam; o endereço vai como um argumento só, sem montar linha de comando.
            void OpenSocialUrl(Uri url)
            {
                if (!AfsBench.Core.Social.SocialLinks.IsAllowed(url))
                    return;
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo(explorerPath) { UseShellExecute = false };
                    psi.ArgumentList.Add(url.AbsoluteUri);
                    System.Diagnostics.Process.Start(psi)?.Dispose();
                }
                catch (Exception ex) { log.LogWarning(ex, "Não foi possível abrir {Url}", url); }
            }
            log.LogInformation("AfsBench iniciado (administrador: {Elevated})", AdminStatus.IsElevated());

            var collector = new WmiInventoryCollector(new DisplayCollector(), loggerFactory.CreateLogger<WmiInventoryCollector>());
            var hardware = new HardwareViewModel(collector, new InventoryStore(paths), loggerFactory.CreateLogger<HardwareViewModel>(),
                () => engine?.Latest) { ReadDrives = AfsBench.Windows.Inventory.DriveMap.Read };
            var sensors = new SensorsViewModel(action => Dispatcher.UIThread.Post(action));
            // Instaladores de aberturas anteriores que não foram apagados (o programa fechou no meio, por exemplo).
            // (roda no passo "depois" da abertura escalonada, não junto com a janela)
            void CleanDownloads() => _ = Task.Run(() => AfsBench.Windows.Security.ProtectedFolder.CleanLeftovers(AfsBench.Windows.Drivers.DriverUpdates.DownloadFolder));
            var pawnIo = new PawnIoInstaller(AppContext.BaseDirectory, loggerFactory.CreateLogger<PawnIoInstaller>());
            var uiLog = loggerFactory.CreateLogger("Interface");
            var lastUiWarning = 0L;
            void Post(Action a)
            {
                // Mede quanto a tela demora para atender: se passar de 1 s, os números da live travam.
                var queued = Environment.TickCount64;
                Dispatcher.UIThread.Post(() =>
                {
                    var waited = Environment.TickCount64 - queued;
                    if (waited > 1000 && Environment.TickCount64 - lastUiWarning > 10_000)
                    {
                        lastUiWarning = Environment.TickCount64;
                        uiLog.LogWarning("Tela atrasada: atualização esperou {Waited} ms", waited);
                    }
                    a();
                });
            }
            cpuRamLoad = new CpuRamStress(MemoryStatus.AvailablePhysicalBytes);
            gpuLoad = new GpuBurn();
            var runner = new TestRunner(cpuRamLoad, gpuLoad, new HardwareErrorLog(), TimeProvider.System);
            // Proteção de temperatura dos testes de memória (Testes > Memória RAM e Estabilidade da memória).
            var memoryGuard = new MemoryGuard(() => engine?.Latest, TimeProvider.System);
            var results = new ResultStore(paths);
            var testLog = loggerFactory.CreateLogger<TestRunner>();
            tests = new TestsViewModel(runner, new SettingsStore(paths),
                () => GpuTarget.Pick(hardware.Inventory)?.PnpDeviceId, Post,
                result =>
                {
                    var file = results.Save(result);
                    testLog.LogInformation("Resultado: {Summary} (salvo em {File})", ResultStore.Summary(result), file);
                })
            {
                // Benchmark (ou a Estabilidade da memória) e o teste da memória: o teste ao vivo espera.
                BusyElsewhere = () => benchmarks?.IsRunning == true || memory?.IsChecking == true || memory?.IsMeasuring == true,
                GpuName = () => GpuTarget.Pick(hardware.Inventory)?.Name,
            };
            var progressTick = 0;
            runner.Progress += p =>
            {
                if (p.Lag > MonitoringEngine.SlowPoll)
                    testLog.LogWarning("Teste processou a leitura {Lag:0.0} s atrasado (fila {Pending}, threads {Threads}, tarefas esperando {Queued})",
                        p.Lag.TotalSeconds, runner.Pending, ThreadPool.ThreadCount, ThreadPool.PendingWorkItemCount);
                if (progressTick++ % 30 == 0 || p.Guard.Level != GuardLevel.Ok)
                    testLog.LogInformation("Teste: {Stage}, faltam {Left}, CPU {Cpu}, GPU {Gpu}, FPS {Fps}{Guard}",
                        p.Stage, $"{(int)p.TotalRemaining.TotalMinutes:00}:{p.TotalRemaining.Seconds:00}", Units.Format(SensorPicker.CpuTemp(p.Snapshot), "°C", 1),
                        Units.Format(SensorPicker.GpuTemp(p.Snapshot), "°C", 1), p.Fps?.ToString("0") ?? "-",
                        p.Guard.Message is { } m ? " | " + m : "");
            };
            var memoryChecks = new MemoryCheckStore(paths);
            memory = new MemoryViewModel(() => hardware.Inventory, ct => MemorySpeed.MeasureAsync(ct, () => MemoryStatus.AvailablePhysicalBytes()),
                (passes, progress, ct) => new MemoryCheck(MemoryStatus.AvailablePhysicalBytes).RunAsync(passes, progress, ct), Post)
            {
                AvailableBytes = MemoryStatus.AvailablePhysicalBytes,
                Guard = memoryGuard,
                LoadLast = memoryChecks.Load,
                SaveLast = memoryChecks.Save,
                // Benchmark e teste de memória juntos atrapalham os dois (a banda mede a memória que o teste ocupa).
                // Também espera o teste de estresse (Testes ao vivo ou a Estabilidade de Benchmarks, que usa o mesmo motor).
                BenchmarkRunning = () => benchmarks?.IsRunning == true || runner.IsRunning,
            };
            var settingsStore = new SettingsStore(paths);
            var gameStore = new GameStore(paths);
            // Nome da placa: a que está trabalhando agora (integrada + dedicada), senão a primeira do inventário.
            (string? Gpu, string? Cpu) GamePartNames() =>
                ((engine?.Latest is { } snap ? SensorPicker.MainGpuName(snap) : null) ?? hardware.Inventory?.Gpus.FirstOrDefault()?.Name,
                 hardware.Inventory?.Cpus.FirstOrDefault()?.Name);
            var gameWindows = new GameWindowInfo();
            void WarmGameWindows() => _ = Task.Run(gameWindows.WarmUp); // lê Steam, Epic, GOG e Ubisoft em segundo plano
            gameTracker = new GameTracker(new EtwFrameSource(), gameWindows, gameStore, settingsStore.Load,
                GamePartNames, TimeProvider.System);
            // Motivo real do corte de clock (NVIDIA): o gargalo térmico deixa de ser só pela temperatura.
            var tracker = gameTracker;
            gpuProfileFile = Path.Combine(paths.Root, "gpu-perfil.txt");
            void OpenNvml() => _ = Task.Run(() =>
            {
                nvml = NvmlReader.TryOpen();
                if (nvml is { } reader)
                {
                    // Perfil da placa que ficou aplicado (o AfsBench caiu ou o PC não reiniciou): volta ao padrão.
                    ResetGpuProfileIfMarked();
                    tracker.GpuThermalThrottle = reader.ThermalThrottle;
                    tracker.GpuPowerLimited = reader.PowerLimited;
                }
            });
            var gameLog = loggerFactory.CreateLogger<GameTracker>();
            gameTracker.SessionSaved += r => gameLog.LogInformation("Partida salva: {Game}, {Min:0}/{Avg:0}/{Max:0} FPS, {Secs:0} s medidos",
                r.Game.Name, r.Fps.Min, r.Fps.Average, r.Fps.Max, r.Fps.Measured.TotalSeconds);
            gameTracker.CaptureSaved += r => gameLog.LogInformation("Gravação salva: {Game}, {Min:0}/{Avg:0}/{Max:0} FPS",
                r.Game.Name, r.Fps.Min, r.Fps.Average, r.Fps.Max);
            gameTracker.Trace += line => gameLog.LogInformation("{Line}", line);
            var gameNames = GamePartNames;
            overlay = new OverlayController(gameTracker, settingsStore, () => IsSensorStale() ? null : engine?.Latest, gameNames, Post);
            var games = new GamesViewModel(gameTracker, gameStore, settingsStore, Post, overlay.Refresh, overlay.ShowPreview)
            {
                // Relatório só de jogos (um ou todos), salvo junto com os outros relatórios.
                MakeGamesReport = exe => ReportBuilder.Save(paths, new ReportData(DateTimeOffset.Now,
                    hardware.Inventory ?? new InventoryStore(paths).Load(), [],
                    [.. gameStore.LoadSessions().Where(x => IsGame(x.Game))], [.. gameStore.LoadCaptures().Where(x => IsGame(x.Game))],
                    new BenchmarkStore(paths).LoadAll(), settingsStore.Load().GameNotes, Kind: ReportKind.Jogos, OnlyExe: exe)),
                RevealFile = RevealInExplorer,
                LogReportError = ex => log.LogError(ex, "Erro ao gerar o relatório de jogos"),
            };
            // Tecla de gravar e tecla do overlay (escolhidas em Configurações, aba Teclas); o jogo continua recebendo a
            // tecla. Com o painel esperando uma tecla nova, ela vai para ele e não para a tela de jogos.
            Func<int, bool> settingsTakesKey = _ => false;
            captureKeys = new RawKeyListener();
            captureKeys.KeyDown += vk => Post(() =>
            {
                if (!settingsTakesKey(vk))
                    games.OnKey(vk);
            });
            // Benchmarks: mesma guarda e mesmos limites do estresse; o teste de GPU usa a placa com mais memória.
            var benchRunner = new BenchmarkRunner(TimeProvider.System, () => engine?.Latest, () => GpuTarget.Pick(hardware.Inventory)?.Name);
            // Disco e carregamento: na unidade do Windows usa a pasta do AfsBench; em outra unidade, uma pasta própria nela.
            string BenchDir(string? root, string name) =>
                root is null || root.Equals(Path.GetPathRoot(paths.Root), StringComparison.OrdinalIgnoreCase)
                    ? Path.Combine(paths.Root, name)
                    : Path.Combine(root, "AfsBench-" + name);
            IBenchmarkEngine EngineFor(BenchmarkDefinition d, string? drive, long diskMb) =>
                d == BenchmarkCatalog.CpuMulti ? new CpuRenderEngine(Environment.ProcessorCount)
                : d == BenchmarkCatalog.CpuSingle ? new CpuRenderEngine(1)
                : d == BenchmarkCatalog.CpuGame ? new CpuGameEngine()
                : d == BenchmarkCatalog.GpuScene ? new GpuChildEngine(GpuChild.Scene, Environment.ProcessPath!, GpuTarget.Pick(hardware.Inventory)?.Name)
                : d == BenchmarkCatalog.GpuRt ? new GpuChildEngine(GpuChild.Raytrace, Environment.ProcessPath!, GpuTarget.Pick(hardware.Inventory)?.Name)
                : d == BenchmarkCatalog.MapLoad ? new MapLoadEngine(BenchDir(drive, "bench-carregamento"))
                : d == BenchmarkCatalog.RamBandwidth ? MemorySpeedEngine.Bandwidth()
                : d == BenchmarkCatalog.RamLatency ? MemorySpeedEngine.Latency()
                : new DiskEngine(BenchDir(drive, "bench-disco"), diskMb);
            GuardLimits BenchLimits() => new(
                ThermalLimits.CpuLimit(engine?.Latest is { } snap ? ThermalLimits.DetectCpuTjMax(snap) : null, null), ThermalLimits.GpuLimit(null));
            // Estabilidade: o mesmo TestRunner dos Testes ao vivo (o mesmo motor e a mesma guarda, já recebendo as leituras).
            // O teste da memória é o mesmo da tela Memória RAM, e o resultado vale também como o último teste de lá.
            var stabilityRunner = new StabilityRunner(runner) { MemoryGuard = memoryGuard };
            var stabilityLog = loggerFactory.CreateLogger("Estabilidade");
            benchmarks = new BenchmarksViewModel(benchRunner, new BenchmarkStore(paths), EngineFor, BenchLimits, GamePartNames,
                () => tests.GpuProtected, () => runner.IsRunning || memory?.IsChecking == true || memory?.IsMeasuring == true, Post)
            {
                Stability = stabilityRunner,
                StabilityOptions = () => new RunOptions(GpuProtected: tests.GpuProtected, GpuAdapterName: GpuTarget.Pick(hardware.Inventory)?.Name),
                MemoryCheck = (passes, progress, ct) => new MemoryCheck(MemoryStatus.AvailablePhysicalBytes).RunAsync(passes, progress, ct),
                SaveMemoryCheck = memoryChecks.Save,
                Inventory = () => hardware.Inventory,
                Layout = () => machineLayout?.Current,
                DriveCards = () => hardware.Drives,
                Log = (text, ex) =>
                {
                    if (ex is null)
                        stabilityLog.LogWarning("{Text}", text);
                    else
                        stabilityLog.LogError(ex, "{Text}", text);
                },
            };
            var benchmarksVm = benchmarks;
            // A ficha e os desenhos de Benchmarks acompanham o inventário e as unidades quando chegam.
            hardware.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(HardwareViewModel.Inventory) or nameof(HardwareViewModel.Drives))
                    benchmarksVm.RefreshParts();
            };
            var benchLog = loggerFactory.CreateLogger<BenchmarkRunner>();
            benchmarksVm.Finished += r => benchLog.LogInformation("Benchmark {Name}: {Outcome}, nota {Score}, variação {Var}%, CPU máx {Cpu}, GPU máx {Gpu}{Reason}",
                r.Name, r.Outcome, r.Score?.ToString("0") ?? "-", r.VariationPct?.ToString("0.0") ?? "-", r.CpuMaxC?.ToString("0") ?? "-",
                r.GpuMaxC?.ToString("0") ?? "-", r.Reason is { } why ? " | " + why : "");
            // Partidas de programas que não são jogo (salvas antes de entrarem na lista, ou marcadas com NÃO É JOGO) ficam fora do relatório.
            // A lista de ignorados vem de uma leitura só, guardada por 2 s (uma por item lia o arquivo de novo e podia falhar).
            bool IsGame(GameInfo g)
            {
                if (GameDetector.DefaultExcluded.Contains(g.ExeName))
                    return false;
                lock (ignoredLock)
                {
                    if (DateTime.UtcNow - ignoredSnap.At > TimeSpan.FromSeconds(2))
                        ignoredSnap = (DateTime.UtcNow, new HashSet<string>(settingsStore.Load().IgnoredGames, StringComparer.OrdinalIgnoreCase));
                    return !ignoredSnap.Set.Contains(g.ExeName);
                }
            }
            // Modo jogo: se o AfsBench caiu (ou o PC travou) com ele ligado, volta tudo ao normal antes de qualquer coisa.
            optimizationLog = loggerFactory.CreateLogger<OptimizationSession>();
            optimization = new OptimizationSession(new OptimizationJournalStore(paths), WindowsTweaks.All(), new BackgroundApps(), TimeProvider.System);
            string? optimizationStart = null;
            if (optimization.IsOn)
            {
                var undone = optimization.Restore();
                LogOptimization("Modo jogo desfeito na abertura (ficou ligado da última vez)", undone);
                optimizationStart = "Da última vez o AfsBench fechou com o modo jogo ligado. Tudo foi voltado ao normal agora.";
            }
            var optimizationVm = new OptimizationViewModel(optimization, optimizationStart, LogOptimization, StandbyMemory.Purge, new StartupPrograms())
            {
                StandbyBytes = StandbyMemory.StandbyBytes,
                MemoryUsage = MemoryStatus.PhysicalUsage,
                Hags = new HagsSetting(paths),
            };
            var benchStore = new BenchmarkStore(paths);
            var overview = new OverviewViewModel(() => hardware.Inventory, () => (BenchLimits().CpuC, BenchLimits().GpuC), results.LoadAll,
                TimeProvider.System)
            {
                Drives = () => hardware.Drives,
                HasBattery = BatteryPresence.HasBattery,
                PowerPlan = () => Guid.TryParse(new PowerPlanTweak().Capture(), out var plan) ? plan : null,
                Hags = () => new HagsSetting(paths).State,
                PawnIo = LhmSensorProvider.IsPawnIoInstalled,
                PawnIoRunning = LhmSensorProvider.IsPawnIoRunning,
                Processes = () =>
                {
                    var all = System.Diagnostics.Process.GetProcesses();
                    foreach (var p in all) p.Dispose();
                    return all.Length;
                },
                HardwareErrors = since => new HardwareErrorLog().CountSince(since),
                OpenUrl = OpenSocialUrl,
            };
            var networkVm = new NetworkViewModel(AfsBench.Core.Network.NetworkTest.Run, (p, ct) => AfsBench.Core.Network.DnsBenchmark.TestAsync(p, ct),
                ct => AfsBench.Core.Network.Traceroute.RunAsync(NetworkViewModel.RouteTarget, ct), new AfsBench.Windows.Network.DnsSwitcher(paths), Post);
            // Aba Bateria só em notebook (resposta instantânea do Windows; os detalhes vêm do WMI em segundo plano).
            BatteryViewModel? batteryVm = null;
            if (BatteryPresence.HasBattery())
            {
                batteryVm = new BatteryViewModel(BatteryInfo.Read);
            }
            void RefreshBattery() => _ = batteryVm?.RefreshAsync();
            // Jogos das lojas mais os adicionados à mão (abrem pelo Explorer, como os outros).
            IReadOnlyList<LibraryGame> LibraryScan() =>
            [
                .. StoreLibrary.Scan(),
                .. settingsStore.Load().ManualGames.Select(m => new LibraryGame(Path.GetDirectoryName(m.Path) ?? m.Path, m.Name,
                    m.Store ?? LibraryRow.ManualStore, m.Path, Manual: true)),
            ];
            var steamDir = new Lazy<string?>(GameArt.SteamDir);
            // IDs PCI para o guia de overclock (o chipset): lidos uma vez, em segundo plano.
            var pciIds = new Lazy<IReadOnlyList<string>>(ChipsetProbe.PciIds);
            void WarmPciIds() => _ = Task.Run(() => pciIds.Value);
            // Layout da máquina para os desenhos: lido em segundo plano (começa no passo final da abertura); USB e rede relidos a cada 30 s.
            var layoutLog = loggerFactory.CreateLogger("Layout");
            machineLayout = new MachineLayoutService(MachineLayoutProbe.ReadAsync, MachineLayoutProbe.ReadLiveAsync, TimeSpan.FromSeconds(30));
            machineLayout.Error += ex => layoutLog.LogWarning(ex, "Leitura do layout da máquina falhou");
            // O Início redesenha a placa quando o layout chega ou muda (o aviso vem de outra thread).
            var layoutService = machineLayout;
            overview.Layout = () => layoutService.Current;
            overview.Chipset = () => OcGuide.Chipset(hardware.Inventory?.Board.Model, pciIds.IsValueCreated ? pciIds.Value : []);
            overview.Battery = () => batteryVm?.Cards.FirstOrDefault()?.Report.Metrics ?? [];
            machineLayout.Changed += _ => Dispatcher.UIThread.Post(overview.Refresh);
            // USB e rede do mapa só são relidos com o Início ou o Hardware na tela (que mostram isso); ao abrir, relê na hora.
            machineLayout.LiveActive = true;
            // As fichas de Hardware > Peças usam o mesmo layout (PCIe, rede, monitores, instalação).
            hardware.Layout = () => layoutService.Current;
            hardware.Chipset = overview.Chipset;
            machineLayout.Changed += _ => Dispatcher.UIThread.Post(hardware.Refresh);
            // Testes > Memória RAM: os slots vazios e o pente de notebook vêm do layout.
            if (memory is { } memoryVm)
            {
                memoryVm.Layout = () => layoutService.Current;
                machineLayout.Changed += _ => Dispatcher.UIThread.Post(memoryVm.RefreshSummary);
            }
            // Compatibilidade de overclock na BIOS para o relatório completo.
            OcGuideResult OcReport()
            {
                var inv = hardware.Inventory ?? new InventoryStore(paths).Load();
                var board = inv?.Board;
                return OcGuide.Build(inv?.Cpus.FirstOrDefault()?.Name, board?.Manufacturer, board?.Model,
                    OcGuide.Chipset(board?.Model, pciIds.Value), BatteryPresence.HasBattery());
            }
            launcher = new GameLauncher(paths.Root);
            var gameLauncher = launcher;
            // Plano de energia que ficou trocado por um JOGAR (o AfsBench caiu ou fechou com o jogo aberto): volta.
            void RestorePlan() => _ = Task.Run(gameLauncher.RestorePlanIfMarked);
            async Task<string?> PickExe(string title)
            {
                if (desktop.MainWindow?.StorageProvider is not { } sp)
                    return null;
                var picked = await sp.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                {
                    Title = title,
                    AllowMultiple = false,
                    FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("Programa") { Patterns = ["*.exe"] }],
                });
                return picked.Count > 0 ? Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(picked[0]) : null;
            }
            var library = new LibraryViewModel(LibraryScan, () => [.. gameStore.LoadSessions().Where(x => IsGame(x.Game))], GameLauncher.Launch,
                () => games.OverlayEnabled = true, () => optimizationVm.TurnOnCommand.ExecuteAsync(null))
            {
                PickGameFile = async () =>
                {
                    if (desktop.MainWindow?.StorageProvider is not { } sp)
                        return null;
                    var picked = await sp.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                    {
                        Title = "Escolha o jogo (ou o launcher)",
                        AllowMultiple = false,
                        FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("Jogo ou launcher") { Patterns = ["*.exe", "*.jar", "*.lnk", "*.url"] }],
                    });
                    return picked.Count > 0 ? Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(picked[0]) : null;
                },
                AddManual = (name, file, from) =>
                {
                    var cur = settingsStore.Load();
                    // O nome escolhido também vale para as partidas desse .exe (em vez do nome do processo).
                    var names = AppSettings.Editable(cur.GameNames);
                    if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        names[Path.GetFileNameWithoutExtension(file)] = name;
                    settingsStore.Save(cur with { ManualGames = [.. cur.ManualGames, new ManualGame(name, file, from)], GameNames = names });
                },
                RemoveManual = file =>
                {
                    var cur = settingsStore.Load();
                    settingsStore.Save(cur with { ManualGames = [.. cur.ManualGames.Where(m => !m.Path.Equals(file, StringComparison.OrdinalIgnoreCase))] });
                },
                GetProfile = g => settingsStore.Load().LaunchProfiles.TryGetValue(LaunchProfile.KeyOf(g), out var lp) ? lp : new LaunchProfile(),
                SaveProfile = (g, lp) =>
                {
                    var cur = settingsStore.Load();
                    var map = new Dictionary<string, LaunchProfile>(cur.LaunchProfiles, StringComparer.OrdinalIgnoreCase);
                    var had = map.TryGetValue(LaunchProfile.KeyOf(g), out var old) ? old : null;
                    if (lp.IsDefault)
                        map.Remove(LaunchProfile.KeyOf(g));
                    else
                        map[LaunchProfile.KeyOf(g)] = lp;
                    settingsStore.Save(cur with { LaunchProfiles = map });
                    // Placa dedicada e tela cheia ficam no .exe: acerta agora (desmarcar tira o que o AfsBench pôs).
                    if ((had is not null || !lp.IsDefault) && GameLauncher.MainExe(g) is { } exe)
                        gameLauncher.ApplyExeSettings(exe, lp);
                },
                LaunchWithProfile = (g, lp) => gameLauncher.Launch(g, lp) is var o ? (o.Error, o.Notes) : default,
                Watch = (g, lp, status) => Task.Run(() => gameLauncher.WatchAsync(g, lp, s => Dispatcher.UIThread.Post(() => status(s)), CancellationToken.None)),
                PickHelperFile = () => PickExe("Programa que abre junto com o jogo"),
                LoadArt = g =>
                {
                    // Capa da Steam (do cache dela, nada baixado); senão o ícone do .exe em 256 px, ampliado com suavização na tela.
                    if (GameArt.SteamCover(g.LaunchUri, steamDir.Value) is { } cover)
                    {
                        using var fs = File.OpenRead(cover);
                        return new GameArtImage(Avalonia.Media.Imaging.Bitmap.DecodeToWidth(fs, 240, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality), true);
                    }
                    var source = GameLauncher.MainExe(g) ?? (g.LaunchUri is { } u && !u.Contains("://") ? u : null);
                    return source is not null && GameArt.Icon(source) is { } px ? new GameArtImage(ToBitmap(px), false) : null;
                },
            };
            // A varredura das lojas e das capas começa num passo da abertura escalonada (ou quando a aba é aberta antes).
            var libraryReady = new TaskCompletionSource();
            var libraryLoaded = libraryReady.Task;
            void LoadLibrary() => _ = library.RefreshAsync().ContinueWith(_ => libraryReady.TrySetResult(), TaskScheduler.Default);
            _ = libraryLoaded.ContinueWith(_ => Dispatcher.UIThread.Post(games.RefreshRowArt), TaskScheduler.Default);
            // Jogos > Agora: a capa do jogo aberto é a mesma da Biblioteca (já carregada, nada é lido de novo).
            games.FindArt = g => library.ArtFor(g.Name);
            var fpsDb = new FpsDatabase(paths);
            async Task<string?> PickBundle()
            {
                if (desktop.MainWindow?.StorageProvider is not { } sp)
                    return null;
                var picked = await sp.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                {
                    Title = "Importar resultado do AfsBench",
                    AllowMultiple = false,
                    FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("Resultado do AfsBench") { Patterns = ["*" + ResultBundle.Extension] }],
                });
                return picked.Count > 0 ? Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(picked[0]) : null;
            }
            // Resultados: o pacote de agora junta o que já está salvo (inventário sem números de série).
            var compare = new CompareViewModel(
                name => ResultBundle.Create(name, DateTimeOffset.Now, hardware.Inventory ?? new InventoryStore(paths).Load(), benchStore.LoadAll(),
                    results.LoadAll(), [.. gameStore.LoadSessions().Where(x => IsGame(x.Game))], [.. gameStore.LoadCaptures().Where(x => IsGame(x.Game))]),
                new BundleStore(paths),
                () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AfsBench"),
                async () =>
                {
                    if (desktop.MainWindow?.StorageProvider is not { } sp)
                        return null;
                    var picked = await sp.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                    {
                        Title = "Importar resultado do AfsBench",
                        AllowMultiple = false,
                        FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("Resultado do AfsBench") { Patterns = ["*" + ResultBundle.Extension] }],
                    });
                    return picked.Count > 0 ? Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(picked[0]) : null;
                },
                file =>
                {
                    try { System.Diagnostics.Process.Start(explorerPath, $"/select,\"{file}\""); }
                    catch (Exception ex) { log.LogWarning(ex, "Não foi possível mostrar o arquivo exportado"); }
                });
            // Perfis da placa: um arquivo marca que há perfil aplicado; fechar o AfsBench (ou abrir depois de cair) volta ao padrão.
            var gpuProfileMark = gpuProfileFile;
            var tuning = new GpuTuningViewModel(() => nvml is { } r ? new NvmlTuner(r) : null, () => tests.GpuProtected, on =>
            {
                try
                {
                    if (on) File.WriteAllText(gpuProfileMark, DateTimeOffset.Now.ToString("o"));
                    else File.Delete(gpuProfileMark);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log.LogWarning(ex, "Não deu para anotar o perfil da placa"); }
            });
            var gpuVm = new GpuViewModel(() => hardware.Inventory, GpuCaps.Read, () => nvml?.Details(), Post) { Tuning = tuning };
            // Capas do FPS esperado: a da Biblioteca; senão a guardada em "capas"; senão baixa a oficial uma vez e guarda.
            var covers = new GameCoverProvider(name => library.ArtFor(name), new CoverCache(paths.CoversDir), new WebCoverDownloader());
            var estimate = new EstimateViewModel(() => hardware.Inventory ?? new InventoryStore(paths).Load(), benchStore.LoadAll, () => [.. gameStore.LoadSessions().Where(x => IsGame(x.Game))])
                {
                    Database = fpsDb.Load,
                    // Capas ou tabela: a escolha fica nas configurações.
                    LoadView = () => settingsStore.Load().EstimateView,
                    SaveView = v => settingsStore.Save(settingsStore.Load() with { EstimateView = v }),
                    LoadArt = covers.Find,
                    // Espera a Biblioteca terminar de carregar: o que ela já tem não precisa ser baixado.
                    FetchArt = async name =>
                    {
                        await libraryLoaded.ContinueWith(_ => { }, TaskScheduler.Default);
                        return await covers.FetchAsync(name);
                    },
                    Layout = () => layoutService.Current,
                    // O banco exportado leva as partidas deste PC e as já importadas (o arquivo principal pode morar no HD externo).
                    ExportDatabase = () => BundleStore.Write(ResultBundle.Create($"Banco de FPS {Environment.MachineName}", DateTimeOffset.Now,
                        hardware.Inventory ?? new InventoryStore(paths).Load(), benchStore.LoadAll(), results.LoadAll(),
                        [.. gameStore.LoadSessions().Where(x => IsGame(x.Game)).Concat(fpsDb.Load()).DistinctBy(x => x.Id)],
                        [.. gameStore.LoadCaptures().Where(x => IsGame(x.Game))]),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AfsBench")),
                    ImportDatabase = async () =>
                    {
                        if (await PickBundle() is not { } file || BundleStore.Read(file) is not { } bundle)
                            return null;
                        return (fpsDb.Import(bundle, gameStore.LoadSessions().Select(x => x.Id)), bundle.Name);
                    },
                };
            // O risco dos Hz na tabela segue o monitor principal (o aviso vem de outra thread).
            machineLayout.Changed += _ => Dispatcher.UIThread.Post(estimate.RefreshMonitor);
            // As capas da Biblioteca chegam depois: quando ela termina de carregar, a aba relê as imagens.
            _ = libraryLoaded.ContinueWith(_ => Dispatcher.UIThread.Post(estimate.RefreshArt), TaskScheduler.Default);
            var shell = new ShellViewModel(AdminStatus.IsElevated, hardware, sensors, pawnIo, tests, memory, games, benchmarksVm, optimizationVm, overview, gpuVm, networkVm, batteryVm, new AppsViewModel(() => hardware.Inventory), library, compare,
                estimate, new DriversViewModel(),
                new OcGuideViewModel(() => hardware.Inventory ?? new InventoryStore(paths).Load(), () => pciIds.Value, BatteryPresence.HasBattery))
            {
                MakeReport = () => ReportBuilder.Save(paths, new ReportData(DateTimeOffset.Now,
                    hardware.Inventory ?? new InventoryStore(paths).Load(), results.LoadAll(),
                    [.. gameStore.LoadSessions().Where(x => IsGame(x.Game))], [.. gameStore.LoadCaptures().Where(x => IsGame(x.Game))],
                    new BenchmarkStore(paths).LoadAll(), settingsStore.Load().GameNotes, OcReport())),
                RevealFile = RevealInExplorer,
                LogReportError = ex => log.LogError(ex, "Erro ao gerar o relatório"),
                // Painel de Configurações: a prévia troca o tema na hora; Aplicar grava só o que o painel cuida, por
                // cima do arquivo de agora (outra tela pode ter salvo outra coisa com o painel aberto).
                MakeSettings = () => new SettingsPanelViewModel(settingsStore.Load(),
                    (ambiente, modo) => AfsBench.App.Theme.ThemeManager.Apply(ambiente, modo, SystemIsLight()),
                    chosen =>
                    {
                        settingsStore.Save(settingsStore.Load() with
                        {
                            Ambiente = chosen.Ambiente,
                            Theme = chosen.Theme,
                            MonitoringIntervalMs = chosen.MonitoringIntervalMs,
                            DeviceToasts = chosen.DeviceToasts,
                            LightMode = chosen.LightMode,
                            CaptureKey = chosen.CaptureKey,
                            OverlayKey = chosen.OverlayKey,
                            ProtectedComponentIds = chosen.ProtectedComponentIds,
                        });
                        AfsBench.App.Theme.ThemeManager.Apply(chosen.Ambiente, chosen.Theme, SystemIsLight());
                        games.RefreshKeys();
                    })
                {
                    SystemIsLight = SystemIsLight,
                    LightPreview = AfsBench.App.Theme.LightMode.Apply,
                    ComponentName = id => hardware.Inventory?.Gpus.FirstOrDefault(g => g.PnpDeviceId == id)?.Name,
                },
            };
            settingsTakesKey = shell.TakeKey;

            log.LogInformation("Abertura: Main {Main} ms, Avalonia {Init} ms, serviços {Services} ms",
                Program.MainStartedMs, initializeMs, Program.MsSinceProcessStart);
            AfsBench.App.Theme.ThemeManager.Apply(settings.Ambiente, settings.Theme, SystemIsLight());
            // Com o modo "Igual ao Windows", acompanha o Windows na hora quando ele troca de claro para escuro.
            if (PlatformSettings is { } platform)
                platform.ColorValuesChanged += (_, _) => Dispatcher.UIThread.Post(() =>
                {
                    var atual = settingsStore.Load();
                    if (atual.Theme == "sistema")
                        AfsBench.App.Theme.ThemeManager.Apply(atual.Ambiente, atual.Theme, SystemIsLight());
                });
            Action beginStartup = () => { };
            desktop.MainWindow = new ShellView { DataContext = shell };
            AfsBench.App.Theme.LightMode.Apply(settings.LightMode);
            desktop.MainWindow.Opened += (_, _) =>
            {
                // Arrastar arquivo para a janela: .afsbench vai para Resultados, jogo (.exe, .jar, atalho) para a Biblioteca.
                void OnDropped(IReadOnlyList<string> files)
                {
                    if (files.FirstOrDefault(f => f.EndsWith(ResultBundle.Extension, StringComparison.OrdinalIgnoreCase)) is { } bundle)
                    {
                        shell.ShowPage(compare);
                        compare.ImportFile(bundle);
                        return;
                    }
                    shell.ShowPage(library);
                    library.Drop(files);
                }
                if (desktop.MainWindow.TryGetPlatformHandle()?.Handle is { } hwnd && hwnd != 0)
                {
                    AfsBench.Windows.Devices.FileDropNative.Enable(hwnd);
                    Avalonia.Controls.Win32Properties.AddWndProcHookCallback(desktop.MainWindow, (nint h, uint msg, nint wParam, nint lParam, ref bool handled) =>
                    {
                        if (msg != AfsBench.Windows.Devices.FileDropNative.WmDropFiles)
                            return 0;
                        handled = true;
                        var files = AfsBench.Windows.Devices.FileDropNative.Read(wParam);
                        if (files.Count > 0)
                            Dispatcher.UIThread.Post(() => OnDropped(files));
                        return 0;
                    });
                }
                log.LogInformation("Janela aberta em {Ms} ms desde o início do processo", Program.MsSinceProcessStart);
                // Depois da janela: o resto liga em passos pequenos (sensores, jogos, USB, biblioteca, inventário), sem brigar pelo disco.
                beginStartup();
            };

            // Aviso de pendrive, HD externo e USB (WMI): liga depois da janela, sem atrasar a abertura.
            void StartDeviceWatcher() => _ = Task.Run(() =>
            {
                try
                {
                    devices = new AfsBench.Windows.Devices.DeviceWatcher();
                    devices.Notice += n => Post(() =>
                    {
                        // Pendrive ou HD externo entrou ou saiu: a lista de unidades muda.
                        _ = hardware.RefreshDrivesAsync();
                        if (!settingsStore.Load().DeviceToasts)
                            return;
                        toast ??= new AfsBench.App.Devices.ToastWindow();
                        toast.Notify(n.Title, n.Text, n.Arrived);
                    });
                    devices.Start();
                }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "Aviso de USB indisponível");
                }
            });
            // Fechar a janela principal encerra tudo (o overlay é outra janela e não pode segurar o programa aberto).
            desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose;
            desktop.ShutdownRequested += (_, _) => Shutdown();
            desktop.Exit += (_, _) => Shutdown();
            if (Program.Instance is { } instance)
            {
                // Abriram o AfsBench de novo: em vez de outra cópia, este aparece na frente.
                instance.ActivationRequested += () => Dispatcher.UIThread.Post(() =>
                {
                    if (desktop.MainWindow is not { } w)
                        return;
                    if (w.WindowState == Avalonia.Controls.WindowState.Minimized)
                        w.WindowState = Avalonia.Controls.WindowState.Normal;
                    w.Activate();
                });
                instance.Listen();
            }

            // Leitura velha (sem snapshot novo há mais de 3 s ou 2 falhas seguidas): Início e Placa mostram "sem leitura".
            _ = new System.Threading.Timer(_ =>
            {
                if (IsSensorStale())
                    Post(() => { overview.MarkNoReading(); gpuVm.MarkNoReading(); });
            }, null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
            void StartSensors() => _ = Task.Run(() => StartMonitoring(sensors, settings, log, snapshot =>
            {
                // Primeira leitura: a etapa "sensores" da tela de carregamento termina.
                if (Interlocked.Exchange(ref firstReading, 1) == 0)
                    Post(() => shell.LoadingStepDone("sensores"));
                runner.Feed(snapshot);
                benchRunner.Feed(snapshot);
                memoryGuard.Feed(snapshot);
                gameTracker.OnSnapshot(snapshot);
                Post(() =>
                {
                    overview.Add(snapshot);
                    gpuVm.Add(snapshot);
                    tests.Preview(snapshot);
                    games.OnSensors(snapshot);
                    memory.Preview(snapshot);
                });
            }));

            // Alguma coisa que exige leitura rápida está rodando? (teste, benchmark, partida ou overlay)
            bool SensorsBusy() =>
                runner.IsRunning || benchRunner.IsRunning || benchmarks?.IsRunning == true
                || memory?.IsChecking == true || memory?.IsMeasuring == true
                || gameTracker?.Live.Game is not null || games.OverlayEnabled;
            var configuredInterval = TimeSpan.FromMilliseconds(settings.MonitoringIntervalMs);
            // Janela minimizada e nada rodando: sensores a cada 3 s; volta ao normal ao mostrar a janela ou começar algo.
            void ApplyPollPolicy()
            {
                if (engine is not { } e || desktop.MainWindow is not { } w)
                    return;
                var hidden = w.WindowState == Avalonia.Controls.WindowState.Minimized || !w.IsVisible;
                var target = SensorPollPolicy.Decide(hidden, SensorsBusy(), configuredInterval);
                if (target == e.Interval)
                    return;
                e.SetInterval(target);
                log.LogInformation("Sensores: leitura a cada {Secs:0.#} s ({Why})", target.TotalSeconds,
                    target == configuredInterval ? "janela visível ou atividade em andamento" : "janela minimizada e nada rodando");
            }

            // Abertura em passos: cada um roda uma vez só (a Biblioteca pode ser chamada antes, ao abrir a aba), e nenhum
            // passo derruba os outros. Janela e dados baratos primeiro, depois sensores, e o resto aos poucos.
            beginStartup = BeginStaggeredStartup;
            void BeginStaggeredStartup()
            {
                var windowMs = Program.MsSinceProcessStart;
                windowOpenedMs = windowMs;
                // Tela "Carregando" com a barra: some quando as etapas terminam, ou em 25 s (o que faltar termina por trás).
                // A barra anda pelo tempo, no ritmo de quanto a abertura levou da última vez (anotado num arquivo).
                var loadingFile = Path.Combine(paths.Root, "abertura-ms.txt");
                TimeSpan? lastLoading = null;
                try
                {
                    if (File.Exists(loadingFile) && long.TryParse(File.ReadAllText(loadingFile).Trim(), out var lastMs))
                        lastLoading = TimeSpan.FromMilliseconds(Math.Clamp(lastMs, 1000, 30000));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                shell.BeginLoading([
                    ("sensores", "Abrindo os sensores do PC (leva alguns segundos)...", 60),
                    ("pecas", "Lendo as peças do PC...", 20),
                    ("jogos", "Preparando a medição de FPS...", 10),
                    ("resto", "Terminando...", 10),
                ], lastLoading);
                var loadingClock = System.Diagnostics.Stopwatch.StartNew();
                var loadingTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Render, (_, _) => shell.LoadingTick(loadingClock.Elapsed));
                loadingTimer.Start();
                shell.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName != nameof(ShellViewModel.LoadingVisible) || shell.LoadingVisible || !loadingTimer.IsEnabled)
                        return;
                    loadingTimer.Stop();
                    // Anota quanto levou desta vez, para a barra da próxima abertura andar no ritmo certo.
                    var took = (long)loadingClock.Elapsed.TotalMilliseconds;
                    _ = Task.Run(() =>
                    {
                        try { File.WriteAllText(loadingFile, took.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                    });
                };
                DispatcherTimer.RunOnce(shell.FinishLoading, TimeSpan.FromSeconds(25), DispatcherPriority.Background);
                Action Once(string name, Action step)
                {
                    var done = 0;
                    return () =>
                    {
                        if (shutDown || Interlocked.Exchange(ref done, 1) == 1)
                            return;
                        try { step(); }
                        catch (Exception ex) { log.LogWarning(ex, "Abertura: o passo \"{Step}\" falhou", name); }
                    };
                }
                void Later(TimeSpan delay, DispatcherPriority priority, Action step)
                {
                    if (delay <= TimeSpan.Zero)
                        Dispatcher.UIThread.Post(step, priority);
                    else
                        DispatcherTimer.RunOnce(step, delay, priority);
                }
                // Primeiro os sensores (o dado mais visível), já no primeiro respiro depois da janela.
                var sensorsStep = Once("sensores", () =>
                {
                    StartSensors();
                    // As peças aparecem (inventário salvo ou lido agora): a etapa "pecas" da tela de carregamento termina.
                    hardware.PropertyChanged += (_, e) =>
                    {
                        if (e.PropertyName == nameof(HardwareViewModel.Inventory) && hardware.Inventory is not null)
                            shell.LoadingStepDone("pecas");
                    };
                    // O inventário salvo aparece já; a conferência pelo Windows espera 3 s (a tela de carregamento cobre a abertura).
                    _ = hardware.InitializeAsync(TimeSpan.FromSeconds(3));
                    if (hardware.Inventory is not null)
                        shell.LoadingStepDone("pecas");
                    // Janela minimizada ou teste que começa/termina: acerta o ritmo dos sensores.
                    if (desktop.MainWindow is { } main)
                        main.PropertyChanged += (_, e) =>
                        {
                            if (e.Property == Avalonia.Controls.Window.WindowStateProperty || e.Property == Avalonia.Visual.IsVisibleProperty)
                                ApplyPollPolicy();
                        };
                    var pollTimer = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => ApplyPollPolicy());
                    pollTimer.Start();
                });
                var gamesStep = Once("jogos", () =>
                {
                    WarmGameWindows();
                    games.Start();
                    if (games.Status.StartsWith("Medição de FPS indisponível", StringComparison.Ordinal))
                        gameLog.LogWarning("{Status}", games.Status);
                    captureKeys.Start();
                    OpenNvml();
                    shell.LoadingStepDone("jogos");
                });
                var devicesStep = Once("USB e verificações", () =>
                {
                    StartDeviceWatcher();
                    CleanDownloads();
                    RestorePlan();
                    RefreshBattery();
                    shell.LoadingStepDone("resto");
                });
                var libraryStep = Once("biblioteca", LoadLibrary);
                var layoutStep = Once("mapa da máquina", () =>
                {
                    machineLayout?.Start();
                    WarmPciIds();
                    log.LogInformation("Abertura: tudo iniciado em {Ms} ms desde o início do processo", Program.MsSinceProcessStart);
                });
                // Abrir a aba da Biblioteca ou do FPS esperado antes da hora já pede a varredura.
                shell.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ShellViewModel.CurrentPage) && shell.CurrentPage is LibraryViewModel or EstimateViewModel or GamesViewModel)
                        libraryStep();
                    if (e.PropertyName == nameof(ShellViewModel.CurrentPage) && machineLayout is { } layout)
                        layout.LiveActive = shell.CurrentPage is OverviewViewModel or HardwareViewModel;
                };
                // Com a tela de carregamento por cima, não precisa esperar: tudo começa em seguida, só em ordem
                // (os sensores, que levam mais, primeiro; os passos pesados rodam em segundo plano).
                Later(TimeSpan.Zero, DispatcherPriority.Background, sensorsStep);
                Later(TimeSpan.FromMilliseconds(200), DispatcherPriority.Background, gamesStep);
                Later(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, devicesStep);
                Later(TimeSpan.FromMilliseconds(600), DispatcherPriority.Background, libraryStep);
                Later(TimeSpan.FromMilliseconds(800), DispatcherPriority.Background, layoutStep);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private int sensorFailures;
    private int firstReading;
    private (DateTime At, HashSet<string> Set) ignoredSnap = (DateTime.MinValue, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    private readonly object ignoredLock = new();

    /// <summary>Sem leitura nova há mais de 3 s, ou 2 falhas seguidas (só depois que o monitor começou).</summary>
    private bool IsSensorStale()
    {
        if (engine is not { Latest: { } last })
            return false;
        // Com a leitura mais lenta (janela minimizada) o limite acompanha, para não marcar "sem leitura" à toa.
        return Volatile.Read(ref sensorFailures) >= 2 || DateTimeOffset.UtcNow - last.At > TimeSpan.FromTicks(Math.Max(TimeSpan.FromSeconds(3).Ticks, engine.Interval.Ticks * 2));
    }

    private void StartMonitoring(SensorsViewModel sensors, AppSettings settings, ILogger log, Action<SensorSnapshot> onSnapshot, int attempt = 1)
    {
        LhmSensorProvider provider;
        try
        {
            provider = new LhmSensorProvider();
        }
        catch (Exception ex)
        {
            // O sensor às vezes não abre logo depois de ligar o PC (driver ainda subindo): tenta de novo em 30 s, até 3 vezes,
            // em vez de ficar sem sensores até reabrir o programa.
            log.LogError(ex, "Não foi possível abrir os sensores (tentativa {Attempt} de 3)", attempt);
            if (attempt < 3)
                _ = Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(_ => Dispatcher.UIThread.Post(() =>
                {
                    if (engine is null)
                        StartMonitoring(sensors, settings, log, onSnapshot, attempt + 1);
                }), TaskScheduler.Default);
            return;
        }
        try
        {
            sensorProvider = provider;
            if (!LhmSensorProvider.IsPawnIoInstalled())
                log.LogInformation("Driver PawnIO não instalado: sensores de CPU e placa-mãe indisponíveis");
            engine = new MonitoringEngine(provider, loggerFactory!.CreateLogger<MonitoringEngine>(), TimeProvider.System);
            sensors.Attach(engine);
            engine.PollFailed += n => Volatile.Write(ref sensorFailures, n);
            engine.SnapshotReady += _ => Volatile.Write(ref sensorFailures, 0);
            engine.SnapshotReady += onSnapshot;
            engine.Start(TimeSpan.FromMilliseconds(settings.MonitoringIntervalMs));
            log.LogInformation("Abertura: janela em {Window} ms, sensores em {Sensors} ms", windowOpenedMs, Program.MsSinceProcessStart);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Não foi possível iniciar o monitoramento de sensores");
        }
    }

    private void LogOptimization(string what, OptimizationReport r) =>
        optimizationLog?.LogInformation("{What}: {Done}{Warnings}", what, string.Join("; ", r.Done),
            r.Warnings.Count > 0 ? " | avisos: " + string.Join(" ", r.Warnings) : "");

    /// <summary>Pixels BGRA do ícone viram uma imagem da tela.</summary>
    private static Avalonia.Media.Imaging.WriteableBitmap ToBitmap(IconPixels px)
    {
        var bmp = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(px.Width, px.Height), new Vector(96, 96),
            Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using var fb = bmp.Lock();
        for (var y = 0; y < px.Height; y++)
            System.Runtime.InteropServices.Marshal.Copy(px.Bgra, y * px.Width * 4, fb.Address + y * fb.RowBytes, px.Width * 4);
        return bmp;
    }

    private string? gpuProfileFile;
    private GameLauncher? launcher;

    /// <summary>Se há perfil da placa aplicado, volta ao padrão de fábrica e apaga a marca.</summary>
    private void ResetGpuProfileIfMarked()
    {
        if (gpuProfileFile is null || !File.Exists(gpuProfileFile) || nvml is not { } reader)
            return;
        var tuner = new NvmlTuner(reader);
        if (tuner.Limits() is { } l)
            tuner.Apply(GpuProfiles.Plan(GpuProfileKind.Padrao, l));
        try { File.Delete(gpuProfileFile); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private void Shutdown()
    {
        // Chamado pelo pedido de encerrar e pela saída: só a primeira vez faz o trabalho.
        if (shutDown)
            return;
        shutDown = true;
        var log = loggerFactory?.CreateLogger("Fechamento");
        var problems = new ShutdownSequence(log)
            // A janela some na hora: a limpeza (até 5 s esperando a Estabilidade gravar) continua sem ela parecer travada.
            .Step("esconder a janela", () =>
            {
                if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
                    window.Hide();
            })
            // Teste rodando: desliga as cargas antes de qualquer outra coisa.
            .Step("parar o teste", () => tests?.StopNow())
            // A Estabilidade pode estar rodando há uma hora: para e grava o tempo antes de fechar (espera até 5 s).
            .Step("parar o benchmark", () => benchmarks?.StopAndSave(TimeSpan.FromSeconds(5)))
            // Modo jogo é temporário: fechar o AfsBench volta o Windows ao normal. Se não der, volta na próxima abertura.
            .Step("desfazer o modo jogo", () =>
            {
                if (optimization is { IsOn: true } session)
                    LogOptimization("Modo jogo desfeito ao fechar o AfsBench", session.Restore());
            })
            .Step("voltar o perfil da placa", ResetGpuProfileIfMarked, TimeSpan.FromSeconds(3))
            .Step("voltar o plano de energia", () => launcher?.RestorePlanIfMarked(), TimeSpan.FromSeconds(3))
            .Step("parar o teste de memória", () => memory?.StopNow())
            .Step("parar a carga da CPU", () => cpuRamLoad?.Stop(), TimeSpan.FromSeconds(4))
            .Step("parar a carga da placa", () => gpuLoad?.Stop(), TimeSpan.FromSeconds(4))
            .Step("aviso de USB", () => devices?.Dispose())
            .Step("mapa da máquina", () => machineLayout?.Dispose())
            .Step("aviso no canto", () => toast?.Close())
            .Step("overlay", () => overlay?.Dispose())
            .Step("teclas de captura", () => captureKeys?.Dispose())
            .Step("rastreador de jogos", () => gameTracker?.Dispose(), TimeSpan.FromSeconds(3))
            // Sensores param antes de liberar a DLL da NVIDIA, que eles ainda podem estar usando.
            .Step("parar a leitura dos sensores", () => engine?.StopAsync().GetAwaiter().GetResult(), TimeSpan.FromSeconds(3))
            .Step("fechar os sensores", () => sensorProvider?.Dispose(), TimeSpan.FromSeconds(3))
            .Step("liberar a NVIDIA", () => nvml?.Dispose(), TimeSpan.FromSeconds(2))
            .Run();
        if (problems.Count > 0)
            log?.LogWarning("Fechamento terminou com {Count} passo(s) com problema: {Steps}", problems.Count, string.Join(", ", problems));
        loggerFactory?.Dispose();
    }
}
