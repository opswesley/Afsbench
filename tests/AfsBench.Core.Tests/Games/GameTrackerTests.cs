using AfsBench.Core.Games;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using Microsoft.Extensions.Time.Testing;
using static AfsBench.Core.Tests.Testing.ThermalLimitsTests;

namespace AfsBench.Core.Tests.Games;

public sealed class GameTrackerTests : IDisposable
{
    private const int Pid = 4242;
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-tracker", Guid.NewGuid().ToString("N")));
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 11, 13, 20, 0, 0, TimeSpan.Zero));
    private readonly FakeFrames frames = new();
    private readonly FakeWindows windows = new();
    private AppSettings settings = new();
    private readonly GameStore store;
    private readonly GameTracker tracker;
    private readonly List<GameSessionRecord> sessions = [];
    private readonly List<CaptureRecord> captures = [];
    private double etw;

    public GameTrackerTests()
    {
        store = new GameStore(paths);
        tracker = new GameTracker(frames, windows, store, () => settings, () => ("RTX 5060", "Xeon"), time);
        tracker.SessionSaved += sessions.Add;
        tracker.CaptureSaved += captures.Add;
        Assert.Null(tracker.Start());
    }

    public void Dispose()
    {
        tracker.Dispose();
        if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true);
    }

    /// <summary>Joga por alguns segundos: quadros pelo "ETW" e o relógio andando de meio em meio segundo.</summary>
    private void Play(double seconds, double fps)
    {
        for (var step = 0; step < seconds * 2; step++)
        {
            var n = (int)Math.Round(fps / 2);
            for (var i = 0; i < n; i++)
                frames.Emit(Pid, etw += 500.0 / n);
            if (n == 0) etw += 500;
            time.Advance(TimeSpan.FromMilliseconds(500));
        }
    }

    [Fact]
    public void OwnWindow_BenchmarkOrStress_IsNotAGame()
    {
        using var own = new GameTracker(frames, windows, store, () => settings, () => (null, null), time) { OwnProcessId = Pid };
        Assert.Null(own.Start());
        Play(30, 60);
        Assert.Null(own.Live.Game);
        Assert.Equal("game", tracker.Live.Game?.ExeName);
    }

    [Fact]
    public void GameStartsAndSessionIsSavedWhenItEnds()
    {
        Play(80, 60);
        Assert.Equal("game", tracker.Live.Game?.ExeName);
        Play(13, 0);
        var s = Assert.Single(sessions);
        Assert.InRange(s.Fps.Measured.TotalSeconds, 63, 66);
        Assert.Equal(60, s.Fps.Average, 1);
        Assert.Equal("RTX 5060", s.Gpu);
        Assert.Single(store.LoadSessions());
        Assert.Null(tracker.Live.Game);
    }

    [Fact]
    public void ShortSession_IsDiscarded()
    {
        Play(40, 60);
        Play(13, 0);
        Assert.Empty(sessions);
    }

    [Fact]
    public void SensorsGoIntoTheSession()
    {
        Play(10, 60);
        tracker.OnSnapshot(Snap(R("g", "GPU", SensorKind.Temperature, "GPU Core", 70)));
        tracker.OnSnapshot(Snap(R("g", "GPU", SensorKind.Temperature, "GPU Core", 80)));
        Play(70, 60);
        Play(13, 0);
        var m = Assert.Single(Assert.Single(sessions).Metrics, x => x.Metric == "GpuTemp");
        Assert.Equal(70, m.Min);
        Assert.Equal(80, m.Max);
    }

    [Fact]
    public void RamAcima85_GuardaQuemUsavaMemoria_ERamTranquilaNaoGuardaNada()
    {
        tracker.MemoryHogs = _ => [new ProcessMemory("chrome", 3000, 12)];
        Play(10, 60);
        tracker.OnSnapshot(Snap(R("m", "Memória", SensorKind.Load, "Memory", 93)));
        Play(70, 60);
        Play(13, 0);
        var hogs = Assert.Single(sessions).RamHogs;
        Assert.Equal("chrome", Assert.Single(hogs!).Name);

        sessions.Clear();
        Play(10, 60);
        tracker.OnSnapshot(Snap(R("m", "Memória", SensorKind.Load, "Memory", 60)));
        Play(70, 60);
        Play(13, 0);
        Assert.Null(Assert.Single(sessions).RamHogs);
    }

    [Fact]
    public void ResetStats_NoGame_ReturnsFalse()
    {
        var updates = 0;
        tracker.Updated += _ => updates++;
        Assert.False(tracker.ResetStats());
        Assert.Equal(0, updates);
    }

    [Fact]
    public void ResetStats_ClearsTheMinimumLeftByAZeroFpsGap()
    {
        Play(20, 60);
        Play(4, 0); // o começo instável do jogo: buraco de quadros
        Play(20, 60);
        Assert.True(tracker.Live.Session!.Min < 30);
        var updates = 0;
        tracker.Updated += _ => updates++;

        Assert.True(tracker.ResetStats());

        Assert.Equal(1, updates); // as telas atualizam na hora
        Assert.Null(tracker.Live.Session); // sem dados novos ainda
        Play(40, 60);
        var s = tracker.Live.Session!;
        Assert.InRange(s.Min, 55, 65);
        Assert.InRange(s.Average, 55, 65);
        Assert.Equal("game", tracker.Live.Game?.ExeName);
    }

    [Fact]
    public void ResetStats_SavedSessionHasOnlyDataAfterTheLastReset()
    {
        Play(20, 60);
        Play(4, 0);
        Play(20, 60);
        Assert.True(tracker.ResetStats());
        tracker.OnSnapshot(Snap(R("g", "GPU", SensorKind.Temperature, "GPU Core", 99)));
        Assert.True(tracker.ResetStats()); // zerar de novo: vale o último
        tracker.OnSnapshot(Snap(R("g", "GPU", SensorKind.Temperature, "GPU Core", 60)));
        Play(80, 100);
        Play(13, 0);
        var s = Assert.Single(sessions);
        Assert.InRange(s.Fps.Min, 95, 105);
        Assert.InRange(s.Fps.Average, 95, 105);
        Assert.InRange(s.Fps.Measured.TotalSeconds, 60, 70);
        var temp = Assert.Single(s.Metrics, x => x.Metric == "GpuTemp");
        Assert.Equal(60, temp.Max);
        Assert.Single(store.LoadSessions());
    }

    [Fact]
    public void ResetStats_AfterAReset_ASessionWithTenSecondsOfNewDataIsStillSaved()
    {
        Play(90, 60);
        Assert.True(tracker.ResetStats());
        Play(35, 60); // 15 s ignorados + 20 s medidos
        Play(13, 0);
        Assert.Single(sessions); // sem o zerar valeria o mínimo de 60 s e a partida de 2 minutos seria perdida
    }

    [Fact]
    public void ResetStats_ResetThenTooLittleData_DoesNotSaveAnEmptySession()
    {
        Play(90, 60);
        Assert.True(tracker.ResetStats());
        Play(16, 60);
        Play(13, 0);
        Assert.Empty(sessions);
    }

    [Fact]
    public void ResetStats_RunningCaptureKeepsRecordingWithFreshNumbers()
    {
        Play(20, 60);
        Assert.Equal(CaptureResult.Started, tracker.ToggleCapture());
        Play(12, 30);
        Assert.True(tracker.ResetStats());
        Assert.NotNull(tracker.Live.CaptureElapsed); // a gravação continua
        Play(12, 60);
        Assert.InRange(tracker.Live.Capture!.Min, 55, 65);
        Assert.Equal(CaptureResult.Saved, tracker.ToggleCapture());
        var c = Assert.Single(captures);
        Assert.InRange(c.Fps.Average, 55, 65);
        Assert.InRange(c.Fps.Measured.TotalSeconds, 10, 13);
    }

    [Fact]
    public void ResetStats_DoesNotTouchSavedHistory()
    {
        Play(80, 60);
        Play(13, 0);
        Assert.Single(store.LoadSessions());
        Assert.False(tracker.ResetStats()); // sem jogo
        Assert.Single(store.LoadSessions());
        Play(10, 60);
        Assert.True(tracker.ResetStats());
        Assert.Single(store.LoadSessions());
    }

    [Fact]
    public void Capture_NoGame_ReturnsNoGame() => Assert.Equal(CaptureResult.NoGame, tracker.ToggleCapture());

    [Fact]
    public void Capture_TwiceQuickly_IsTooShortAndNotSaved()
    {
        Play(10, 60);
        Assert.Equal(CaptureResult.Started, tracker.ToggleCapture());
        Play(3, 60);
        Assert.Equal(CaptureResult.TooShort, tracker.ToggleCapture());
        Assert.Empty(captures);
        Assert.Empty(store.LoadCaptures());
        Assert.Null(tracker.Live.Capture);
    }

    [Fact]
    public void Capture_StartedAndStopped_SavesWithRememberedNote()
    {
        settings = new AppSettings { GameNotes = new Dictionary<string, string> { ["game"] = "meu preset ultra" } };
        Play(10, 60);
        tracker.ToggleCapture();
        Play(30, 60);
        Assert.Equal(CaptureResult.Saved, tracker.ToggleCapture());
        var c = Assert.Single(captures);
        Assert.Equal("meu preset ultra", c.Note);
        Assert.Equal(60, c.Fps.Average, 1);
        Assert.InRange(c.Fps.Measured.TotalSeconds, 29, 31);
        Assert.Equal(1920, c.Game.Width);
    }

    [Fact]
    public void GameClosesDuringCapture_SavesBoth()
    {
        Play(70, 60);
        tracker.ToggleCapture();
        Play(20, 60);
        windows.Dead.Add(Pid);
        Play(1, 0);
        Assert.Single(captures);
        Assert.Single(sessions);
    }

    [Fact]
    public void RenamedGame_UsesNameFromSettings()
    {
        settings = new AppSettings { GameNames = new Dictionary<string, string> { ["game"] = "Meu Jogo" } };
        Play(10, 60);
        Assert.Equal("Meu Jogo", tracker.Live.Game?.Name);
    }

    [Fact]
    public void LiveState_ShowsCaptureWhileRecording()
    {
        Play(10, 60);
        Assert.Equal(60, tracker.Live.CurrentFps!.Value, 2);
        tracker.ToggleCapture();
        Play(12, 60);
        Assert.NotNull(tracker.Live.Capture);
        Assert.Equal(12, tracker.Live.CaptureElapsed!.Value.TotalSeconds, 1);
        tracker.ToggleCapture();
        Assert.Null(tracker.Live.Capture);
        Assert.Null(tracker.Live.CaptureElapsed);
    }

    [Fact]
    public void Trace_WhileNoGame_ReportsForegroundAndBusiestProcesses()
    {
        var lines = new List<string>();
        tracker.Trace += lines.Add;
        windows.Dead.Add(Pid); // nada em primeiro plano
        for (var i = 0; i < 10; i++)
        {
            for (var f = 0; f < 72; f++) frames.Emit(777, etw += 500.0 / 72);
            time.Advance(TimeSpan.FromMilliseconds(500));
        }
        var line = Assert.Single(lines);
        Assert.Contains("primeiro plano: nenhum", line);
        Assert.Contains("777 (144 FPS)", line);
    }

    [Fact]
    public void ClosingAfsBenchMidGame_SavesSessionAndCapture()
    {
        Play(70, 60);
        tracker.ToggleCapture();
        Play(20, 60);
        tracker.Dispose();
        Assert.Single(sessions);
        Assert.Single(captures);
    }

    [Fact]
    public void Trace_WhilePlaying_EveryMinuteWithLostEvents()
    {
        var lines = new List<string>();
        tracker.Trace += lines.Add;
        frames.Lost = 12;
        Play(70, 60);
        var line = Assert.Single(lines, l => l.StartsWith("Jogando", StringComparison.Ordinal));
        Assert.Contains("eventos perdidos: 12", line);
        Assert.Contains("FPS agora 60", line);
    }

    [Fact]
    public void CurrentFps_StaysWhenFramesArriveInBursts()
    {
        // O Windows entrega os eventos em lotes (mais ou menos 1 por segundo): meio segundo com 60 quadros, meio sem nada.
        Play(10, 60);
        var seen = new List<double?>();
        for (var step = 0; step < 20; step++)
        {
            if (step % 2 == 0)
                for (var i = 0; i < 60; i++) frames.Emit(Pid, etw += 1000.0 / 60);
            time.Advance(TimeSpan.FromMilliseconds(500));
            seen.Add(tracker.Live.CurrentFps);
        }
        Assert.All(seen, f => Assert.Equal(60, f!.Value, 2));
    }

    [Fact]
    public void CurrentFps_GoesAwayAfterTwoSecondsWithoutFrames()
    {
        Play(10, 60);
        Play(2.5, 0);
        Assert.Null(tracker.Live.CurrentFps);
    }

    private void PlayWithSensors(double seconds, double fps, params SensorReading[] readings)
    {
        for (var s = 0; s < seconds; s++)
        {
            tracker.OnSnapshot(Snap(readings));
            Play(1, fps);
        }
    }

    [Fact]
    public void GpuMaxed_ShowsWarning_AndGoesToSummary()
    {
        Play(6, 60);
        PlayWithSensors(70, 60, R("g", "GPU", SensorKind.Load, "GPU Core", 98));
        Assert.Equal("LIMITADO PELA GPU", tracker.Live.Warning?.Title);
        Play(13, 0);
        Assert.Contains(Assert.Single(sessions).Bottlenecks!, l => l.StartsWith("Limitado pela GPU", StringComparison.Ordinal));
    }

    [Fact]
    public void BottleneckFps_IsRight_EvenWhenSensorsArriveMidTick()
    {
        // Leitura de sensores chegando no meio do intervalo de 500 ms: antes o FPS saía 25% abaixo (60 virava 48).
        Play(6, 60);
        for (var s = 0; s < 20; s++)
        {
            for (var i = 0; i < 30; i++) frames.Emit(Pid, etw += 1000.0 / 60);
            time.Advance(TimeSpan.FromMilliseconds(500));
            for (var i = 0; i < 15; i++) frames.Emit(Pid, etw += 1000.0 / 60);
            time.Advance(TimeSpan.FromMilliseconds(250));
            tracker.OnSnapshot(Snap(R("g", "GPU", SensorKind.Load, "GPU Core", 40)));
            for (var i = 0; i < 15; i++) frames.Emit(Pid, etw += 1000.0 / 60);
            time.Advance(TimeSpan.FromMilliseconds(250));
        }
        Assert.Equal("FPS TRAVADO EM 60", tracker.Live.Warning?.Title);
    }

    [Fact]
    public void SaveFailure_DoesNotCrash_AndIsReported()
    {
        var lines = new List<string>();
        tracker.Trace += lines.Add;
        // Um arquivo no lugar da pasta "jogos" faz toda gravação falhar.
        Directory.CreateDirectory(paths.Root);
        File.WriteAllText(Path.Combine(paths.Root, "jogos"), "bloqueado");
        Play(80, 60);
        Play(13, 0);
        Assert.Contains(lines, l => l.StartsWith("Não foi possível salvar", StringComparison.Ordinal));
        Play(10, 60);
        Assert.Equal("game", tracker.Live.Game?.ExeName);
    }

    [Fact]
    public void IgnoredProcess_NeverStarts()
    {
        tracker.SetIgnored(["GAME"]);
        Play(20, 60);
        Assert.Null(tracker.Live.Game);
    }

    [Fact]
    public void IgnoreCurrentGame_StopsWithoutSaving()
    {
        Play(80, 60);
        Assert.Equal("game", tracker.IgnoreCurrentGame());
        Assert.Null(tracker.Live.Game);
        Play(20, 60);
        Assert.Null(tracker.Live.Game);
        Assert.Empty(sessions);
    }

    [Fact]
    public void LiveState_HasRecentFrameTimes()
    {
        Play(10, 60);
        var ft = tracker.Live.FrameTimes;
        Assert.InRange(ft.Count, 60, 120);
        Assert.All(ft, t => Assert.Equal(16.7, t, 0.5));
    }

    [Fact]
    public void ExclusiveFullscreen_IsFlagged()
    {
        windows.Mode = ScreenMode.ExclusiveFullscreen;
        Play(10, 60);
        Assert.True(tracker.Live.ExclusiveFullscreen);
    }

    [Fact]
    public void OpenGlCoveringTheScreen_IsFlagged()
    {
        windows.Mode = ScreenMode.CoversScreen;
        frames.Dxgi = false;
        Play(10, 60);
        Assert.True(tracker.Live.ExclusiveFullscreen);
    }

    [Fact]
    public void VulkanBorderless_ComposedByWindows_NotFlagged()
    {
        windows.Mode = ScreenMode.CoversScreen;
        frames.Dxgi = false;
        frames.Composed = true;
        Play(10, 60);
        Assert.False(tracker.Live.ExclusiveFullscreen);
    }

    [Fact]
    public void DirectXCoveringTheScreen_IsBorderless_NotFlagged()
    {
        windows.Mode = ScreenMode.CoversScreen;
        Play(10, 60);
        Assert.False(tracker.Live.ExclusiveFullscreen);
    }

    [Fact]
    public void ForegroundThatThrows_DoesNotStopTheTracker()
    {
        windows.Throw = true;
        Play(3, 60);
        windows.Throw = false;
        Play(10, 60);
        Assert.Equal("game", tracker.Live.Game?.ExeName);
    }

    // A captura de FPS caiu e não voltou: o rastreador avisa (a tela de Jogos mostra), em vez de ficar sem FPS calado.
    [Fact]
    public void FrameSourceStops_TrackerTellsTheScreen()
    {
        string? reason = null;
        tracker.FramesStopped += r => reason = r;
        frames.Fail("a captura do Windows foi fechada");
        Assert.Equal("a captura do Windows foi fechada", reason);
    }

    private sealed class FakeFrames : IFrameSource
    {
        public event Action<int, double>? Present;
        public long Lost { get; set; }
        public long LostEvents => Lost;
        public bool Dxgi { get; set; } = true;
        public bool PresentsThroughDxgi(int pid) => Dxgi;
        public bool? Composed { get; set; }
        public bool? ComposedByWindows(int pid) => Composed;
        public string? Start() => null;
        public void Emit(int pid, double t) => Present?.Invoke(pid, t);
        public event Action<string>? Stopped;
        public void Fail(string reason) => Stopped?.Invoke(reason);
        public void Dispose() { }
    }

    private sealed class FakeWindows : IGameWindowInfo
    {
        public HashSet<int> Dead { get; } = [];
        public bool Throw { get; set; }
        public ScreenMode Mode { get; set; }
        public ScreenMode Screen(int pid) => Mode;
        public ForegroundApp? Foreground() => Throw ? throw new InvalidOperationException("sem acesso")
            : Dead.Contains(Pid) ? null : new ForegroundApp(Pid, "game");
        public bool IsAlive(int pid) => !Dead.Contains(pid);
        public GameInfo Describe(int pid, string processName) => new(processName, "Game Pro", 1920, 1080, 144);
    }
}
