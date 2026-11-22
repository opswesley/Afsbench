using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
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

    private GameTracker NewTracker(string? frameError = null) =>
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
        Assert.Equal("● GRAVANDO 00:42", vm.Status);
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
        Assert.Equal("Jogando: Cyberpunk 2077 · 1920×1080 · 144 Hz", vm.Status);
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
    public void ChangeKey_TakesTheNextKey_RefusesTheOtherOne_EscCancels()
    {
        var vm = Vm();
        vm.ChangeOverlayKeyCommand.Execute(null);
        Assert.NotNull(vm.KeyPrompt);
        vm.OnKey(AppSettings.DefaultCaptureKey); // Insert já é a de gravar
        Assert.Contains("já está em uso", vm.KeyPrompt);
        vm.OnKey(0x24);
        Assert.Null(vm.KeyPrompt);
        Assert.Equal(0x24, settings.Load().OverlayKey);
        Assert.Equal("Home", vm.OverlayKeyName);

        vm.ChangeCaptureKeyCommand.Execute(null);
        vm.OnKey(KeyNames.Escape);
        Assert.Null(vm.KeyPrompt);
        Assert.Equal(AppSettings.DefaultCaptureKey, settings.Load().CaptureKey);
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
        Assert.Equal("Relatório salvo (Todos os jogos).", shell.ReportText);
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
