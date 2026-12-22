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
    /// <summary>Pastas, configurações, log e proteção contra erro não tratado: a primeira coisa que sobe.</summary>
    private void InitCoreServices()
    {
        paths = AppPaths.Default;
        settings = new SettingsStore(paths).Load();
        loggerFactory = LoggerFactory.Create(b => b.AddProvider(new FileLoggerProvider(paths.LogsDir)));
        log = loggerFactory.CreateLogger<App>();
        // Erro que nenhuma tela tratou: vai para o log e vira um aviso, em vez de o programa sumir sem registro.
        AfsBench.App.Logging.CrashGuard.Install(loggerFactory.CreateLogger("Erros"), message =>
        {
            toast ??= new AfsBench.App.Devices.ToastWindow();
            toast.Notify("Algo deu errado", $"O AfsBench continuou aberto e anotou o erro no log. ({message})", "Icon.alert");
        });
        // Explorer pelo caminho completo (C:\Windows\explorer.exe), nunca procurado pelo PATH.
        explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        log.LogInformation("AfsBench iniciado (administrador: {Elevated})", AdminStatus.IsElevated());
    }

    // O Explorer já aberto mostra o arquivo; abrir o navegador daqui o deixaria rodando como administrador.
    /// <summary>Depois de salvar o relatório: abre a pasta dele e o próprio arquivo (no navegador padrão), pelo Explorer, como o usuário comum.</summary>
    private void RevealInExplorer(string file)
    {
        try
        {
            if (Path.GetDirectoryName(file) is { Length: > 0 } dir)
                OpenWithExplorer(dir);
            OpenWithExplorer(file);
        }
        catch (Exception ex) { log.LogWarning(ex, "Não foi possível abrir o relatório e a pasta"); }
    }

    private void OpenWithExplorer(string path)
    {
        var psi = new System.Diagnostics.ProcessStartInfo(explorerPath) { UseShellExecute = false };
        psi.ArgumentList.Add(path);
        System.Diagnostics.Process.Start(psi)?.Dispose();
    }

    // As redes do Início pelo Explorer (abre o navegador padrão como o usuário, não como administrador). Só os
    // endereços fixos do SocialLinks passam; o endereço vai como um argumento só, sem montar linha de comando.
    /// <summary>Ajustes da IA; ligar ou desligar mostra ou esconde o balão do assistente na hora.</summary>
    private readonly AiConnectionMemo aiConnection = new();


    private AiSettingsViewModel MakeAiSettings()
    {
        var vm = new AiSettingsViewModel(settingsStore.Load, settingsStore.Save, aiProtector, aiService, OpenAiHelpUrl);
        vm.Changed += () =>
        {
            assistantVm.Refresh();
            games?.RamMode?.RefreshStatus(); // IA desligada: a análise antiga do Modo RAM some na hora
        };
        _ = vm.StartAutoCheckAsync(aiConnection);
        return vm;
    }

    /// <summary>"Ligar Modo leve" pedido pela IA e clicado pela pessoa: grava e aplica na hora.</summary>
    private string EnableLightModeFromAi()
    {
        settingsStore.Save(settingsStore.Load() with { LightMode = true });
        AfsBench.App.Theme.LightMode.Apply(true);
        return "Pronto, liguei o Modo leve. Para desligar: Ajustes > Aparência > Modo leve.";
    }

    /// <summary>
    /// Análise da IA de cada jogo do relatório (só com a IA ligada nos Ajustes): automática ao gerar. Pega a partida mais recente com 3 minutos ou mais
    /// de cada jogo (até 8 jogos, os mais jogados), pergunta em paralelo e espera no máximo 75 segundos. Quem não respondeu fica sem análise: o relatório sai do mesmo jeito.
    /// </summary>
    private IReadOnlyDictionary<string, string>? AiReportNotes(IReadOnlyList<GameSessionRecord> sessions)
    {
        if (!aiService.Enabled || sessions.Count == 0)
            return null;
        try
        {
            var s = settingsStore.Load();
            var inv = hardware.Inventory ?? new InventoryStore(paths).Load();
            var picks = sessions.GroupBy(x => x.Game.ExeName, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Total: g.Sum(x => x.Fps.Measured.TotalMinutes),
                    Pick: g.Where(x => x.Fps.Measured.TotalMinutes >= 3).OrderByDescending(x => x.StartedAt).FirstOrDefault() ?? g.OrderByDescending(x => x.Fps.Measured).First()))
                .OrderByDescending(x => x.Total).Take(8).Select(x => x.Pick).ToList();
            var jobs = picks.Select(r =>
            {
                s.GameNotes.TryGetValue(r.Game.ExeName, out var note);
                var name = AfsBench.Core.Games.GameNaming.Display(r.Game.ExeName, r.Game.Name, s.GameNames);
                var extra = AfsBench.Core.Ai.GameAiContext.Build(r, sessions, inv, s.RamMode.Exceptions, note);
                return (r.Game.ExeName, Task: aiService.AnalyzeAsync(r, name, extra));
            }).ToList();
            Task.WaitAll([.. jobs.Select(j => (Task)j.Task)], TimeSpan.FromSeconds(75));
            var notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (exe, task) in jobs)
                if (task.IsCompletedSuccessfully && task.Result is { Ok: true } reply)
                    notes[exe] = reply.Text;
            return notes.Count > 0 ? notes : null;
        }
        catch (Exception ex) when (ex is AggregateException or InvalidOperationException or IOException)
        {
            log.LogWarning(ex, "Não consegui gerar a análise da IA do relatório");
            return null;
        }
    }

    /// <summary>"Tema escuro/claro/igual ao Windows" pedido pela IA e clicado pela pessoa: grava e aplica na hora.</summary>
    private string SetThemeFromAi(string mode)
    {
        var s = settingsStore.Load() with { Theme = mode };
        settingsStore.Save(s);
        AfsBench.App.Theme.ThemeManager.Apply(s.Ambiente, s.Theme, SystemIsLight());
        return mode switch { "claro" => "Pronto, deixei o tema claro.", "escuro" => "Pronto, deixei o tema escuro.", _ => "Pronto, o tema agora segue o do Windows." };
    }

    private string DisableLightModeFromAi()
    {
        settingsStore.Save(settingsStore.Load() with { LightMode = false });
        AfsBench.App.Theme.LightMode.Apply(false);
        return "Pronto, desliguei o Modo leve.";
    }

    /// <summary>Abre só a página de pegar a chave de um dos provedores de IA da lista.</summary>
    private void OpenAiHelpUrl(Uri url)
    {
        if (url.Scheme != Uri.UriSchemeHttps || !AfsBench.Core.Ai.AiProviders.All.Any(p => Uri.TryCreate(p.KeyHelpUrl, UriKind.Absolute, out var u) && u.Host == url.Host))
            return;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo(explorerPath) { UseShellExecute = false };
            psi.ArgumentList.Add(url.AbsoluteUri);
            System.Diagnostics.Process.Start(psi)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            log.LogWarning(ex, "Não consegui abrir a página da chave de IA");
        }
    }

    private static readonly HttpClient updateHttp = NewUpdateHttp();

    private static HttpClient NewUpdateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("AfsBench");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    /// <summary>Lê a resposta do GitHub (null se deu erro). Só o endereço do repositório do AfsBench é aceito.</summary>
    private static async Task<string?> GetUpdateText(string url, CancellationToken ct)
    {
        if (url != AfsBench.Core.Updates.UpdateChecker.ApiUrl) return null;
        try
        {
            using var r = await updateHttp.GetAsync(url, ct).ConfigureAwait(false);
            return r.IsSuccessStatusCode ? await r.Content.ReadAsStringAsync(ct).ConfigureAwait(false) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException) { return null; }
    }

    /// <summary>
    /// Fecha o AfsBench (com a limpeza de sempre) e abre de novo alguns segundos depois. Usado depois de instalar o driver
    /// dos sensores. Quem abre é um cmd escondido, que espera o programa fechar; se algo falhar, nada é fechado.
    /// </summary>
    private void RestartThisApp()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
            return;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c ping -n 4 127.0.0.1 >nul & start \"\" \"{exe}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            System.Diagnostics.Process.Start(psi)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return;
        }
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
            window.Close();
    }

    /// <summary>Baixa um arquivo da release (só do repositório do AfsBench), gravando aos poucos e avisando o progresso.</summary>
    private static async Task DownloadUpdateFile(string url, string dest, IProgress<double>? progress, CancellationToken ct)
    {
        if (!AfsBench.Core.Updates.UpdateInstaller.IsAllowedDownloadUrl(url))
            throw new AfsBench.Core.Updates.UpdateException("Endereço de download não permitido.");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AfsBench");
        using var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        r.EnsureSuccessStatusCode();
        var total = r.Content.Headers.ContentLength ?? 0;
        await using var src = await r.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
        var buf = new byte[81920];
        long done = 0;
        int n;
        while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
        {
            await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
            done += n;
            if (total > 0) progress?.Report((double)done / total);
        }
        if (total > 0 && done != total)
            throw new IOException("download incompleto");
    }

    /// <summary>Roda o script de troca (escondido) e fecha o programa; o script espera o fechamento, troca a pasta e reabre.</summary>
    private void ApplyUpdateScript(string script)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", AfsBench.Core.Updates.UpdateInstaller.LaunchArguments(script))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            System.Diagnostics.Process.Start(psi)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return;
        }
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
            window.Close();
    }

    private void OpenUpdateUrl(string url)
    {
        if (!AfsBench.Core.Updates.UpdateChecker.IsAllowedUrl(url)) return;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo(explorerPath) { UseShellExecute = false };
            psi.ArgumentList.Add(url);
            System.Diagnostics.Process.Start(psi)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            log.LogWarning(ex, "Não consegui abrir a página da atualização");
        }
    }

    private void OpenSocialUrl(Uri url)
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

    // Instaladores de aberturas anteriores que não foram apagados (o programa fechou no meio, por exemplo).
    // (roda no passo "depois" da abertura escalonada, não junto com a janela)
    private void CleanDownloads() => _ = Task.Run(() => AfsBench.Windows.Security.ProtectedFolder.CleanLeftovers(AfsBench.Windows.Drivers.DriverUpdates.DownloadFolder));

    private void Post(Action a)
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

    // Nome da placa: a que está trabalhando agora (integrada + dedicada), senão a primeira do inventário.
    private (string? Gpu, string? Cpu) GamePartNames() =>
        ((engine?.Latest is { } snap ? SensorPicker.MainGpuName(snap) : null) ?? hardware.Inventory?.Gpus.FirstOrDefault()?.Name,
         hardware.Inventory?.Cpus.FirstOrDefault()?.Name);

    private void WarmGameWindows() => _ = Task.Run(gameWindows.WarmUp); // lê Steam, Epic, GOG e Ubisoft em segundo plano

    // Disco e carregamento: na unidade do Windows usa a pasta do AfsBench; em outra unidade, uma pasta própria nela.
    private string BenchDir(string? root, string name) =>
        root is null || root.Equals(Path.GetPathRoot(paths.Root), StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(paths.Root, name)
            : Path.Combine(root, "AfsBench-" + name);

    private IBenchmarkEngine EngineFor(BenchmarkDefinition d, string? drive, long diskMb) =>
        d == BenchmarkCatalog.CpuMulti ? new CpuRenderEngine(Environment.ProcessorCount)
        : d == BenchmarkCatalog.CpuSingle ? new CpuRenderEngine(1)
        : d == BenchmarkCatalog.CpuGame ? new CpuGameEngine()
        : d == BenchmarkCatalog.GpuScene ? new GpuChildEngine(GpuChild.Scene, Environment.ProcessPath!, GpuTarget.Pick(hardware.Inventory)?.Name)
        : d == BenchmarkCatalog.GpuRt ? new GpuChildEngine(GpuChild.Raytrace, Environment.ProcessPath!, GpuTarget.Pick(hardware.Inventory)?.Name)
        : d == BenchmarkCatalog.MapLoad ? new MapLoadEngine(BenchDir(drive, "bench-carregamento"))
        : d == BenchmarkCatalog.RamBandwidth ? MemorySpeedEngine.Bandwidth()
        : d == BenchmarkCatalog.RamLatency ? MemorySpeedEngine.Latency()
        : new DiskEngine(BenchDir(drive, "bench-disco"), diskMb);

    private GuardLimits BenchLimits() => new(
        ThermalLimits.CpuLimit(engine?.Latest is { } snap ? ThermalLimits.DetectCpuTjMax(snap) : null, null), ThermalLimits.GpuLimit(null),
        settingsStore.Load().ThermalProtection);

    // Partidas de programas que não são jogo (salvas antes de entrarem na lista, ou marcadas com NÃO É JOGO) ficam fora do relatório.
    // A lista de ignorados vem de uma leitura só, guardada por 2 s (uma por item lia o arquivo de novo e podia falhar).
    private bool IsGame(GameInfo g)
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

    // Jogos das lojas mais os adicionados à mão (abrem pelo Explorer, como os outros).
    private string FoundGamesFile => Path.Combine(paths.Root, "biblioteca-pastas.txt");

    // Jogos das lojas, os achados nas pastas na última procura (arquivo guardado) e os adicionados à mão.
    private IReadOnlyList<LibraryGame> LibraryScan() =>
    [
        .. StoreLibrary.Scan(),
        .. FoundGamesCache.Load(FoundGamesFile),
        .. settingsStore.Load().ManualGames.Select(m => new LibraryGame(Path.GetDirectoryName(m.Path) ?? m.Path, m.Name,
            m.Store ?? LibraryRow.ManualStore, m.Path, Manual: true)),
    ];

    private void WarmPciIds() => _ = Task.Run(() => pciIds.Value);

    // Compatibilidade de overclock na BIOS para o relatório completo.
    private OcGuideResult OcReport()
    {
        var inv = hardware.Inventory ?? new InventoryStore(paths).Load();
        var board = inv?.Board;
        return OcGuide.Build(inv?.Cpus.FirstOrDefault()?.Name, board?.Manufacturer, board?.Model,
            OcGuide.Chipset(board?.Model, pciIds.Value), BatteryPresence.HasBattery());
    }

    // Plano de energia que ficou trocado por um JOGAR (o AfsBench caiu ou fechou com o jogo aberto): volta.
    private void RestorePlan() => _ = Task.Run(launcher.RestorePlanIfMarked);

    private async Task<string?> PickExe(string title)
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

    private async Task<string?> PickBundle()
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

    private void RefreshBattery() => _ = batteryVm?.RefreshAsync();

    private void LoadLibrary() => _ = LoadLibraryAsync();

    // Primeiro a lista rápida (lojas e o que a última procura achou); depois, sem pressa e em segundo plano, a procura nas
    // pastas de jogos e as capas que faltam. Nada disso segura a abertura do programa.
    private async Task LoadLibraryAsync()
    {
        try
        {
            library.LoadSettings();
            await library.RefreshAsync();
        }
        catch (Exception ex) { log.LogWarning(ex, "Não consegui carregar a Biblioteca"); }
        finally { libraryReady.TrySetResult(); }
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4));
            await library.DeepScanAsync();
            await library.FetchMissingCoversAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or HttpRequestException)
        {
            log.LogWarning(ex, "Procura de jogos e capas em segundo plano parou");
        }
    }

    /// <summary>Onde o .exe do jogo mora: o último caminho visto (guardado) ou o do processo aberto agora; null se não se sabe.</summary>
    private string? ExePathOf(string exe)
    {
        if (string.IsNullOrWhiteSpace(exe))
            return null;
        var cur = settingsStore.Load();
        var known = cur.GameExePaths.TryGetValue(exe, out var p) && File.Exists(p) ? p : null;
        string? live = null;
        try
        {
            foreach (var pr in System.Diagnostics.Process.GetProcessesByName(exe))
            {
                using (pr)
                    live ??= pr.MainModule?.FileName;
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { }
        if (live is not null && !string.Equals(live, known, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var map = AppSettings.Editable(cur.GameExePaths);
                map[exe] = live;
                settingsStore.Save(cur with { GameExePaths = map });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return live ?? known;
    }

    private (DateTime At, HashSet<string> Set) ignoredSnap = (DateTime.MinValue, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    private readonly object ignoredLock = new();

    private void LogOptimization(string what, OptimizationReport r) =>
        optimizationLog?.LogInformation("{What}: {Done}{Warnings}", what, string.Join("; ", r.Done),
            r.Warnings.Count > 0 ? " | avisos: " + string.Join(" ", r.Warnings) : "");

    private void LogRamMode(string what, AfsBench.Core.RamMode.RamModeReport r) =>
        ramLog?.LogInformation("{What}: {Done}{Warnings}", what, string.Join("; ", r.Done),
            r.Warnings.Count > 0 ? " | avisos: " + string.Join(" ", r.Warnings) : "");

    /// <summary>O jogo de agora para o Modo RAM: o que o rastreador detectou e o processo em tela cheia no primeiro plano.</summary>
    private AfsBench.Core.RamMode.RamGameInfo CurrentRamGame()
    {
        string? fullscreen = null;
        try
        {
            IGameWindowInfo windows = gameWindows;
            if (windows.Foreground() is { } fg && windows.Screen(fg.Pid) != ScreenMode.Windowed)
                fullscreen = fg.ProcessName;
        }
        catch (Exception) { /* sem janela em primeiro plano: só vale o jogo detectado */ }
        return new AfsBench.Core.RamMode.RamGameInfo(gameTracker.Live.Game?.ExeName, fullscreen);
    }

    /// <summary>Pixels BGRA do ícone viram uma imagem da tela.</summary>
    private static Avalonia.Media.Imaging.WriteableBitmap ToBitmap(IconPixels px)
    {
        // Ícone pequeno (o .exe só tem 32 px): amplia com suavização para não aparecer em quadradinhos.
        var (w, h, bytes) = IconScaler.Upscale(px.Width, px.Height, px.Bgra, 256);
        var bmp = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(w, h), new Vector(96, 96),
            Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using var fb = bmp.Lock();
        for (var y = 0; y < h; y++)
            System.Runtime.InteropServices.Marshal.Copy(bytes, y * w * 4, fb.Address + y * fb.RowBytes, w * 4);
        return bmp;
    }
}
