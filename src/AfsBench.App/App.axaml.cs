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

    private ILoggerFactory loggerFactory = null!;
    private MonitoringEngine? engine;
    private LhmSensorProvider? sensorProvider;
    private TestsViewModel tests = null!;
    private MemoryViewModel memory = null!;
    private CpuRamStress? cpuRamLoad;
    private GpuBurn? gpuLoad;
    private GameTracker gameTracker = null!;
    private RawKeyListener captureKeys = null!;
    private OverlayController? overlay;
    private NvmlReader? nvml;
    private BenchmarksViewModel benchmarks = null!;
    private OptimizationSession? optimization;
    private AfsBench.Core.RamMode.RamModeSession? ramMode;
    private ILogger? ramLog;
    private AfsBench.Windows.Devices.DeviceWatcher? devices;
    private AfsBench.App.Devices.ToastWindow? toast;
    private ILogger? optimizationLog;
    private MachineLayoutService machineLayout = null!;
    private bool shutDown;

    /// <summary>Layout da máquina para os desenhos (slots, PCIe, USB, rede, monitores). Current fica nulo até a primeira leitura.</summary>
    public MachineLayoutService? MachineLayout => machineLayout;

    private long initializeMs;
    private long windowOpenedMs;
    // Peças criadas em OnFrameworkInitializationCompleted e usadas pelas outras partes (App.*.cs).
    private IClassicDesktopStyleApplicationLifetime desktop = null!;
    private AppPaths paths = null!;
    private AppSettings settings = null!;
    private ILogger log = null!;
    private string explorerPath = null!;
    private HardwareViewModel hardware = null!;
    private SensorsViewModel sensors = null!;
    private PawnIoInstaller pawnIo = null!;
    private ILogger uiLog = null!;
    private long lastUiWarning;
    private TestRunner runner = null!;
    private MemoryGuard memoryGuard = null!;
    private ResultStore results = null!;
    private ILogger testLog = null!;
    private MemoryCheckStore memoryChecks = null!;
    private SettingsStore settingsStore = null!;
    private AssistantViewModel assistantVm = null!;
    private AfsBench.Core.Ai.IKeyProtector aiProtector = null!;
    private AfsBench.Core.Ai.AiService aiService = null!;
    private GameStore gameStore = null!;
    private GameWindowInfo gameWindows = null!;
    private ILogger gameLog = null!;
    private GamesViewModel games = null!;
    // Tecla de gravar e tecla do overlay: com o painel de Configurações esperando uma tecla nova, ela vai para ele.
    private Func<int, bool> settingsTakesKey = _ => false;
    private BenchmarkRunner benchRunner = null!;
    private OptimizationViewModel optimizationVm = null!;
    private BenchmarkStore benchStore = null!;
    private OverviewViewModel overview = null!;
    private NetworkViewModel networkVm = null!;
    private BatteryViewModel? batteryVm;
    private Lazy<string?> steamDir = null!;
    private Lazy<IReadOnlyList<string>> pciIds = null!;
    private MachineLayoutService layoutService = null!;
    private LibraryViewModel library = null!;
    private TaskCompletionSource libraryReady = null!;
    private Task libraryLoaded = null!;
    private FpsDatabase fpsDb = null!;
    private CompareViewModel compare = null!;
    private GpuViewModel gpuVm = null!;
    private ShellViewModel shell = null!;
    private TimeSpan configuredInterval;
    private EstimateViewModel estimate = null!;


    public override void Initialize()
    {
        initializeMs = Program.MsSinceProcessStart;
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>Monta o programa em ordem: serviços e telas, janela, encerramento e sensores (cada parte fica num App.*.cs).</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            desktop = lifetime;
            InitCoreServices();
            CreateHardwareAndSensors();
            CreateTestServices();
            CreateGameServices();
            CreateBenchmarks();
            CreateOptimizationAndOverview();
            CreateLibraryAndLayout();
            CreateResultsAndGpu();
            CreateShell();
            ShowMainWindow();
            WireLifetime();
            SetUpMonitoring();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
