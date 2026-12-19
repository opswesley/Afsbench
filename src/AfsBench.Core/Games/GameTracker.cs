using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Games;

/// <summary>Quadros entregues pelos programas (ETW no Windows). <c>Present</c> chega fora da thread da interface.</summary>
public interface IFrameSource : IDisposable
{
    /// <summary>(pid, instante do quadro em ms, no relógio da própria fonte).</summary>
    event Action<int, double>? Present;

    /// <summary>A captura caiu depois de começar e não voltou (com o motivo). Fontes que nunca caem não precisam dele.</summary>
    event Action<string>? Stopped { add { } remove { } }

    /// <summary>Começa a escutar; devolve null ou o motivo da falha.</summary>
    string? Start();

    /// <summary>Eventos que o Windows descartou antes de chegar (FPS medido fica abaixo do real).</summary>
    long LostEvents => 0;

    /// <summary>
    /// true quando o processo entrega quadros pelo DXGI/D3D9. Jogos OpenGL/Vulkan sem isso, ocupando a tela
    /// inteira, quase sempre estão em tela cheia exclusiva (nenhuma janela aparece por cima).
    /// </summary>
    bool PresentsThroughDxgi(int pid) => true;

    /// <summary>
    /// O Windows está montando a tela por cima dos quadros do processo (janela sem bordas comum, overlay aparece):
    /// true. Entregando direto na tela (tela cheia exclusiva): false. Sem sinal claro: null.
    /// </summary>
    bool? ComposedByWindows(int pid) => null;
}

/// <summary>Janela em primeiro plano e dados do jogo. Nunca lança.</summary>
/// <summary>Como a janela do jogo ocupa a tela.</summary>
public enum ScreenMode { Windowed, CoversScreen, ExclusiveFullscreen }

public interface IGameWindowInfo
{
    ForegroundApp? Foreground();
    bool IsAlive(int pid);
    GameInfo Describe(int pid, string processName);

    /// <summary>Janela, tela inteira (sem bordas ou exclusiva) ou tela cheia exclusiva do DirectX.</summary>
    ScreenMode Screen(int pid) => ScreenMode.Windowed;
}

public sealed record LiveGameState(
    GameInfo? Game, double? CurrentFps, double? FrameTimeMs, FpsSummary? Session, FpsSummary? Capture, TimeSpan? CaptureElapsed)
{
    public static LiveGameState Idle { get; } = new(null, null, null, null, null, null);

    /// <summary>Processo do jogo (para achar o monitor dele).</summary>
    public int? Pid { get; init; }

    /// <summary>Gargalo de agora (null quando nada está no limite ou ainda não deu para concluir).</summary>
    public BottleneckVerdict? Warning { get; init; }

    /// <summary>Tempos de quadro mais recentes, em ms (para o gráfico de frametime).</summary>
    public IReadOnlyList<double> FrameTimes { get; init; } = [];

    /// <summary>A janela do jogo ocupa o monitor inteiro (o overlay usa a tela toda, não só a área sem a barra de tarefas).</summary>
    public bool CoversScreen { get; init; }

    /// <summary>O jogo parece estar em tela cheia exclusiva: o overlay não consegue aparecer por cima.</summary>
    public bool ExclusiveFullscreen { get; init; }
}

public enum CaptureResult { Started, Saved, NoGame, TooShort }

/// <summary>
/// Junta tudo dos jogos: detecta o jogo, grava o resumo da partida em segundo plano e as capturas da tecla.
/// Os quadros chegam pela thread da fonte; o resto roda num timer de 500 ms. Gravar em disco fica fora do lock.
/// </summary>
public sealed class GameTracker(
    IFrameSource frames, IGameWindowInfo windows, GameStore store, Func<AppSettings> settings,
    Func<(string? Gpu, string? Cpu)> hardware, TimeProvider time) : IDisposable
{
    public static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan SessionIgnoreFirst = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan MinSession = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan MinCapture = TimeSpan.FromSeconds(10);
    private const double StreakGapMs = 10_000;

    private sealed class PidFrames
    {
        public int Current, Older1, Older2, Older3; // meio segundo atual e os três anteriores
        public double LastFps; // FPS dos últimos 2 s completos, fechado no tick (estável entre um tick e outro)
        public double StreakStart, Last;
    }

    private sealed class Run(GameInfo game, DateTimeOffset startedAt, FpsAccumulator fps)
    {
        public GameInfo Game { get; } = game;
        public DateTimeOffset StartedAt { get; } = startedAt;
        public FpsAccumulator Fps { get; private set; } = fps;
        public SessionStats Stats { get; private set; } = new();

        /// <summary>O ponto mais cheio da RAM visto até agora e quem ocupava memória nesse momento.</summary>
        public double PeakRam { get; set; }
        public IReadOnlyList<ProcessMemory>? RamHogs { get; set; }
        public DateTimeOffset LastHogSample { get; set; }
        public string? Note { get; init; }
        public BottleneckAnalyzer Bottlenecks { get; private set; } = new(game.RefreshHz, game.MaxRefreshHz, game.DesktopRefreshHz);

        /// <summary>true depois de um <see cref="GameTracker.ResetStats"/>: os números daqui em diante são só os de depois dele.</summary>
        public bool WasReset { get; private set; }

        /// <summary>Recomeça os números (FPS, sensores e gargalos) sem mexer em quem é o jogo nem na hora em que começou.</summary>
        public void ResetStats(FpsAccumulator newFps)
        {
            Fps = newFps;
            Stats = new SessionStats();
            Bottlenecks = new BottleneckAnalyzer(Game.RefreshHz, Game.MaxRefreshHz, Game.DesktopRefreshHz);
            WasReset = true;
        }
    }

    private const int FrameTimesShown = 120;

    private readonly object gate = new();
    private readonly GameDetector detector = new(GameDetector.DefaultExcluded);
    private readonly Dictionary<int, PidFrames> perPid = [];
    private readonly List<double> recent = [];
    private ITimer? timer;
    private Run? session;
    private Run? capture;
    private int activePid;

    public event Action<GameSessionRecord>? SessionSaved;
    public event Action<CaptureRecord>? CaptureSaved;
    public event Action<LiveGameState>? Updated;

    /// <summary>Diagnóstico a cada 5 s enquanto não há jogo (primeiro plano e quem mais entrega quadros).</summary>
    public event Action<string>? Trace;

    /// <summary>Os programas que mais usam memória agora (sem o jogo). Montado no App; null = não mede.</summary>
    public Func<int, IReadOnlyList<ProcessMemory>>? MemoryHogs { get; set; }

    /// <summary>A placa está cortando clock por calor agora? (NVIDIA pela NVML; null quando não dá para saber.)</summary>
    public Func<bool?>? GpuThermalThrottle { get; set; }

    /// <summary>A placa está segurando o clock no limite de energia (NVIDIA); null sem essa informação.</summary>
    public Func<bool?>? GpuPowerLimited { get; set; }

    private const int TraceEveryTicks = 10;
    private const int TracePlayingEveryTicks = 120;
    private int idleTicks, playingTicks;
    private HashSet<string> ignored = new(StringComparer.OrdinalIgnoreCase);
    private bool exclusiveFullscreen, coversScreen;
    private DateTimeOffset lastActiveFrames;
    private static readonly TimeSpan CurrentFpsTimeout = TimeSpan.FromSeconds(2);

    public LiveGameState Live { get; private set; } = LiveGameState.Idle;

    /// <summary>A medição de FPS parou no meio e não voltou sozinha (com o motivo). Chega fora da thread da interface.</summary>
    public event Action<string>? FramesStopped;

    public string? Start()
    {
        frames.Present += OnPresent;
        frames.Stopped += OnStopped;
        var error = frames.Start();
        if (error is null)
            timer = time.CreateTimer(_ => Tick(), null, TickInterval, TickInterval);
        return error;
    }

    /// <summary>Processo do próprio AfsBench: a janela do benchmark e do estresse de GPU desenham quadros, mas não são jogo.</summary>
    public int OwnProcessId { get; init; } = Environment.ProcessId;

    private void OnStopped(string reason) => FramesStopped?.Invoke(reason);

    private void OnPresent(int pid, double t)
    {
        if (pid == OwnProcessId)
            return;
        lock (gate)
        {
            if (!perPid.TryGetValue(pid, out var p))
                perPid[pid] = p = new PidFrames { StreakStart = t, Last = t };
            if (t - p.Last > StreakGapMs)
                p.StreakStart = t;
            p.Last = Math.Max(p.Last, t);
            p.Current++;

            if (session is null || pid != activePid)
                return;
            session.Fps.AddPresent(t);
            capture?.Fps.AddPresent(t);
            recent.Add(t);
            if (recent.Count > 2000)
                recent.RemoveRange(0, 1000);
        }
    }

    public void OnSnapshot(SensorSnapshot s)
    {
        // A leitura da NVIDIA fica fora da trava: a contagem de quadros nunca espera por ela.
        bool? throttle = null, powerLimited = null;
        if (session is not null)
        {
            throttle = GpuThermalThrottle?.Invoke();
            powerLimited = GpuPowerLimited?.Invoke();
        }
        lock (gate)
        {
            session?.Stats.Add(s);
            if (session is not null)
                session.Bottlenecks.Add(Sample(s, perPid.TryGetValue(activePid, out var p) ? p.LastFps : 0, throttle, powerLimited));
            capture?.Stats.Add(s);
        }

        SampleRamHogs(s);
    }

    /// <summary>
    /// Quando a RAM passa de 85% e é o ponto mais cheio da partida, guarda quais programas ocupavam memória (no máximo uma
    /// olhada a cada 15 s, para não pesar). Assim a análise diz quem fechar, em vez de um conselho solto.
    /// </summary>
    private void SampleRamHogs(SensorSnapshot s)
    {
        var read = MemoryHogs;
        Run? run;
        int pid;
        lock (gate)
        {
            run = session;
            pid = activePid;
        }

        if (read is null || run is null)
            return;
        var ram = s.Readings.Where(r => r.ComponentType == "Memória" && r.Kind == SensorKind.Load && r.Value is > 0 and <= 100)
            .Select(r => r.Value!.Value).DefaultIfEmpty(0).Max();
        var now = time.GetUtcNow();
        if (ram < 85 || ram <= run.PeakRam || now - run.LastHogSample < TimeSpan.FromSeconds(15))
            return;
        run.LastHogSample = now;
        try
        {
            var hogs = read(pid);
            lock (gate)
            {
                run.PeakRam = ram;
                run.RamHogs = hogs;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            // Sem a lista, a análise só não cita os programas.
        }
    }

    /// <summary>Processos que o usuário marcou como "não é jogo" (comparação sem diferenciar maiúsculas).</summary>
    public void SetIgnored(IEnumerable<string> exeNames)
    {
        lock (gate)
            ignored = new HashSet<string>(exeNames, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>"Não é jogo": esquece o jogo atual sem salvar a partida e não reconhece mais esse processo.</summary>
    /// <returns>O nome do processo ignorado, ou null se não havia jogo.</returns>
    public string? IgnoreCurrentGame()
    {
        lock (gate)
        {
            if (session is null)
                return null;
            var exe = session.Game.ExeName;
            ignored = new HashSet<string>(ignored.Append(exe), StringComparer.OrdinalIgnoreCase);
            session = null;
            capture = null;
            activePid = 0;
            recent.Clear();
            detector.Forget();
            Live = LiveGameState.Idle;
            return exe;
        }
    }

    public CaptureResult ToggleCapture()
    {
        CaptureRecord? saved;
        lock (gate)
        {
            if (capture is null)
            {
                if (session is null)
                    return CaptureResult.NoGame;
                settings().GameNotes.TryGetValue(session.Game.ExeName, out var note);
                capture = new Run(session.Game, time.GetUtcNow(), new FpsAccumulator(TimeSpan.Zero)) { Note = note };
                Live = BuildLive();
                return CaptureResult.Started;
            }
            saved = FinishCapture();
            Live = BuildLive();
        }
        if (saved is null)
            return CaptureResult.TooShort;
        Persist(saved);
        return CaptureResult.Saved;
    }

    /// <summary>
    /// Zera os números ao vivo do jogo atual (mínimo, média, máximo, 1% e 0,1% low, sensores e gargalos), por exemplo
    /// depois da tela de carregamento de um jogo instável. Uma gravação em andamento continua gravando, só com os números
    /// recomeçados. Não apaga nada do histórico. A partida salva ao fechar o jogo passa a ter só os dados de depois do
    /// último zerar (e, depois de zerar, ela só é salva com pelo menos <see cref="MinCapture"/> de dados, não
    /// <see cref="MinSession"/>: quem zera de propósito não perde a partida inteira por zerar perto do fim).
    /// </summary>
    /// <returns>true se zerou; false quando não há jogo.</returns>
    public bool ResetStats()
    {
        LiveGameState live;
        lock (gate)
        {
            if (session is null)
                return false;
            // Os 15 s ignorados contam desde o primeiro quadro depois de zerar, como no começo da partida.
            session.ResetStats(new FpsAccumulator(SessionIgnoreFirst));
            capture?.ResetStats(new FpsAccumulator(TimeSpan.Zero));
            live = Live = BuildLive();
        }
        Updated?.Invoke(live);
        return true;
    }

    private int ticking;

    /// <summary>
    /// Roda no ThreadPool: um erro aqui não pode fechar o programa no meio do jogo, e um tick lento não pode
    /// encavalar com o próximo (os contadores de FPS girariam duas vezes).
    /// </summary>
    private void Tick()
    {
        if (Interlocked.Exchange(ref ticking, 1) == 1)
            return;
        try { TickCore(); }
        catch (Exception ex) { Trace?.Invoke($"Erro no acompanhamento do jogo: {ex.Message}"); }
        finally { Volatile.Write(ref ticking, 0); }
    }

    private void TickCore()
    {
        GameSessionRecord? endedSession = null;
        CaptureRecord? endedCapture = null;
        LiveGameState live;
        string? trace = null;
        ForegroundApp? foreground = null;
        string? foregroundError = null;
        try { foreground = windows.Foreground(); }
        catch (Exception ex) { foregroundError = ex.Message; }
        var screen = ScreenNow(Volatile.Read(ref activePid));
        lock (gate)
        {
            (exclusiveFullscreen, coversScreen) = screen;
            if (session is null && ++idleTicks % TraceEveryTicks == 0)
                trace = TraceLine(foreground, foregroundError);
            else if (session is not null && ++playingTicks % TracePlayingEveryTicks == 0)
                trace = $"Jogando: {session.Game.ExeName} (pid {activePid}), FPS agora {FpsLastSecond(activePid):0}, eventos perdidos: {frames.LostEvents}";
            if (foreground is not null && ignored.Contains(foreground.ProcessName))
                foreground = null;
            // Jogo fora do primeiro plano (minimizado, Alt+Tab): buracos de quadros desse período são pausa, não travada.
            if (session is not null && foreground?.Pid != activePid)
            {
                session.Fps.NoteBackground();
                capture?.Fps.NoteBackground();
            }
            var ev = detector.Tick(time.GetUtcNow(), foreground, FpsLastSecond, IsAlive);
            switch (ev)
            {
                case GameEvent.Started started:
                    StartSession(started);
                    break;
                case GameEvent.Stopped:
                    endedCapture = FinishCapture();
                    endedSession = FinishSession();
                    break;
            }

            // O Windows entrega os quadros em lotes: meio segundo sem nada não quer dizer que o jogo parou.
            if (session is not null && perPid.TryGetValue(activePid, out var a) && a.Current > 0)
                lastActiveFrames = time.GetUtcNow();
            var active = session is not null && time.GetUtcNow() - lastActiveFrames < CurrentFpsTimeout;
            foreach (var (pid, p) in perPid.ToList())
            {
                if (p.Current + p.Older1 + p.Older2 + p.Older3 == 0 && pid != activePid)
                    perPid.Remove(pid);
                p.LastFps = (p.Current + p.Older1 + p.Older2 + p.Older3) / (4 * TickInterval.TotalSeconds);
                (p.Older3, p.Older2, p.Older1) = (p.Older2, p.Older1, p.Current);
                p.Current = 0;
            }
            live = Live = BuildLive(active);
        }
        if (trace is not null)
            Trace?.Invoke(trace);
        if (endedCapture is not null)
            Persist(endedCapture);
        if (endedSession is not null)
            Persist(endedSession);
        Updated?.Invoke(live);
    }

    private bool IsAlive(int pid)
    {
        try { return windows.IsAlive(pid); }
        catch (Exception) { return true; } // na dúvida, não encerra a partida; o fim vem pelos 10 s sem quadros
    }

    /// <summary>Linha para o log enquanto nenhum jogo é detectado: ajuda a entender por que um jogo não foi reconhecido.</summary>
    private string TraceLine(ForegroundApp? fg, string? error)
    {
        var top = perPid.Select(kv => (Pid: kv.Key, Fps: FpsLastSecond(kv.Key))).Where(x => x.Fps > 0)
            .OrderByDescending(x => x.Fps).Take(3).Select(x => $"{x.Pid} ({x.Fps:0} FPS)").ToList();
        var who = fg is null ? (error is null ? "nenhum" : $"erro ({error})") : $"{fg.ProcessName} (pid {fg.Pid}, {FpsLastSecond(fg.Pid):0} FPS)";
        return $"Sem jogo: primeiro plano: {who}; mais quadros: {(top.Count == 0 ? "nenhum quadro recebido" : string.Join(", ", top))}; eventos perdidos: {frames.LostEvents}";
    }

    private double FpsLastSecond(int pid) =>
        perPid.TryGetValue(pid, out var p) ? (p.Current + p.Older1 + p.Older2 + p.Older3) / (4 * TickInterval.TotalSeconds) : 0;

    private void StartSession(GameEvent.Started started)
    {
        var info = windows.Describe(started.Pid, started.ProcessName);
        if (settings().GameNames.TryGetValue(info.ExeName, out var name))
            info = info with { Name = name };
        var fps = new FpsAccumulator(SessionIgnoreFirst);
        // Os 15 s ignorados contam desde o primeiro quadro do jogo, não desde a detecção.
        if (perPid.TryGetValue(started.Pid, out var p))
            fps.AddPresent(p.StreakStart);
        activePid = started.Pid;
        recent.Clear();
        session = new Run(info, time.GetUtcNow(), fps);
    }

    private GameSessionRecord? FinishSession()
    {
        var run = session;
        session = null;
        activePid = 0;
        recent.Clear();
        if (run?.Fps.Summary(exact: true) is not { } fps || fps.Measured < (run.WasReset ? MinCapture : MinSession))
            return null;
        var (gpu, cpu) = hardware();
        return new GameSessionRecord(GameStore.NewId(run.StartedAt, run.Game.ExeName), run.Game, gpu, cpu,
            run.StartedAt, time.GetUtcNow(), fps,
            Enum.GetValues<Metric>().Where(m => run.Stats[m].Count > 0)
                .Select(m => new MetricRecord(m.ToString(), run.Stats[m].Min, run.Stats[m].Average, run.Stats[m].Max)).ToList(),
            run.Bottlenecks.Summary()) { RamHogs = run.RamHogs };
    }

    private CaptureRecord? FinishCapture()
    {
        var run = capture;
        capture = null;
        if (run?.Fps.Summary(exact: true) is not { } fps || fps.Measured < MinCapture)
            return null;
        var (gpu, cpu) = hardware();
        return new CaptureRecord(GameStore.NewId(run.StartedAt, run.Game.ExeName), run.Game, run.Note, gpu, cpu,
            run.StartedAt, time.GetUtcNow(), fps);
    }

    private LiveGameState BuildLive(bool framesNow = true)
    {
        if (session is null)
            return LiveGameState.Idle;
        var current = framesNow && recent.Count > 0 ? FpsAccumulator.CurrentFps(recent, recent[^1]) : null;
        return new LiveGameState(session.Game, current, current > 0 ? 1000 / current : null, session.Fps.Summary(),
            capture?.Fps.Summary(), capture is null ? null : time.GetUtcNow() - capture.StartedAt)
        {
            Pid = activePid,
            Warning = session.Bottlenecks.Current,
            FrameTimes = RecentFrameTimes(),
            ExclusiveFullscreen = exclusiveFullscreen,
            CoversScreen = coversScreen,
        };
    }

    private BottleneckSample Sample(SensorSnapshot s, double fps, bool? throttle, bool? powerLimited)
    {
        var vramUsed = SensorPicker.VramUsedMb(s);
        var vramTotal = SensorPicker.VramTotalMb(s);
        return new BottleneckSample(fps > 0 ? fps : null, SensorPicker.GpuLoad(s), SensorPicker.CpuMaxCoreLoad(s),
            vramUsed is { } u && vramTotal is > 0 and { } t ? u / t * 100 : null, SensorPicker.RamLoad(s),
            SensorPicker.GpuTemp(s), SensorPicker.CpuTemp(s),
            ThermalLimits.GpuLimit(null), ThermalLimits.CpuLimit(ThermalLimits.DetectCpuTjMax(s), null), SensorPicker.CpuLoad(s),
            SensorPicker.CpuBusiestCore(s), throttle, time.GetUtcNow(), powerLimited);
    }

    /// <summary>Tempos entre os últimos quadros (ms), do mais antigo para o mais novo.</summary>
    private List<double> RecentFrameTimes()
    {
        var from = Math.Max(1, recent.Count - FrameTimesShown);
        var list = new List<double>(Math.Max(0, recent.Count - from));
        for (var i = from; i < recent.Count; i++)
            list.Add(recent[i] - recent[i - 1]);
        return list;
    }

    /// <summary>Tela cheia exclusiva: a do DirectX, ou OpenGL/Vulkan ocupando a tela inteira sem passar pelo DXGI.</summary>
    private (bool Exclusive, bool Covers) ScreenNow(int pid)
    {
        if (pid == 0)
            return (false, false);
        try
        {
            return windows.Screen(pid) switch
            {
                ScreenMode.ExclusiveFullscreen => (true, true),
                // OpenGL/Vulkan sem DXGI ocupando a tela: só não é exclusiva se o Windows estiver montando a tela.
                ScreenMode.CoversScreen => (!frames.PresentsThroughDxgi(pid) && frames.ComposedByWindows(pid) != true, true),
                _ => (false, false),
            };
        }
        catch (Exception)
        {
            return (false, false);
        }
    }

    private void Persist(GameSessionRecord r)
    {
        try { store.Save(r); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace?.Invoke($"Não foi possível salvar a partida de {r.Game.Name}: {ex.Message}");
            return;
        }
        SessionSaved?.Invoke(r);
    }

    private void Persist(CaptureRecord r)
    {
        try { store.Save(r); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace?.Invoke($"Não foi possível salvar a gravação de {r.Game.Name}: {ex.Message}");
            return;
        }
        CaptureSaved?.Invoke(r);
    }

    /// <summary>Fecha o AfsBench no meio do jogo: a partida e a gravação em andamento são salvas.</summary>
    public void Dispose()
    {
        timer?.Dispose();
        frames.Present -= OnPresent;
        frames.Stopped -= OnStopped;
        frames.Dispose();
        CaptureRecord? c;
        GameSessionRecord? s;
        lock (gate)
        {
            c = FinishCapture();
            s = FinishSession();
        }
        if (c is not null)
            Persist(c);
        if (s is not null)
            Persist(s);
    }
}
