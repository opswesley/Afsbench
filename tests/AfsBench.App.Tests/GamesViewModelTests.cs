using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

public sealed class GamesViewModelTests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-gamesvm", Guid.NewGuid().ToString("N")));
    private readonly GameStore store;
    private readonly SettingsStore settings;

    public GamesViewModelTests()
    {
        store = new GameStore(paths);
        settings = new SettingsStore(paths);
    }

    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    private static readonly GameInfo Cyberpunk = new("Cyberpunk2077", "Cyberpunk 2077", 1920, 1080, 144);
    private static readonly FpsSummary Fps = new(97, 131.4, 168, 88, 70, TimeSpan.FromSeconds(42));
    private static readonly DateTimeOffset T0 = new(2026, 11, 13, 21, 0, 0, TimeSpan.FromHours(-3));

    internal GameTracker NewTracker(string? frameError = null) =>
        new(new Frames(frameError), new NoWindows(), store, settings.Load, () => (null, null), new FakeTimeProvider());

    private GamesViewModel Vm(string? frameError = null)
    {
        var vm = new GamesViewModel(NewTracker(frameError), store, settings, a => a());
        vm.Start();
        return vm;
    }

    [Fact]
    public void FrameSourceFails_ShowsUnavailableReason()
    {
        var vm = Vm("Acesso negado");
        Assert.Equal("Medição de FPS indisponível: Acesso negado", vm.Status);
    }

    [Fact]
    public void Idle_SaysNoGame() => Assert.Equal("Nenhum jogo detectado", Vm().Status);

    [Fact]
    public void CaptureSaved_AddsRowOnTop()
    {
        var vm = Vm();
        vm.OnCaptureSaved(new CaptureRecord("a", Cyberpunk, null, "RTX 5060", "Xeon", T0, T0.AddSeconds(42), Fps));
        vm.OnCaptureSaved(new CaptureRecord("b", Cyberpunk, "ultra", "RTX 5060", "Xeon", T0.AddHours(1), T0.AddHours(1).AddSeconds(42), Fps));
        var row = vm.Captures[0];
        Assert.Equal("b", row.Id);
        Assert.Equal("1920×1080", row.Resolution);
        Assert.Equal("97", row.Min);
        Assert.Equal("131", row.Average);
        Assert.Equal("168", row.Max);
        Assert.Equal("88", row.Low);
    }

    [Fact]
    public void ToggleWithoutGame_ShowsHint()
    {
        var vm = Vm();
        vm.ToggleCaptureCommand.Execute(null);
        Assert.Equal("Abra um jogo para gravar", vm.Hint);
    }

    [Fact]
    public void EditNote_PersistsAndRemembersForTheGame()
    {
        store.Save(new CaptureRecord("a", Cyberpunk, null, null, null, T0, T0.AddSeconds(42), Fps));
        var vm = Vm();
        vm.Captures[0].Note = "meu preset ultra";
        Assert.Equal("meu preset ultra", store.LoadCaptures()[0].Note);
        Assert.Equal("meu preset ultra", settings.Load().GameNotes["Cyberpunk2077"]);
    }

    [Fact]
    public void Live_RecordingShowsTimer()
    {
        var vm = Vm();
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, Fps, TimeSpan.FromSeconds(42)));
        Assert.Equal("Gravando 00:42", vm.Status);
        Assert.Equal("142", vm.CurrentFps);
        Assert.Equal("MÍN 97 · MÉD 131 · MÁX 168 · 1% LOW 88", vm.SessionLine);
    }

    [Fact]
    public void ExclusiveFullscreen_ShowsWarning_AndGoesAway()
    {
        var vm = Vm();
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null) { ExclusiveFullscreen = true });
        Assert.StartsWith("O jogo está em tela cheia exclusiva", vm.FullscreenWarning);
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        Assert.Null(vm.FullscreenWarning);
    }

    [Fact]
    public void Bottleneck_ShownLive()
    {
        var vm = Vm();
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null)
        {
            Warning = new BottleneckVerdict(Bottleneck.Gpu, "LIMITADO PELA GPU", "A PLACA ESTÁ NO MÁXIMO"),
        });
        Assert.Equal("Gargalo agora: LIMITADO PELA GPU · A PLACA ESTÁ NO MÁXIMO", vm.BottleneckLine);
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        Assert.Null(vm.BottleneckLine);
    }

    [Fact]
    public void SessionRow_ShowsConclusions()
    {
        store.Save(new GameSessionRecord("s", Cyberpunk, null, null, T0, T0.AddMinutes(30), Fps, [],
            ["Limitado pela GPU em 72% do tempo", "Monitor em 60 Hz, aceita 75 Hz: dá para subir nas configurações de vídeo do Windows"]));
        var vm = Vm();
        Assert.Equal("Limitado pela GPU em 72% do tempo · Monitor em 60 Hz, aceita 75 Hz: dá para subir nas configurações de vídeo do Windows",
            vm.Sessions[0].Bottlenecks);
    }

    [Fact]
    public void Live_PlayingShowsGameAndResolution()
    {
        var vm = Vm();
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        Assert.Equal("Jogando: Cyberpunk 2077, 1920×1080, 144 Hz", vm.Status);
    }

    [Fact]
    public void ToggleOverlay_SavesAndNotifies()
    {
        var changed = 0;
        var vm = new GamesViewModel(NewTracker(), store, settings, a => a(), () => changed++);
        vm.OverlayEnabled = true;
        Assert.True(settings.Load().Overlay.Enabled);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void OverlayKey_TogglesTheOverlay()
    {
        var vm = Vm();
        Assert.Equal("Scroll Lock", vm.OverlayKeyName);
        var before = vm.OverlayEnabled;
        vm.OnKey(AppSettings.DefaultOverlayKey);
        Assert.Equal(!before, settings.Load().Overlay.Enabled);
        vm.OnKey(0x41); // outra tecla: nada muda
        Assert.Equal(!before, settings.Load().Overlay.Enabled);
    }

    [Fact]
    public void RefreshKeys_LeOsNomesSalvosPeloPainel()
    {
        var vm = Vm();
        settings.Save(settings.Load() with { OverlayKey = 0x24 });
        vm.RefreshKeys();
        Assert.Equal("Home", vm.OverlayKeyName);
        Assert.Equal("Insert", vm.KeyName);
        // A tecla nova já vale para o overlay.
        var before = vm.OverlayEnabled;
        vm.OnKey(0x24);
        Assert.Equal(!before, vm.OverlayEnabled);
    }

    [Fact]
    public void Settings_SameKeyForBoth_IsFixed()
    {
        var s = new AppSettings { CaptureKey = 0x91, OverlayKey = 0x91 }.Normalize();
        Assert.NotEqual(s.CaptureKey, s.OverlayKey);
        Assert.Equal(0x2D, new AppSettings { CaptureKey = KeyNames.Escape }.Normalize().CaptureKey);
    }

    [Fact]
    public void Favorite_PersistsAndFilters()
    {
        settings.Save(new AppSettings { Overlay = new OverlaySettings { Favorites = [] } });
        var vm = Vm();
        vm.ToggleFavoriteCommand.Execute(vm.Styles.Single(s => s.Id == "grande"));
        Assert.Equal(["grande"], settings.Load().Overlay.Favorites);
        vm.OnlyFavorites = true;
        Assert.Equal(["grande"], vm.VisibleStyles.Select(s => s.Id));
    }

    [Fact]
    public void SelectStyle_Saves()
    {
        var vm = Vm();
        vm.SelectStyleCommand.Execute(vm.Styles.Single(s => s.Id == "medio"));
        Assert.Equal("medio", settings.Load().Overlay.Style);
        Assert.True(vm.Styles.Single(s => s.Id == "medio").IsSelected);
    }

    [Fact]
    public void Scale_IsClamped()
    {
        var vm = Vm();
        vm.OverlayScale = 3;
        Assert.Equal(2, settings.Load().Overlay.Scale);
    }

    [Fact]
    public void Accent_And_Corner_Save()
    {
        var vm = Vm();
        vm.SetAccentCommand.Execute("#2CF58E");
        vm.SetCornerCommand.Execute(OverlayCorner.BaseCentro);
        Assert.Equal("#2CF58E", settings.Load().Overlay.Accent);
        Assert.Equal(OverlayCorner.BaseCentro, settings.Load().Overlay.Corner);
    }

    [Fact]
    public void SavedNotice_OnlyAfterARealCapture_AndGoesAway()
    {
        var now = T0;
        var vm = new GamesViewModel(NewTracker(), store, settings, a => a()) { Now = () => now };
        vm.Start();
        Assert.False(vm.CaptureJustSaved);
        vm.OnCaptureSaved(new CaptureRecord("a", Cyberpunk, null, null, null, T0, T0.AddSeconds(42), Fps));
        Assert.True(vm.CaptureJustSaved);
        now = T0 + GamesViewModel.SavedNoticeFor + TimeSpan.FromSeconds(1);
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        Assert.False(vm.CaptureJustSaved);
    }

    [Fact]
    public void SavedNotice_GoesAwayWhenANewCaptureStarts()
    {
        var vm = Vm();
        vm.OnCaptureSaved(new CaptureRecord("a", Cyberpunk, null, null, null, T0, T0.AddSeconds(42), Fps));
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, Fps, TimeSpan.FromSeconds(3)));
        Assert.False(vm.CaptureJustSaved);
    }

    [Fact]
    public void ManualFanSlider_OnlyEnabledInManualMode()
    {
        var vm = Vm();
        vm.Fans = FanMode.Automatico;
        Assert.False(vm.ManualFanEnabled);
        vm.Fans = FanMode.Manual;
        Assert.True(vm.ManualFanEnabled);
        vm.Fans = FanMode.Desligado;
        Assert.False(vm.ManualFanEnabled);
    }

    [Fact]
    public void Gallery_StartsClosed_AndToggles()
    {
        var vm = Vm();
        Assert.False(vm.GalleryOpen);
        vm.ToggleGalleryCommand.Execute(null);
        Assert.True(vm.GalleryOpen);
        vm.ToggleGalleryCommand.Execute(null);
        Assert.False(vm.GalleryOpen);
    }

    [Fact]
    public void BottleneckMoments_ListsClosedAndOpenMoments()
    {
        var now = T0;
        var vm = new GamesViewModel(NewTracker(), store, settings, a => a()) { Now = () => now };
        vm.Start();
        var cpu = new BottleneckVerdict(Bottleneck.Cpu, "CPU", "x");
        vm.Apply(new LiveGameState(Cyberpunk, 100, 7, Fps, null, null));
        Assert.Null(vm.BottleneckMoments);
        now = T0.AddSeconds(10);
        vm.Apply(new LiveGameState(Cyberpunk, 100, 7, Fps, null, null) { Warning = cpu });
        Assert.Equal("Nesta partida: processador segurou de 00:10 até agora", vm.BottleneckMoments);
        now = T0.AddSeconds(70);
        vm.Apply(new LiveGameState(Cyberpunk, 100, 7, Fps, null, null));
        Assert.Equal("Nesta partida: processador segurou de 00:10 a 01:10", vm.BottleneckMoments);
    }

    [Fact]
    public void LastSessionLine_SummarizesTheNewestSession()
    {
        var vm = Vm();
        Assert.Null(vm.LastSessionLine);
        store.Save(new GameSessionRecord("s1", Cyberpunk, "RTX 5060", "Xeon", T0, T0.AddMinutes(34), Fps, [], ["Processador limitando em 50% do tempo"]));
        var vm2 = Vm();
        Assert.StartsWith("Última partida: Cyberpunk 2077, 34 min, média 131 fps, 1% baixo 88", vm2.LastSessionLine);
    }

    /// <summary>Tracker com um jogo de verdade detectado (quadros pelo "ETW" e relógio de mentira).</summary>
    private (GamesViewModel Vm, GameTracker Tracker, FakeTimeProvider Time, FakeNow Clock) VmWithGame()
    {
        var time = new FakeTimeProvider(T0);
        var frames = new LiveFrames();
        var tracker = new GameTracker(frames, new FocusedWindows(), store, settings.Load, () => (null, null), time);
        var clock = new FakeNow(T0);
        var vm = new GamesViewModel(tracker, store, settings, a => a()) { Now = clock.Get };
        vm.Start();
        double t = 0;
        for (var step = 0; step < 60; step++) // 30 s a 60 FPS
        {
            for (var i = 0; i < 30; i++)
                frames.Emit(LiveFrames.Pid, t += 500.0 / 30);
            time.Advance(TimeSpan.FromMilliseconds(500));
        }
        Assert.NotNull(tracker.Live.Game);
        return (vm, tracker, time, clock);
    }

    [Fact]
    public void FecharNoMeioDaMedicaoDoOverlay_VoltaAChaveComoEstava()
    {
        var (vm, _, _, _) = VmWithGame();
        vm.OverlayEnabled = false;
        vm.MeasureCostCommand.Execute(null);
        Assert.True(vm.OverlayEnabled);
        vm.StopCostMeasurement();
        Assert.False(vm.OverlayEnabled);
        Assert.False(settings.Load().Overlay.Enabled);
        Assert.False(vm.IsMeasuringCost);
    }

    [Fact]
    public void JogoSemCapa_NaoProcuraACadaLeitura()
    {
        var agora = T0;
        var vm = NowVm(this, () => agora);
        var procuras = 0;
        vm.FindArt = _ => { procuras++; return null; };
        vm.Start();
        for (var i = 0; i < 40; i++)
        {
            agora = T0.AddSeconds(i * 0.5); // 20 s de leituras
            vm.Apply(new LiveGameState(Cyberpunk, 60, 16, Fps, null, null));
        }
        Assert.Equal(2, procuras);
    }

    [Fact]
    public void ApagarPartidas_TiraTambemDaComparacaoEDaIa()
    {
        SavePortHistory();
        var vm = Vm();
        var lista = (List<GameSessionRecord>)typeof(GamesViewModel)
            .GetField("records", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(vm)!;
        Assert.NotEmpty(lista);
        vm.AskClearSessionsCommand.Execute(null);
        vm.ConfirmClearCommand.Execute(null);
        Assert.Empty(lista);
    }

    private sealed class FakeNow(DateTimeOffset start)
    {
        private DateTimeOffset now = start;
        public DateTimeOffset Get() => now;
        public void Advance(TimeSpan by) => now += by;
    }

    [Fact]
    public void ResetKey_ResetsTheTrackerAndShowsTheMessage()
    {
        var (vm, tracker, _, _) = VmWithGame();
        Assert.NotNull(tracker.Live.Session);
        vm.OnKey(AppSettings.DefaultResetStatsKey);
        Assert.Equal("Mínima, média e máxima zeradas", vm.Hint);
        Assert.Null(tracker.Live.Session); // os números recomeçaram do zero
        Assert.Equal("-", vm.SessionMin);
        Assert.Equal("-", vm.SessionAvg);
        Assert.Equal("-", vm.SessionMax);
    }

    [Fact]
    public void ResetButton_DoesTheSameAsTheKey()
    {
        var (vm, tracker, _, _) = VmWithGame();
        vm.ResetStatsCommand.Execute(null);
        Assert.Equal("Mínima, média e máxima zeradas", vm.Hint);
        Assert.Null(tracker.Live.Session);
    }

    [Fact]
    public void ResetMessage_GoesAwayAfterAFewSeconds()
    {
        var (vm, tracker, _, clock) = VmWithGame();
        vm.ResetStatsCommand.Execute(null);
        clock.Advance(TimeSpan.FromSeconds(2));
        vm.Apply(tracker.Live);
        Assert.Equal(GamesViewModel.ResetDoneText, vm.Hint);
        clock.Advance(TimeSpan.FromSeconds(3));
        vm.Apply(tracker.Live);
        Assert.Null(vm.Hint);
    }

    [Fact]
    public void ResetWithoutGame_SaysThereIsNoGame()
    {
        var vm = Vm();
        vm.ResetStatsCommand.Execute(null);
        Assert.Equal("Abra um jogo para gravar", vm.Hint);
        vm.OnKey(AppSettings.DefaultResetStatsKey);
        Assert.Equal("Abra um jogo para gravar", vm.Hint);
    }

    [Fact]
    public void ResetTip_NamesTheCurrentKey_AndFollowsSettings()
    {
        var vm = Vm();
        Assert.Equal("Zera só os números desta partida (não apaga o histórico). Atalho: Delete", vm.ResetStatsTip);
        settings.Save(settings.Load() with { ResetStatsKey = 0x24 });
        vm.RefreshKeys();
        Assert.EndsWith("Atalho: Home", vm.ResetStatsTip);
        var (vm2, tracker, _, _) = VmWithGame();
        vm2.OnKey(0x2E); // a antiga não faz mais nada
        Assert.NotNull(tracker.Live.Session);
    }

    private sealed class LiveFrames : IFrameSource
    {
        public const int Pid = 777;
        public event Action<int, double>? Present;
        public string? Start() => null;
        public void Emit(int pid, double t) => Present?.Invoke(pid, t);
        public void Dispose() { }
    }

    private sealed class FocusedWindows : IGameWindowInfo
    {
        public ForegroundApp? Foreground() => new(LiveFrames.Pid, "game");
        public bool IsAlive(int pid) => true;
        public GameInfo Describe(int pid, string processName) => new(processName, "Game", 1920, 1080, 144);
    }

    [Fact]
    public void NoGameHint_GoesAwayWhenAGameAppears()
    {
        var vm = Vm();
        vm.ToggleCaptureCommand.Execute(null);
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        Assert.Null(vm.Hint);
    }

    [Fact]
    public void DeleteCapture_RemovesRowAndFile()
    {
        store.Save(new CaptureRecord("a", Cyberpunk, null, null, null, T0, T0.AddSeconds(42), Fps));
        var vm = Vm();
        vm.DeleteCaptureCommand.Execute(vm.Captures[0]);
        Assert.Empty(vm.Captures);
        Assert.Empty(store.LoadCaptures());
    }

    [Fact]
    public void MeasureCost_TogglesOverlayEachRound_AndRestoresIt()
    {
        var now = T0;
        var vm = new GamesViewModel(NewTracker(), store, settings, a => a())
        {
            Now = () => now, CostRound = TimeSpan.FromSeconds(10), CostSettle = TimeSpan.FromSeconds(1),
        };
        vm.Start();
        vm.OverlayEnabled = false;
        LiveGameState Live(double fps) => new(Cyberpunk, fps, 1000 / fps, Fps, null, null);
        vm.Apply(Live(100));
        vm.MeasureCostCommand.Execute(null);
        Assert.True(vm.IsMeasuringCost);
        Assert.True(vm.OverlayEnabled); // rodada 1: ligado
        var seen = new List<bool>();
        for (var s = 0; s < 45 && vm.IsMeasuringCost; s++)
        {
            now = T0.AddSeconds(s);
            vm.Apply(Live(vm.OverlayEnabled ? 97 : 100));
            seen.Add(vm.OverlayEnabled);
        }
        Assert.False(vm.IsMeasuringCost);
        Assert.Contains(false, seen);
        Assert.False(vm.OverlayEnabled); // voltou como estava antes
        Assert.Contains("custa cerca de 3 FPS", vm.CostText);
    }

    // O item "Relatório de jogos" do dock usa o relatório que a tela de jogos já tinha; sem escolha, são todos os jogos.
    [Fact]
    public async Task Shell_RelatorioDeJogos_TodosOsJogos_EFechaOMenu()
    {
        string? exe = "x";
        var vm = new GamesViewModel(NewTracker(), store, settings, a => a()) { MakeGamesReport = e => { exe = e; return "j.html"; } };
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(paths), Microsoft.Extensions.Logging.Abstractions.NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => true, hw, new SensorsViewModel(a => a()), games: vm) { ReportMenuOpen = true };
        Assert.True(shell.GamesReportCommand.CanExecute(null));
        await shell.GamesReportCommand.ExecuteAsync(null);
        Assert.Null(exe);
        Assert.False(shell.ReportMenuOpen);
        Assert.Equal("Relatório salvo (Todos os jogos) em Documentos > AfsBench > Relatórios. Abri a pasta e o relatório.", shell.ReportText);
    }

    // ---- Agora com quadros ----

    // A linha do FPS fica na escala do modelo (150 a 400) enquanto o jogo cabe nela; fora dela, usa a faixa do jogo.
    [Fact]
    public void FpsScale_FixaOuAFaixaDoJogo()
    {
        Assert.Equal((150.0, 400.0), GamesViewModel.FpsScale([]));
        Assert.Equal((150.0, 400.0), GamesViewModel.FpsScale([null, null]));
        Assert.Equal((150.0, 400.0), GamesViewModel.FpsScale([287, 163, 412 - 20, null]));
        // Jogo travado em 60: a linha fica no meio de uma faixa perto de 60, não colada no chão.
        Assert.Equal((50.0, 70.0), GamesViewModel.FpsScale([60, 60, 59.5]));
        // Passa de 400: a escala abre até o jogo, com folga.
        var (min, max) = GamesViewModel.FpsScale([420, 500, 380]);
        Assert.True(min <= 380 && max >= 500, $"{min}..{max}");
        Assert.True(min >= 300 && max <= 600, $"{min}..{max}");
    }

    private static GamesViewModel NowVm(GamesViewModelTests t, Func<DateTimeOffset> now) =>
        new(t.NewTracker(), t.store, t.settings, a => a()) { Now = now };

    // O quadro do FPS guarda o último minuto: um ponto por segundo (o rastreador avisa de meio em meio segundo).
    [Fact]
    public void FpsSpark_UmPontoPorSegundo_EEscalaSegueOJogo()
    {
        var now = T0;
        var vm = NowVm(this, () => now);
        vm.Start();
        var anel = vm.FpsSpark;
        for (var i = 0; i < 200; i++)
        {
            now = T0.AddSeconds(i * 0.5);
            vm.Apply(new LiveGameState(Cyberpunk, 60 + (i % 2), 16, Fps, null, null));
        }
        Assert.Same(anel, vm.FpsSpark);
        Assert.Equal(60, vm.FpsSpark.Count);
        Assert.Equal((50.0, 70.0), (vm.FpsSparkMin, vm.FpsSparkMax));

        // Sem jogo a linha corta (sem leitura não vira 0).
        now = now.AddSeconds(1);
        vm.Apply(LiveGameState.Idle);
        Assert.Null(vm.FpsSpark.Last);
    }

    // A faixa de cima: nome, processo e resolução, e há quanto tempo está jogando (ou gravando).
    [Fact]
    public void Faixa_NomeTempoEGravacao()
    {
        var now = T0;
        var vm = NowVm(this, () => now);
        vm.Start();
        Assert.False(vm.HasGame);
        Assert.Equal("Nenhum jogo aberto", vm.GameName);
        Assert.Equal("Nenhum jogo detectado", vm.GameDetail);
        Assert.Null(vm.PlayingText);

        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        now = T0.AddMinutes(34).AddSeconds(12);
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        Assert.True(vm.HasGame);
        Assert.Equal("Cyberpunk 2077", vm.GameName);
        Assert.Equal("Cyberpunk2077, 1920×1080, 144 Hz", vm.GameDetail);
        Assert.Equal("jogando há 34:12", vm.PlayingText);
        Assert.Equal("Gravar", vm.RecordButtonText);

        now = T0.AddHours(1).AddMinutes(2).AddSeconds(3);
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, Fps, TimeSpan.FromSeconds(42)));
        Assert.Equal("gravando 00:42", vm.PlayingText);
        Assert.Equal("Parar gravação", vm.RecordButtonText);
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        Assert.Equal("jogando há 1:02:03", vm.PlayingText);

        // Outro jogo: o tempo recomeça.
        vm.Apply(new LiveGameState(Cyberpunk with { ExeName = "cs2", Name = "Counter-Strike 2" }, 300, 3, Fps, null, null));
        Assert.Equal("jogando há 00:00", vm.PlayingText);
        vm.Apply(LiveGameState.Idle);
        Assert.Null(vm.PlayingText);
        Assert.Equal("Nenhum jogo aberto", vm.GameName);
    }

    // O título do aviso de gargalo é uma frase simples (o do overlay vem em caixa alta).
    [Fact]
    public void Gargalo_TituloEmFraseSimples()
    {
        var vm = Vm();
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null)
        {
            Warning = new BottleneckVerdict(Bottleneck.Cpu, "LIMITADO PELA CPU", "NÚCLEO 3 NO MÁXIMO"),
        });
        Assert.Equal("O processador está segurando o FPS", vm.BottleneckTitle);
        Assert.NotNull(vm.BottleneckAdvice);
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        Assert.Null(vm.BottleneckTitle);
        Assert.All(Enum.GetValues<Bottleneck>(), k => Assert.False(string.IsNullOrWhiteSpace(GamesViewModel.BottleneckHeadline(k))));
    }

    // Os quadros das peças: thread mais usada, uso da placa e as duas temperaturas, dos sensores.
    [Fact]
    public void Sensores_ThreadPlacaETemperaturas()
    {
        var vm = Vm();
        Assert.Null(vm.ThreadValue);
        Assert.Null(vm.GpuLoadValue);
        static SensorReading R(string type, SensorKind kind, string name, double? v) => new(name, type, type, type, kind, name, v, "");
        vm.OnSensors(new SensorSnapshot(T0,
        [
            R("CPU", SensorKind.Load, "CPU Core #1", 40), R("CPU", SensorKind.Load, "CPU Core #3", 95.6),
            R("CPU", SensorKind.Temperature, "CPU Package", 71.2), R("GPU", SensorKind.Load, "GPU Core", 62.4),
            R("GPU", SensorKind.Temperature, "GPU Core", 63),
        ]));
        Assert.Equal("96", vm.ThreadValue);
        Assert.Equal("núcleo 3", vm.ThreadSub);
        Assert.Equal("62", vm.GpuLoadValue);
        Assert.Equal("71", vm.CpuTempValue);
        Assert.Equal("63", vm.GpuTempValue);
        vm.OnSensors(new SensorSnapshot(T0.AddSeconds(1), []));
        Assert.Null(vm.ThreadValue);
        Assert.Equal("-", vm.CpuTempValue);
    }

    // A capa do jogo aberto vem da Biblioteca (o que já está no PC); sem ela, fica o desenho no lugar.
    [Fact]
    public void Capa_DoJogoAberto()
    {
        var capa = new FakeImage();
        var pedidos = new List<string>();
        var vm = new GamesViewModel(NewTracker(), store, settings, a => a())
        {
            FindArt = g => { pedidos.Add(g.Name); return g.ExeName == "Cyberpunk2077" ? new GameArtImage(capa, true) : null; },
        };
        vm.Start();
        Assert.False(vm.HasCover);
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        vm.Apply(new LiveGameState(Cyberpunk, 142, 7, Fps, null, null));
        Assert.Same(capa, vm.CoverImage);
        Assert.True(vm.HasCover);
        Assert.Single(pedidos); // achou: não procura de novo a cada atualização
        vm.Apply(new LiveGameState(Cyberpunk with { ExeName = "cs2", Name = "Counter-Strike 2" }, 300, 3, Fps, null, null));
        Assert.Null(vm.CoverImage);
        Assert.False(vm.HasCover);
    }

    internal sealed class FakeImage : Avalonia.Media.IImage
    {
        public Avalonia.Size Size => new(600, 900);
        public void Draw(Avalonia.Media.DrawingContext context, Avalonia.Rect sourceRect, Avalonia.Rect destRect) { }
    }

    // ---- Nomes: o executável é a identidade; o título dinâmico nunca aparece e dá para trocar o nome no histórico ----

    private static readonly GameInfo Port = new("gta6port", "Americas | larp 857 fps 1.2 ms/frame 1 draws/frame", 1920, 1081, 75);
    private static readonly GameInfo OtherPort = new("gta6port", "Americas | LarpCity v0.5", 1920, 1080, 75);

    private void SavePortHistory()
    {
        store.Save(new CaptureRecord("c1", OtherPort, "Port GTA VI", "RTX 5060", "Xeon", T0, T0.AddSeconds(42), Fps));
        store.Save(new GameSessionRecord("s1", Port, "RTX 5060", "Xeon", T0, T0.AddMinutes(42), Fps, []));
        store.Save(new GameSessionRecord("s2", Cyberpunk, "RTX 5060", "Xeon", T0.AddHours(2), T0.AddHours(2).AddMinutes(30), Fps, []));
    }

    [Fact]
    public void History_ShowsCleanNames_WithoutTouchingStoredRecords()
    {
        SavePortHistory();
        var vm = Vm();
        Assert.Equal("Americas", vm.Sessions.Single(s => s.ExeName == "gta6port").Game);
        Assert.Equal("Americas | LarpCity v0.5", vm.Captures.Single().Game);
        Assert.Equal("Americas | larp 857 fps 1.2 ms/frame 1 draws/frame", store.LoadSessions().Single(s => s.Id == "s1").Game.Name);
    }

    [Fact]
    public void RenameExe_AppliesToAllRecordsOfThatExe_PastAndFuture_AndPersistsOnlyTheNameMap()
    {
        SavePortHistory();
        var vm = Vm();
        var sessao = vm.Sessions.Single(s => s.ExeName == "gta6port");
        sessao.StartRenameCommand.Execute(null);
        Assert.True(sessao.IsRenaming);
        sessao.RenameText = "  GTA VI  ";
        sessao.ConfirmRenameCommand.Execute(null);

        Assert.False(sessao.IsRenaming);
        Assert.Equal("GTA VI", sessao.Game);
        Assert.Equal("GTA VI", vm.Captures.Single().Game);   // a gravação do mesmo executável também
        Assert.Equal("Cyberpunk 2077", vm.Sessions.Single(s => s.ExeName == "Cyberpunk2077").Game); // os outros jogos não
        Assert.Equal("GTA VI", settings.Load().GameNames["gta6port"]);
        Assert.Equal("GTA VI", Assert.Single(vm.ReportGames, r => r.Exe == "gta6port").Label);
        // Os arquivos guardados continuam como foram gravados.
        Assert.Equal("Americas | LarpCity v0.5", store.LoadCaptures().Single().Game.Name);
        Assert.Equal(2, store.LoadSessions().Count(s => s.Id is "s1" or "s2"));

        // Uma partida nova do mesmo executável entra com o nome escolhido (a regra do tracker, com o mapa salvo).
        var tracker = NewTracker();
        Assert.Equal("GTA VI", GameNaming.Display("gta6port", Port.Name, settings.Load().GameNames));
        _ = tracker;
    }

    [Fact]
    public void RenameExe_BlankGoesBackToOriginalName()
    {
        SavePortHistory();
        var vm = Vm();
        vm.RenameExe("gta6port", "GTA VI");
        vm.RenameExe("gta6port", "  ");
        Assert.False(settings.Load().GameNames.ContainsKey("gta6port"));
        Assert.Equal("Americas", vm.Sessions.Single(s => s.ExeName == "gta6port").Game);
    }

    [Fact]
    public void RenameCancel_ChangesNothing()
    {
        SavePortHistory();
        var vm = Vm();
        var linha = vm.Captures.Single();
        linha.StartRenameCommand.Execute(null);
        linha.RenameText = "Outro";
        linha.CancelRenameCommand.Execute(null);
        Assert.False(linha.IsRenaming);
        Assert.Equal("Americas | LarpCity v0.5", linha.Game);
        Assert.Empty(settings.Load().GameNames);
    }

    [Fact]
    public void NowCard_ShowsEditableNameOfOpenGame()
    {
        var vm = Vm();
        vm.Apply(new LiveGameState(Port, 142, 7, null, null, null));
        Assert.Equal("Americas", vm.GameName); // o título com FPS nunca aparece
        Assert.True(vm.ShowNowTile); // aberto e ainda sem imagem: quadro colorido com a letra
        Assert.False(vm.ShowPlaceholder);
        vm.StartNowRenameCommand.Execute(null);
        vm.NowRenameText = "GTA VI";
        vm.ConfirmNowRenameCommand.Execute(null);
        Assert.Equal("GTA VI", vm.GameName);
        Assert.Equal("G", vm.NowInitial);
        vm.Apply(LiveGameState.Idle);
        Assert.True(vm.ShowPlaceholder); // sem jogo aberto: o controle de sempre
    }

    // ---- Limpar histórico: só depois do segundo passo ----

    [Fact]
    public void ClearHistory_AsksFirst_NothingDeletedUntilConfirmed_AndEachListAlone()
    {
        SavePortHistory();
        var vm = Vm();
        vm.AskClearCapturesCommand.Execute(null);
        Assert.True(vm.ConfirmingCaptures);
        Assert.False(vm.ConfirmingSessions);
        Assert.Single(store.LoadCaptures()); // perguntar não apaga

        vm.CancelClearCommand.Execute(null);
        Assert.Null(vm.ClearAsked);
        Assert.Single(vm.Captures);
        Assert.Single(store.LoadCaptures());

        vm.AskClearSessionsCommand.Execute(null);
        vm.ConfirmClearCommand.Execute(null);
        Assert.Empty(vm.Sessions);
        Assert.Empty(store.LoadSessions());
        Assert.Single(vm.Captures);   // a outra lista fica
        Assert.Single(store.LoadCaptures());
        Assert.Null(vm.LastSessionLine);
        Assert.Equal("2 partidas apagadas.", vm.HistoryNotice);

        vm.AskClearCapturesCommand.Execute(null);
        vm.ConfirmClearCommand.Execute(null);
        Assert.Empty(vm.Captures);
        Assert.Empty(store.LoadCaptures());
    }

    [Fact]
    public void ConfirmClear_WithoutAsking_DeletesNothing()
    {
        SavePortHistory();
        var vm = Vm();
        vm.ConfirmClearCommand.Execute(null);
        Assert.Equal(2, vm.Sessions.Count);
        Assert.Single(vm.Captures);
        Assert.Equal(2, store.LoadSessions().Count);
    }

    [Fact]
    public void AskClear_OnEmptyList_DoesNotOpenConfirmation()
    {
        var vm = Vm();
        vm.AskClearSessionsCommand.Execute(null);
        Assert.Null(vm.ClearAsked);
    }

    private sealed class Frames(string? error) : IFrameSource
    {
        public event Action<int, double>? Present { add { } remove { } }
        public string? Start() => error;
        public void Dispose() { }
    }

    private sealed class NoWindows : IGameWindowInfo
    {
        public ForegroundApp? Foreground() => null;
        public bool IsAlive(int pid) => false;
        public GameInfo Describe(int pid, string processName) => new(processName, processName, null, null, null);
    }
}

public sealed class OverlayCostSummaryTests
{
    [Fact]
    public void LucasLolResult_SaysAtMostTheNoise_AndHintsTheCap()
    {
        // 116 com overlay, 117 sem, 2,2% de variação sozinho (LoL travado perto de 117)
        var text = GamesViewModel.CostSummary(new AfsBench.Core.Games.OverlayCostResult(116, 117, 1, 0.85, 2.2));
        Assert.Contains("não faz diferença", text);
        Assert.Contains("limite de FPS", text);
        var noisy = GamesViewModel.CostSummary(new AfsBench.Core.Games.OverlayCostResult(150, 155, 5, 3.2, 4.0));
        Assert.Contains("no máximo", noisy);
    }
}
