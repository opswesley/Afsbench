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

public partial class App
{
    /// <summary>Início, Hardware e Sensores: as primeiras telas e o leitor de inventário.</summary>
    private void CreateHardwareAndSensors()
    {
        var collector = new WmiInventoryCollector(new DisplayCollector(), loggerFactory.CreateLogger<WmiInventoryCollector>());
        hardware = new HardwareViewModel(collector, new InventoryStore(paths), loggerFactory.CreateLogger<HardwareViewModel>(),
            () => engine?.Latest) { ReadDrives = AfsBench.Windows.Inventory.DriveMap.Read };
        sensors = new SensorsViewModel(action => Dispatcher.UIThread.Post(action));
        pawnIo = new PawnIoInstaller(AppContext.BaseDirectory, loggerFactory.CreateLogger<PawnIoInstaller>());
        uiLog = loggerFactory.CreateLogger("Interface");
        lastUiWarning = 0L;
    }

    /// <summary>Testes ao vivo e teste da memória, com a proteção de temperatura deles.</summary>
    private void CreateTestServices()
    {
        cpuRamLoad = new CpuRamStress(MemoryStatus.AvailablePhysicalBytes);
        gpuLoad = new GpuBurn();
        runner = new TestRunner(cpuRamLoad, gpuLoad, new HardwareErrorLog(), TimeProvider.System);
        // Proteção de temperatura dos testes de memória (Testes > Memória RAM e Estabilidade da memória).
        memoryGuard = new MemoryGuard(() => engine?.Latest, TimeProvider.System);
        results = new ResultStore(paths);
        testLog = loggerFactory.CreateLogger<TestRunner>();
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
        memoryChecks = new MemoryCheckStore(paths);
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
    }

    /// <summary>Jogos: rastreador de FPS, overlay, tela de Jogos e teclas de captura.</summary>
    private void CreateGameServices()
    {
        settingsStore = new SettingsStore(paths);
        gameStore = new GameStore(paths);
        gameWindows = new GameWindowInfo();
        gameTracker = new GameTracker(new EtwFrameSource(), gameWindows, gameStore, settingsStore.Load,
            GamePartNames, TimeProvider.System) { MemoryHogs = pid => AfsBench.Windows.Processes.ProcessMemoryReader.Top(pid) };
        gpuProfileFile = Path.Combine(paths.Root, "gpu-perfil.txt");
        gameLog = loggerFactory.CreateLogger<GameTracker>();
        gameTracker.SessionSaved += r => gameLog.LogInformation("Partida salva: {Game}, {Min:0}/{Avg:0}/{Max:0} FPS, {Secs:0} s medidos",
            r.Game.Name, r.Fps.Min, r.Fps.Average, r.Fps.Max, r.Fps.Measured.TotalSeconds);
        gameTracker.CaptureSaved += r => gameLog.LogInformation("Gravação salva: {Game}, {Min:0}/{Avg:0}/{Max:0} FPS",
            r.Game.Name, r.Fps.Min, r.Fps.Average, r.Fps.Max);
        gameTracker.Trace += line => gameLog.LogInformation("{Line}", line);
        var gameNames = GamePartNames;
        overlay = new OverlayController(gameTracker, settingsStore, () => IsSensorStale() ? null : engine?.Latest, gameNames, Post);
        // Modo RAM: se o AfsBench caiu com ele ligado, volta tudo (Explorer, serviços) antes de qualquer coisa.
        ramLog = loggerFactory.CreateLogger("ModoRam");
        var ramMemory = new AfsBench.Windows.RamMode.WindowsRamMemory();
        ramMode = new AfsBench.Core.RamMode.RamModeSession(new AfsBench.Core.RamMode.RamModeJournalStore(paths),
            new AfsBench.Windows.RamMode.RamProcesses(), new AfsBench.Windows.RamMode.ExplorerShell(),
            new AfsBench.Windows.RamMode.WindowsServices(), ramMemory, () => settingsStore.Load().RamMode, CurrentRamGame, TimeProvider.System);
        string? ramStart = null;
        ramMode.RetryAutoRestart();
        if (ramMode.IsOn)
        {
            LogRamMode("Modo RAM desfeito na abertura (ficou ligado da última vez)", ramMode.TurnOff());
            ramStart = "Da última vez o AfsBench fechou com o Modo RAM ligado. Tudo foi voltado ao normal agora.";
        }
        aiProtector = new AfsBench.Windows.Security.DpapiKeyProtector();
        aiService = new AfsBench.Core.Ai.AiService(new AfsBench.Core.Ai.AiClient(new AfsBench.Core.Ai.AiHttp()), settingsStore.Load, aiProtector)
        {
            Usage = new AfsBench.Core.Ai.AiUsage(Path.Combine(paths.Root, "ai-uso.json")),
        };
        games = new GamesViewModel(gameTracker, gameStore, settingsStore, Post, overlay.Refresh, overlay.ShowPreview)
        {
            Ai = aiService,
            Inventory = () => hardware.Inventory,
            RamMode = new RamModeViewModel(ramMode, settingsStore, ramMemory, Post, ramStart, LogRamMode) { Ai = aiService },
            // Relatório só de jogos (um ou todos), salvo junto com os outros relatórios.
            MakeGamesReport = exe =>
            {
                var sessions = gameStore.LoadSessions().Where(x => IsGame(x.Game) && (exe is null || string.Equals(x.Game.ExeName, exe, StringComparison.OrdinalIgnoreCase))).ToList();
                return ReportBuilder.Save(paths, new ReportData(DateTimeOffset.Now,
                    hardware.Inventory ?? new InventoryStore(paths).Load(), [],
                    [.. gameStore.LoadSessions().Where(x => IsGame(x.Game))], [.. gameStore.LoadCaptures().Where(x => IsGame(x.Game))],
                    new BenchmarkStore(paths).LoadAll(), settingsStore.Load().GameNotes, Kind: ReportKind.Jogos, OnlyExe: exe, GameNames: settingsStore.Load().GameNames,
                    AiNotes: AiReportNotes(sessions)));
            },
            RevealFile = RevealInExplorer,
            LogReportError = ex => log.LogError(ex, "Erro ao gerar o relatório de jogos"),
        };
        // Tecla de gravar e tecla do overlay (escolhidas em Configurações, aba Teclas); o jogo continua recebendo a
        // tecla. Com o painel esperando uma tecla nova, ela vai para ele e não para a tela de jogos.
        captureKeys = new RawKeyListener();
        captureKeys.KeyDown += vk => Post(() =>
        {
            if (!settingsTakesKey(vk))
                games.OnKey(vk);
        });
    }

    // Motivo real do corte de clock (NVIDIA): o gargalo térmico deixa de ser só pela temperatura.
    private void OpenNvml() => _ = Task.Run(() =>
    {
        nvml = NvmlReader.TryOpen();
        if (nvml is { } reader)
        {
            // Perfil da placa que ficou aplicado (o AfsBench caiu ou o PC não reiniciou): volta ao padrão.
            ResetGpuProfileIfMarked();
            gameTracker!.GpuThermalThrottle = reader.ThermalThrottle;
            gameTracker!.GpuPowerLimited = reader.PowerLimited;
        }
    });

    /// <summary>Benchmarks e Estabilidade, com a guarda e os limites do estresse.</summary>
    private void CreateBenchmarks()
    {
        // Benchmarks: mesma guarda e mesmos limites do estresse; o teste de GPU usa a placa com mais memória.
        benchRunner = new BenchmarkRunner(TimeProvider.System, () => engine?.Latest, () => GpuTarget.Pick(hardware.Inventory)?.Name);
        // Estabilidade: o mesmo TestRunner dos Testes ao vivo (o mesmo motor e a mesma guarda, já recebendo as leituras).
        // O teste da memória é o mesmo da tela Memória RAM, e o resultado vale também como o último teste de lá.
        var stabilityRunner = new StabilityRunner(runner) { MemoryGuard = memoryGuard };
        var stabilityLog = loggerFactory.CreateLogger("Estabilidade");
        benchmarks = new BenchmarksViewModel(benchRunner, new BenchmarkStore(paths), EngineFor, BenchLimits, GamePartNames,
            () => tests.GpuProtected, () => runner.IsRunning || memory?.IsChecking == true || memory?.IsMeasuring == true, Post)
        {
            Stability = stabilityRunner,
            Ai = aiService,
            PcParts = () => hardware.Inventory,
            StabilityOptions = () => new RunOptions(GpuProtected: tests.GpuProtected, GpuAdapterName: GpuTarget.Pick(hardware.Inventory)?.Name, ThermalProtection: settingsStore.Load().ThermalProtection),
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
        // A ficha e os desenhos de Benchmarks acompanham o inventário e as unidades quando chegam.
        hardware.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(HardwareViewModel.Inventory) or nameof(HardwareViewModel.Drives))
                benchmarks.RefreshParts();
        };
        var benchLog = loggerFactory.CreateLogger<BenchmarkRunner>();
        benchmarks.Finished += r => benchLog.LogInformation("Benchmark {Name}: {Outcome}, nota {Score}, variação {Var}%, CPU máx {Cpu}, GPU máx {Gpu}{Reason}",
            r.Name, r.Outcome, r.Score?.ToString("0") ?? "-", r.VariationPct?.ToString("0.0") ?? "-", r.CpuMaxC?.ToString("0") ?? "-",
            r.GpuMaxC?.ToString("0") ?? "-", r.Reason is { } why ? " | " + why : "");
    }

    /// <summary>Modo jogo, Início, Rede e Bateria.</summary>
    private void CreateOptimizationAndOverview()
    {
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
        optimizationVm = new OptimizationViewModel(optimization, optimizationStart, LogOptimization, StandbyMemory.Purge, new StartupPrograms())
        {
            Ai = aiService,
            ReadMemoryHogs = () => AfsBench.Windows.Processes.ProcessMemoryReader.Top(0, 12),
            KeepOpenPrograms = () => settingsStore.Load().RamMode.Exceptions,
            StandbyBytes = StandbyMemory.StandbyBytes,
            MemoryUsage = MemoryStatus.PhysicalUsage,
            Hags = new HagsSetting(paths),
        };
        benchStore = new BenchmarkStore(paths);
        overview = new OverviewViewModel(() => hardware.Inventory, () => (BenchLimits().CpuC, BenchLimits().GpuC), results.LoadAll,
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
        networkVm = new NetworkViewModel(AfsBench.Core.Network.NetworkTest.Run, (p, ct) => AfsBench.Core.Network.DnsBenchmark.TestAsync(p, ct),
            ct => AfsBench.Core.Network.Traceroute.RunAsync(NetworkViewModel.RouteTarget, ct), new AfsBench.Windows.Network.DnsSwitcher(paths), Post);
        // Aba Bateria só em notebook (resposta instantânea do Windows; os detalhes vêm do WMI em segundo plano).
        if (BatteryPresence.HasBattery())
        {
            batteryVm = new BatteryViewModel(BatteryInfo.Read);
        }
    }

    /// <summary>Biblioteca de jogos e layout da máquina (desenhos de slots, PCIe, USB, rede e monitores).</summary>
    private void CreateLibraryAndLayout()
    {
        steamDir = new Lazy<string?>(GameArt.SteamDir);
        // IDs PCI para o guia de overclock (o chipset): lidos uma vez, em segundo plano.
        pciIds = new Lazy<IReadOnlyList<string>>(ChipsetProbe.PciIds);
        // Layout da máquina para os desenhos: lido em segundo plano (começa no passo final da abertura); USB e rede relidos a cada 30 s.
        var layoutLog = loggerFactory.CreateLogger("Layout");
        machineLayout = new MachineLayoutService(MachineLayoutProbe.ReadAsync, MachineLayoutProbe.ReadLiveAsync, TimeSpan.FromSeconds(30));
        machineLayout.Error += ex => layoutLog.LogWarning(ex, "Leitura do layout da máquina falhou");
        // O Início redesenha a placa quando o layout chega ou muda (o aviso vem de outra thread).
        layoutService = machineLayout;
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
        launcher = new GameLauncher(paths.Root);
        // Capas: a escolhida pelo usuário; a da Steam (pelo id ou pela busca do nome); senão a capa gerada. Tudo guardado em capas\jogos.
        var coverService = new StoreCoverService(new WebCoverHttp(), new DiskCoverFiles(), Path.Combine(paths.CoversDir, "jogos"),
            () => SteamGridKey.Read(settingsStore, aiProtector));
        library = new LibraryViewModel(LibraryScan, () => [.. gameStore.LoadSessions().Where(x => IsGame(x.Game))], GameLauncher.Launch)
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
            Hidden = () => settingsStore.Load().LibraryHidden,
            SaveHidden = keys => settingsStore.Save(settingsStore.Load() with { LibraryHidden = keys }),
            Names = () => settingsStore.Load().LibraryNames,
            SaveName = (key, name) =>
            {
                var cur = settingsStore.Load();
                var map = AppSettings.Editable(cur.LibraryNames);
                if (string.IsNullOrWhiteSpace(name))
                    map.Remove(key);
                else
                    map[key] = name.Trim();
                settingsStore.Save(cur with { LibraryNames = map });
            },
            Ai = aiService,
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
                    launcher!.ApplyExeSettings(exe, lp);
            },
            LaunchWithProfile = (g, lp) => launcher!.Launch(g, lp) is var o ? (o.Error, o.Notes) : default,
            Watch = (g, lp, status) => Task.Run(() => launcher!.WatchAsync(g, lp, s => Dispatcher.UIThread.Post(() => status(s)), CancellationToken.None)),
            PickHelperFile = () => PickExe("Programa que abre junto com o jogo"),
            DetectStyle = g => GameLauncher.GuessStyle(g.InstallDir),
            ExeNames = g => GameExeIndex.Names(g.InstallDir),
            DeepScan = ct =>
            {
                var s = settingsStore.Load();
                var known = new List<LibraryGame>(StoreLibrary.Scan());
                known.AddRange(s.ManualGames.Select(m => new LibraryGame(Path.GetDirectoryName(m.Path) ?? m.Path, m.Name, "", m.Path, Manual: true)));
                var found = GameFolders.Scan(GameFolders.Effective(s.GameFolders, s.GameFoldersIgnored), known, ct);
                ct.ThrowIfCancellationRequested();
                FoundGamesCache.Save(FoundGamesFile, found);
                return found;
            },
            LoadFolders = () =>
            {
                var s = settingsStore.Load();
                var ignored = new HashSet<string>(s.GameFoldersIgnored, StringComparer.OrdinalIgnoreCase);
                return [.. GameFolders.Defaults().Where(d => !ignored.Contains(d)).Select(d => new FolderRow(d, true)),
                    .. s.GameFolders.Select(d => new FolderRow(d, false))];
            },
            AddFolderSetting = dir =>
            {
                var s = settingsStore.Load();
                settingsStore.Save(s with { GameFolders = [.. s.GameFolders, dir], GameFoldersIgnored = [.. s.GameFoldersIgnored.Where(x => !x.Equals(dir, StringComparison.OrdinalIgnoreCase))] });
            },
            RemoveFolderSetting = f =>
            {
                var s = settingsStore.Load();
                settingsStore.Save(f.IsDefault
                    ? s with { GameFoldersIgnored = [.. s.GameFoldersIgnored, f.Path] }
                    : s with { GameFolders = [.. s.GameFolders.Where(x => !x.Equals(f.Path, StringComparison.OrdinalIgnoreCase))] });
            },
            PickFolder = async () =>
            {
                if (desktop.MainWindow?.StorageProvider is not { } sp)
                    return null;
                var picked = await sp.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions { Title = "Escolha a pasta onde ficam seus jogos", AllowMultiple = false });
                return picked.Count > 0 ? Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(picked[0]) : null;
            },
            LoadGridKey = () => SteamGridKey.Migrate(settingsStore, aiProtector),
            SaveGridKey = k => SteamGridKey.Write(settingsStore, aiProtector, k),
            NeedsCover = g => coverService.Find(LaunchProfile.KeyOf(g)) is null && GameArt.SteamCover(g.LaunchUri, steamDir.Value) is null,
            LoadArt = g =>
            {
                // Ordem: imagem escolhida pelo usuário; capa da Steam já no PC (cache dela); capa baixada da loja; ícone do .exe
                // (a capa gerada usa a cor dele).
                var key = LaunchProfile.KeyOf(g);
                if (coverService.FindLocal(key) is { } mine && DecodeCover(mine) is { } chosen)
                    return chosen;
                if (GameArt.SteamCover(g.LaunchUri, steamDir.Value) is { } cover)
                {
                    using var fs = File.OpenRead(cover);
                    return new GameArtImage(Avalonia.Media.Imaging.Bitmap.DecodeToWidth(fs, 360, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality), true);
                }
                if (coverService.FindDownloaded(key) is { } got && DecodeCover(got) is { } fromStore)
                    return fromStore;
                var source = GameLauncher.MainExe(g) ?? (g.LaunchUri is { } u && !u.Contains("://") ? u : null);
                return source is not null && GameArt.Icon(source) is { } px
                    ? new GameArtImage(ToBitmap(px), false, CoverColors.Dominant(px.Bgra, px.Width, px.Height)) : null;
            },
            FetchCover = async (g, force) =>
            {
                var key = LaunchProfile.KeyOf(g);
                var file = await coverService.ResolveAsync(new CoverRequest(key, g.Name, StoreCoverService.SteamAppIdOf(g)), force);
                return file is not null && coverService.FindLocal(key) is null;
            },
            PickCoverFile = async () =>
            {
                if (desktop.MainWindow?.StorageProvider is not { } sp)
                    return null;
                var picked = await sp.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                {
                    Title = "Escolha a imagem da capa",
                    AllowMultiple = false,
                    FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("Imagem") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp"] }],
                });
                return picked.Count > 0 ? Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(picked[0]) : null;
            },
            SetCover = (g, file) => coverService.SetLocal(LaunchProfile.KeyOf(g), file),
            ClearCover = g => coverService.RemoveLocal(LaunchProfile.KeyOf(g)),
            HasUserCover = g => coverService.FindLocal(LaunchProfile.KeyOf(g)) is not null,
        };
        // A varredura das lojas e das capas começa num passo da abertura escalonada (ou quando a aba é aberta antes).
        libraryReady = new TaskCompletionSource();
        libraryLoaded = libraryReady.Task;
        _ = libraryLoaded.ContinueWith(_ => Dispatcher.UIThread.Post(games.RefreshRowArt), TaskScheduler.Default);
        // Jogos > Agora: a capa do jogo aberto é a mesma da Biblioteca (já carregada, nada é lido de novo).
        // (jogo da Biblioteca: a mesma imagem dela, pelo executável ou pelo nome; outro jogo: capa da loja pelo nome mostrado).
        var outside = new Dictionary<string, (string File, GameArtImage? Image)>(StringComparer.OrdinalIgnoreCase);
        var outsideAsked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        games.FindArt = g =>
        {
            var shownName = games.NameOf(g);
            var exePath = ExePathOf(g.ExeName);
            if (library.RowForPath(g.ExeName, exePath, g.Name, shownName) is { } row)
                return library.ArtOf(row);
            // Jogo fora da Biblioteca: imagem escolhida pelo usuário para este executável vale primeiro.
            var custom = CustomCoverKey(g.ExeName);
            if (coverService.FindLocal(custom) is { } chosen)
            {
                if (!outside.TryGetValue(custom, out var mine) || mine.File != chosen)
                    outside[custom] = mine = (chosen, DecodeCover(chosen));
                if (mine.Image is not null)
                    return mine.Image;
            }
            var key = "exe:" + g.ExeName + ":" + StoreCoverService.NormalizeName(shownName);
            if (coverService.FindDownloaded(key) is { } file)
            {
                if (!outside.TryGetValue(key, out var hit) || hit.File != file)
                    outside[key] = hit = (file, DecodeCover(file));
                return hit.Image;
            }
            if (outsideAsked.Add(key))
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var got = await coverService.ResolveAsync(new CoverRequest(key, shownName, null));
                        if (got is not null)
                            Dispatcher.UIThread.Post(games.RefreshRowArt);
                    }
                    catch (Exception ex) { log.LogWarning(ex, "Não consegui buscar a capa do jogo"); }
                });
            // Enquanto não há capa: o ícone real do .exe (o maior que ele tem, ampliado com suavização).
            if (exePath is not null)
            {
                var iconKey = "icon:" + exePath;
                if (!outside.TryGetValue(iconKey, out var ic))
                    outside[iconKey] = ic = ("", GameArt.Icon(exePath) is { } px
                        ? new GameArtImage(ToBitmap(px), false, CoverColors.Dominant(px.Bgra, px.Width, px.Height)) : null);
                return ic.Image;
            }
            return null;
        };
        games.ChangeGameCover = async (exe, name) =>
        {
            if (library.PickCoverFile is null || await library.PickCoverFile() is not { } file)
                return;
            var row = library.RowForPath(exe, ExePathOf(exe), name);
            var ok = row is not null ? coverService.SetLocal(LaunchProfile.KeyOf(row.Game), file) : coverService.SetLocal(CustomCoverKey(exe), file);
            outside.Remove(CustomCoverKey(exe));
            if (row is not null)
                await library.ReloadCoverAsync(row);
            games.ReloadArt(exe);
            games.ShowHint(ok ? "Capa trocada." : "Esse arquivo não serve como capa. Escolha PNG, JPG ou WebP de até 8 MB.");
        };
        games.RemoveGameCover = async (exe, name) =>
        {
            var row = library.RowForPath(exe, ExePathOf(exe), name);
            if (row is not null)
            {
                coverService.RemoveLocal(LaunchProfile.KeyOf(row.Game));
                await library.ReloadCoverAsync(row);
            }
            coverService.RemoveLocal(CustomCoverKey(exe));
            outside.Remove(CustomCoverKey(exe));
            games.ReloadArt(exe);
        };
        library.CoverChanged += games.RefreshRowArt;
    }

    private static string CustomCoverKey(string exe) => "exe-custom:" + exe.ToLowerInvariant();

    /// <summary>PNG com mais de 2% de pixels transparentes (logo): a tela mostra inteiro sobre o degradê.</summary>
    private static bool HasTransparency(string file)
    {
        try
        {
            using var bmp = SkiaSharp.SKBitmap.Decode(file);
            if (bmp is null || bmp.AlphaType == SkiaSharp.SKAlphaType.Opaque)
                return false;
            int sx = Math.Max(1, bmp.Width / 48), sy = Math.Max(1, bmp.Height / 48), total = 0, clear = 0;
            for (var y = 0; y < bmp.Height; y += sy)
                for (var x = 0; x < bmp.Width; x += sx)
                {
                    total++;
                    if (bmp.GetPixel(x, y).Alpha < 250)
                        clear++;
                }
            return total > 0 && clear * 50 > total;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { return false; }
    }

    /// <summary>Abre uma imagem de capa do disco (null se estragada).</summary>
    private static GameArtImage? DecodeCover(string file)
    {
        try
        {
            var transparent = HasTransparency(file);
            using var fs = File.OpenRead(file);
            return new GameArtImage(Avalonia.Media.Imaging.Bitmap.DecodeToWidth(fs, 360, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality), true, null, transparent);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>FPS esperado, Resultados e a tela da Placa de vídeo.</summary>
    private void CreateResultsAndGpu()
    {
        fpsDb = new FpsDatabase(paths);
        // Resultados: o pacote de agora junta o que já está salvo (inventário sem números de série).
        compare = new CompareViewModel(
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
        var gpuProfileMark = gpuProfileFile!;
        var tuning = new GpuTuningViewModel(() => nvml is { } r ? new NvmlTuner(r) : null, () => tests.GpuProtected, on =>
        {
            try
            {
                if (on) File.WriteAllText(gpuProfileMark, DateTimeOffset.Now.ToString("o"));
                else File.Delete(gpuProfileMark);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log.LogWarning(ex, "Não deu para anotar o perfil da placa"); }
        });
        gpuVm = new GpuViewModel(() => hardware.Inventory, GpuCaps.Read, () => nvml?.Details(), Post) { Tuning = tuning };
        // Capas do FPS esperado: a da Biblioteca; senão a guardada em "capas"; senão baixa a oficial uma vez e guarda.
        var covers = new GameCoverProvider(name => library.ArtFor(name), new CoverCache(paths.CoversDir), new WebCoverDownloader());
        estimate = new EstimateViewModel(() => hardware.Inventory ?? new InventoryStore(paths).Load(), benchStore.LoadAll, () => [.. gameStore.LoadSessions().Where(x => IsGame(x.Game))])
            {
                Database = fpsDb.Load,
                // Capas ou tabela: a escolha fica nas configurações.
                LoadView = () => settingsStore.Load().EstimateView,
                SaveView = v => settingsStore.Save(settingsStore.Load() with { EstimateView = v }),
                // Jogos que o usuário somou ao FPS esperado.
                LoadCustomGames = () => settingsStore.Load().CustomEstimateGames,
                SaveCustomGames = list => settingsStore.Save(settingsStore.Load() with { CustomEstimateGames = list }),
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
    }

    /// <summary>A tela principal (shell) com tudo o que foi criado antes.</summary>
    private void CreateShell()
    {
        assistantVm = new AssistantViewModel(aiService, () => AfsBench.Core.Ai.AiContext.Build(
            hardware.Inventory ?? new InventoryStore(paths).Load(), gameStore.LoadSessions().OrderByDescending(s => s.EndedAt).FirstOrDefault(), null,
            new BenchmarkStore(paths).LoadAll(), engine?.Latest), a => shell.RunAiAction(a),
            q => AfsBench.Core.Ai.AiContext.Extra(hardware.Inventory, q));
        assistantVm.Refresh();
        shell = new ShellViewModel(AdminStatus.IsElevated, hardware, sensors, pawnIo, tests, memory, games, benchmarks, optimizationVm, overview, gpuVm, networkVm, batteryVm, new AppsViewModel(() => hardware.Inventory), library, compare,
            estimate, new DriversViewModel(),
            new OcGuideViewModel(() => hardware.Inventory ?? new InventoryStore(paths).Load(), () => pciIds.Value, BatteryPresence.HasBattery),
            assistantVm)
        {
            RestartApp = RestartThisApp,
            EnableLightMode = EnableLightModeFromAi,
            DisableLightMode = DisableLightModeFromAi,
            SetTheme = SetThemeFromAi,
            ReadMemoryHogs = () => AfsBench.Windows.Processes.ProcessMemoryReader.Top(0, 10),
            KeepOpenPrograms = () => settingsStore.Load().RamMode.Exceptions,
            ProgramInstaller = new AfsBench.Windows.Processes.WingetInstaller(),
            BubbleX = settingsStore.Load().AiBubbleX,
            BubbleY = settingsStore.Load().AiBubbleY,
            SaveBubblePosition = (x, y) => settingsStore.Save(settingsStore.Load() with { AiBubbleX = x, AiBubbleY = y }),
            MakeReport = () => ReportBuilder.Save(paths, new ReportData(DateTimeOffset.Now,
                hardware.Inventory ?? new InventoryStore(paths).Load(), results.LoadAll(),
                [.. gameStore.LoadSessions().Where(x => IsGame(x.Game))], [.. gameStore.LoadCaptures().Where(x => IsGame(x.Game))],
                new BenchmarkStore(paths).LoadAll(), settingsStore.Load().GameNotes, OcReport(), GameNames: settingsStore.Load().GameNames,
                AiNotes: AiReportNotes([.. gameStore.LoadSessions().Where(x => IsGame(x.Game))]))),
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
                        Skin = chosen.Skin,
                        CustomTheme = chosen.CustomTheme,
                        Theme = chosen.Theme,
                        MonitoringIntervalMs = chosen.MonitoringIntervalMs,
                        DeviceToasts = chosen.DeviceToasts,
                        AutoUpdate = chosen.AutoUpdate,
                        LightMode = chosen.LightMode,
                        ThermalProtection = chosen.ThermalProtection,
                        CaptureKey = chosen.CaptureKey,
                        OverlayKey = chosen.OverlayKey,
                        ResetStatsKey = chosen.ResetStatsKey,
                        ProtectedComponentIds = chosen.ProtectedComponentIds,
                    });
                    AfsBench.App.Theme.Ambientes.Custom = chosen.CustomTheme;
                    AfsBench.App.Theme.SkinManager.Apply(chosen.Skin);
                    AfsBench.App.Theme.ThemeManager.Apply(chosen.Ambiente, chosen.Theme, SystemIsLight());
                    games.RefreshKeys();
                })
            {
                Ai = MakeAiSettings(),
                GetText = GetUpdateText,
                OpenUrl = OpenUpdateUrl,
                DownloadFile = DownloadUpdateFile,
                ApplyUpdate = ApplyUpdateScript,
                AppFolder = AppContext.BaseDirectory,
                // Pasta só do administrador: o script e os arquivos baixados rodam com permissão alta.
                WorkFolder = AfsBench.Windows.Security.ProtectedFolder.CreateRun,
                Gate = updateGate,
                CurrentVersion = typeof(App).Assembly.GetName().Version ?? new Version(0, 0, 6),
                SystemIsLight = SystemIsLight,
                LightPreview = AfsBench.App.Theme.LightMode.Apply,
                SkinPreview = AfsBench.App.Theme.SkinManager.Apply,
                ComponentName = id => hardware.Inventory?.Gpus.FirstOrDefault(g => g.PnpDeviceId == id)?.Name,
            },
        };
        settingsTakesKey = shell.TakeKey;
    }
}
