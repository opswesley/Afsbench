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
    /// <summary>Tema, janela principal e o início da abertura em passos (depois que a janela abre).</summary>
    private void ShowMainWindow()
    {
        log.LogInformation("Abertura: Main {Main} ms, Avalonia {Init} ms, serviços {Services} ms",
            Program.MainStartedMs, initializeMs, Program.MsSinceProcessStart);
        AfsBench.App.Theme.Ambientes.Custom = settings.CustomTheme;
        AfsBench.App.Theme.VidroJanela.Registro = texto => log.LogInformation("{Texto}", texto);
        AfsBench.App.Theme.SkinManager.Apply(settings.Skin);
        AfsBench.App.Theme.ThemeManager.Apply(settings.Ambiente, settings.Theme, SystemIsLight());
        // Com o modo "Igual ao Windows", acompanha o Windows na hora quando ele troca de claro para escuro.
        if (PlatformSettings is { } platform)
            platform.ColorValuesChanged += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                var atual = settingsStore.Load();
                if (atual.Theme == "sistema")
                    AfsBench.App.Theme.ThemeManager.Apply(atual.Ambiente, atual.Theme, SystemIsLight());
            });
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
            // Só para testes de tela: abre direto a galeria de modelos do overlay.
            if (Environment.GetEnvironmentVariable("AFSBENCH_AUTOGALERIA") == "1")
                Dispatcher.UIThread.Post(() => { games.Tab = "overlay"; games.GalleryOpen = true; });
            // Depois da janela: o resto liga em passos pequenos (sensores, jogos, USB, biblioteca, inventário), sem brigar pelo disco.
            BeginStaggeredStartup();
        };
    }

    // Aviso de pendrive, HD externo e USB (WMI): liga depois da janela, sem atrasar a abertura.
    private void StartDeviceWatcher() => _ = Task.Run(() =>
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

    /// <summary>Fechar a janela encerra tudo; abrir o AfsBench de novo traz este para a frente.</summary>
    private void WireLifetime()
    {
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
    }

    // Abertura em passos: cada um roda uma vez só (a Biblioteca pode ser chamada antes, ao abrir a aba), e nenhum
    // passo derruba os outros. Janela e dados baratos primeiro, depois sensores, e o resto aos poucos.
    private void BeginStaggeredStartup()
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
        // Atualização sozinha: depois que tudo abriu (e a tela de carregamento saiu), uma vez por abertura.
        Later(TimeSpan.FromSeconds(20), DispatcherPriority.Background, Once("atualização automática", () => _ = AutoUpdateAsync()));
    }
}
