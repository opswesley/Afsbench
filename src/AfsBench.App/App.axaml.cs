using AfsBench.App.Logging;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Formatting;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using AfsBench.Windows;
using AfsBench.Windows.Drivers;
using AfsBench.Windows.Inventory;
using AfsBench.Windows.Sensors;
using AfsBench.Windows.Testing;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace AfsBench.App;

public partial class App : Application
{
    private ILoggerFactory? loggerFactory;
    private MonitoringEngine? engine;
    private LhmSensorProvider? sensorProvider;
    private TestsViewModel? tests;
    private MemoryViewModel? memory;
    private CpuRamStress? cpuRamLoad;
    private GpuBurn? gpuLoad;

    private long initializeMs;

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
            log.LogInformation("AfsBench iniciado (administrador: {Elevated})", AdminStatus.IsElevated());

            var collector = new WmiInventoryCollector(new DisplayCollector(), loggerFactory.CreateLogger<WmiInventoryCollector>());
            var hardware = new HardwareViewModel(collector, new InventoryStore(paths), loggerFactory.CreateLogger<HardwareViewModel>(),
                () => engine?.Latest);
            var sensors = new SensorsViewModel(action => Dispatcher.UIThread.Post(action));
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
            var results = new ResultStore(paths);
            var testLog = loggerFactory.CreateLogger<TestRunner>();
            tests = new TestsViewModel(runner, new SettingsStore(paths),
                () => hardware.Inventory?.Gpus.FirstOrDefault()?.PnpDeviceId, Post,
                result =>
                {
                    var file = results.Save(result);
                    testLog.LogInformation("Resultado: {Summary} (salvo em {File})", ResultStore.Summary(result), file);
                });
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
            memory = new MemoryViewModel(() => hardware.Inventory, MemorySpeed.MeasureAsync,
                (passes, progress, ct) => new MemoryCheck(MemoryStatus.AvailablePhysicalBytes).RunAsync(passes, progress, ct), Post);
            var shell = new ShellViewModel(AdminStatus.IsElevated, hardware, sensors, pawnIo, tests, memory);

            log.LogInformation("Abertura: Main {Main} ms, Avalonia {Init} ms, serviços {Services} ms",
                Program.MainStartedMs, initializeMs, Program.MsSinceProcessStart);
            desktop.MainWindow = new ShellView { DataContext = shell };
            desktop.MainWindow.Opened += (_, _) =>
                log.LogInformation("Janela aberta em {Ms} ms desde o início do processo", Program.MsSinceProcessStart);
            desktop.ShutdownRequested += (_, _) => Shutdown();

            // Janela primeiro; inventário e sensores carregam em segundo plano (meta: abrir em < 1 s).
            _ = hardware.InitializeAsync();
            _ = Task.Run(() => StartMonitoring(sensors, settings, log, snapshot =>
            {
                runner.Feed(snapshot);
                Post(() =>
                {
                    shell.UpdateStatus(snapshot);
                    tests.Preview(snapshot);
                    memory.Preview(snapshot);
                });
            }));
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void StartMonitoring(SensorsViewModel sensors, AppSettings settings, ILogger log, Action<SensorSnapshot> onSnapshot)
    {
        try
        {
            var provider = sensorProvider = new LhmSensorProvider();
            if (!LhmSensorProvider.IsPawnIoInstalled())
                log.LogInformation("Driver PawnIO não instalado: sensores de CPU e placa-mãe indisponíveis");
            engine = new MonitoringEngine(provider, loggerFactory!.CreateLogger<MonitoringEngine>(), TimeProvider.System);
            sensors.Attach(engine);
            engine.SnapshotReady += onSnapshot;
            engine.Start(TimeSpan.FromMilliseconds(settings.MonitoringIntervalMs));
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Não foi possível iniciar o monitoramento de sensores");
        }
    }

    private void Shutdown()
    {
        // Teste rodando: desliga as cargas antes de qualquer outra coisa.
        tests?.StopNow();
        memory?.StopNow();
        cpuRamLoad?.Stop();
        gpuLoad?.Stop();
        engine?.StopAsync().GetAwaiter().GetResult();
        sensorProvider?.Dispose();
        loggerFactory?.Dispose();
    }
}
