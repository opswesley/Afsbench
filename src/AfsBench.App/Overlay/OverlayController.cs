using AfsBench.App.ViewModels;
using AfsBench.App.Theme;
using AfsBench.Core.Games;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Windows.Games;
using Avalonia;
using Avalonia.Threading;

namespace AfsBench.App.Overlay;

/// <summary>
/// Liga o overlay ao jogo: a cada atualização do <see cref="GameTracker"/> (2 por segundo) monta os dados,
/// mostra ou esconde a janela e a coloca no canto escolhido do monitor do jogo. Roda na thread da interface.
/// </summary>
public sealed class OverlayController : IDisposable
{
    private static readonly TimeSpan PreviewLength = TimeSpan.FromSeconds(10);

    private readonly GameTracker tracker;
    private readonly SettingsStore settingsStore;
    private readonly Func<SensorSnapshot?> latest;
    private readonly Func<(string? Gpu, string? Cpu)> names;
    private readonly Action<Action> post;
    private readonly OverlayViewModel vm = new();
    private readonly DispatcherTimer previewTimer;
    private OverlaySettings settings;
    private IReadOnlyDictionary<string, string> gameNotes = new Dictionary<string, string>();
    private OverlayWindow? window;
    private LiveGameState lastLive = LiveGameState.Idle;
    private DateTime previewUntil;
    private DateTime lastTrackerUpdate;
    private ForegroundWatcher? foreground;
    private bool light;
    private readonly TopmostGuard topmost = new(OverlayNative.IsTopmost, OverlayNative.KeepOnTop);
    // A janela do jogo (processo, monitor) muda raramente: consulta no máximo uma vez por segundo.
    private readonly ThrottledQuery<(int? Pid, bool Covers), AfsBench.Core.Games.PixelRect> area = new(TimeSpan.FromSeconds(1));

    private void OnForegroundChanged()
    {
        if (window is { IsVisible: true } w && w.TryGetPlatformHandle()?.Handle is { } h)
        {
            area.Invalidate();
            topmost.Force(h);
            Place();
        }
    }

    private void StopWatching()
    {
        foreground?.Dispose();
        foreground = null;
    }

    public OverlayController(GameTracker tracker, SettingsStore settingsStore, Func<SensorSnapshot?> latest,
        Func<(string? Gpu, string? Cpu)> names, Action<Action> post)
    {
        this.tracker = tracker;
        this.settingsStore = settingsStore;
        this.latest = latest;
        this.names = names;
        this.post = post;
        var loaded = settingsStore.Load();
        settings = loaded.Overlay;
        gameNotes = loaded.GameNotes;
        var loadedLight = loaded.LightMode;
        // Timer próprio só cobre quando o rastreador de jogos não está mandando atualizações (prévia, ou a leitura
        // de FPS do Windows falhou); senão o overlay seria atualizado duas vezes a cada meio segundo.
        previewTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) =>
        {
            if (DateTime.UtcNow - lastTrackerUpdate > TimeSpan.FromSeconds(1))
                Update();
        });
        light = loadedLight;
        LightMode.Changed += OnLightChanged;
        tracker.Updated += OnUpdated;
    }

    private void OnLightChanged(bool on) => post(() =>
    {
        light = on;
        if (window is not null)
        {
            vm.LightMode = on;
            window.Apply(vm);
        }
    });

    private void OnUpdated(LiveGameState live) => post(() =>
    {
        lastLive = live;
        lastTrackerUpdate = DateTime.UtcNow;
        Update();
    });

    /// <summary>Relê as configurações (o usuário mudou algo na aba Jogos).</summary>
    public void Refresh()
    {
        var loaded = settingsStore.Load();
        settings = loaded.Overlay;
        gameNotes = loaded.GameNotes;
        light = loaded.LightMode;
        Update();
    }

    /// <summary>Mostra o overlay com números de exemplo por 10 s, para escolher modelo, canto e tamanho sem jogo aberto.</summary>
    public void ShowPreview()
    {
        var loaded = settingsStore.Load();
        settings = loaded.Overlay;
        light = loaded.LightMode;
        gameNotes = loaded.GameNotes;
        previewUntil = DateTime.UtcNow + PreviewLength;
        previewTimer.Start();
        Update();
    }

    private void Update()
    {
        // Caixinha marcada: sempre na tela (fora de jogo mostra os sensores e o FPS fica "-").
        // Desmarcada: nunca aparece, a não ser na prévia de 10 s.
        var preview = DateTime.UtcNow < previewUntil;
        // O timer próprio mantém os sensores atualizando mesmo se a leitura de FPS do Windows falhar.
        if (preview || settings.Enabled)
            previewTimer.Start();
        else
            previewTimer.Stop();
        if (!preview && !settings.Enabled)
        {
            window?.Hide();
            StopWatching();
            return;
        }

        var (gpu, cpu) = names();
        var data = preview && lastLive.Game is null
            ? OverlayDataBuilder.Sample with { GpuName = OverlayDataBuilder.ShortGpu(gpu ?? "RTX 5060"), CpuName = OverlayDataBuilder.ShortCpu(cpu ?? "XEON E5-2667 V4") }
            : OverlayDataBuilder.Build(latest(), lastLive, gpu, cpu);
        vm.LightMode = light;
        vm.GraphicsNote = data.Game is { } game && gameNotes.TryGetValue(game.ExeName, out var note) ? note
            : preview && lastLive.Game is null ? "Ultra · DLSS Qualidade" : "";
        vm.Apply(data, settings);

        if (window is null)
        {
            window = new OverlayWindow(vm);
            window.Opened += (_, _) =>
            {
                if (window.TryGetPlatformHandle()?.Handle is { } h)
                    OverlayNative.MakeClickThrough(h);
            };
            window.SizeChanged += (_, _) => Place();
        }
        window.Apply(vm);
        if (!window.IsVisible)
        {
            window.Show();
            // Enquanto o overlay aparece: volta para cima na hora em que o jogo vira a janela ativa.
            foreground ??= new ForegroundWatcher();
            foreground.Changed += OnForegroundChanged;
        }

        if (window.TryGetPlatformHandle()?.Handle is { } hwnd)
            topmost.Check(hwnd);
        Place();
    }

    private void Place()
    {
        if (window is null)
            return;
        // Jogo ocupando o monitor inteiro: usa a tela toda (a barra de tarefas fica escondida atrás do jogo).
        var key = (lastLive.Game is not null ? lastLive.Pid : null, lastLive.CoversScreen);
        var workArea = area.Get(key, k => (k.Pid is { } pid ? OverlayNative.AreaOfProcessWindow(pid, k.Covers) : null)
                                          ?? OverlayNative.PrimaryWorkArea());
        var s = window.RenderScaling;
        var w = (int)Math.Ceiling(window.Bounds.Width * s);
        var h = (int)Math.Ceiling(window.Bounds.Height * s);
        if (w == 0 || h == 0)
            return;
        // Margem acompanha a escala do Windows (24 px em 100%, 36 px em 150%...).
        var (x, y) = OverlayPlacement.Position(workArea, w, h, settings.Corner, (int)Math.Round(OverlayPlacement.Margin * s));
        var target = new PixelPoint(x, y);
        if (window.Position != target)
            window.Position = target;
    }

    public void Dispose()
    {
        tracker.Updated -= OnUpdated;
        LightMode.Changed -= OnLightChanged;
        previewTimer.Stop();
        foreground?.Dispose();
        window?.Close();
    }
}
