using AfsBench.App.Logging;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using AfsBench.Windows;
using AfsBench.Windows.Drivers;
using AfsBench.Windows.Inventory;
using AfsBench.Windows.Sensors;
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
            var shell = new ShellViewModel(AdminStatus.IsElevated, hardware, sensors, pawnIo);

            log.LogInformation("Abertura: Main {Main} ms, Avalonia {Init} ms, serviços {Services} ms",
                Program.MainStartedMs, initializeMs, Program.MsSinceProcessStart);
            desktop.MainWindow = new ShellView { DataContext = shell };
            desktop.MainWindow.Opened += (_, _) =>
                log.LogInformation("Janela aberta em {Ms} ms desde o início do processo", Program.MsSinceProcessStart);
            desktop.ShutdownRequested += (_, _) => Shutdown();

            // Janela primeiro; inventário e sensores carregam em segundo plano (meta: abrir em < 1 s).
            _ = hardware.InitializeAsync();
            _ = Task.Run(() => StartMonitoring(sensors, settings, log));
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void StartMonitoring(SensorsViewModel sensors, AppSettings settings, ILogger log)
    {
        try
        {
            var provider = sensorProvider = new LhmSensorProvider();
            if (!LhmSensorProvider.IsPawnIoInstalled())
                log.LogInformation("Driver PawnIO não instalado: sensores de CPU e placa-mãe indisponíveis");
            engine = new MonitoringEngine(provider, loggerFactory!.CreateLogger<MonitoringEngine>(), TimeProvider.System);
            sensors.Attach(engine);
            engine.Start(TimeSpan.FromMilliseconds(settings.MonitoringIntervalMs));
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Não foi possível iniciar o monitoramento de sensores");
        }
    }

    private void Shutdown()
    {
        engine?.StopAsync().GetAwaiter().GetResult();
        sensorProvider?.Dispose();
        loggerFactory?.Dispose();
    }
}
