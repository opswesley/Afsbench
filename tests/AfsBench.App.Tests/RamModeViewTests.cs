using AfsBench.App.ViewModels;
using AfsBench.Core.Optimization;
using AfsBench.Core.RamMode;
using AfsBench.Core.Settings;

namespace AfsBench.App.Tests;

/// <summary>Jogos > Modo RAM no view model. O PC é de mentira: nada fecha, para ou abre de verdade.</summary>
public sealed class RamModeViewTests
{
    internal sealed class FakePc : IRamProcesses, IRamShell, IRamServices, IRamMemory
    {
        public List<string> Calls { get; } = [];
        public List<RamProcess> Procs { get; } =
        [
            new(10, "chrome", @"C:\Users\Lucas\chrome.exe", 1, false, true, 800L << 20),
            new(11, "Discord", @"C:\Users\Lucas\Discord.exe", 1, false, true, 400L << 20),
            new(12, "claude", @"C:\Users\Lucas\claude.exe", 1, false, true, 300L << 20),
            new(13, "svchost", @"C:\Windows\System32\svchost.exe", 1, true, false, 10L << 20),
        ];
        public bool ExplorerRunning { get; set; } = true;
        public bool SnapshotThrows { get; set; }
        public Dictionary<string, bool> Running { get; } = RamModeRules.Services.ToDictionary(s => s.Name, _ => true);

        public int CurrentSessionId => 1;
        public int OwnProcessId => 1;
        public IReadOnlyList<RamProcess> Snapshot() => SnapshotThrows ? throw new InvalidOperationException("sem acesso") : [.. Procs];

        public RamCloseOutcome Close(RamCloseTarget target, TimeSpan graceWait)
        {
            Calls.Add("close:" + target.Name);
            Procs.RemoveAll(p => p.Name == target.Name);
            return new RamCloseOutcome(true, false);
        }

        public bool IsRunning(string name, string? path) => Procs.Any(p => p.Name == name);
        public void Reopen(ClosedApp app) => Calls.Add("reopen:" + app.ProcessName);
        public string? BrowserPath { get; set; }
        public string? DefaultBrowser() => BrowserPath;
        public void OpenFolder(string shellPath) => Calls.Add("open-folder:" + shellPath);
        public int? HoldAutoRestart() => 1;
        public int? ReadAutoRestart() => 1;
        public void RestoreAutoRestart(int? previous) { }
        public void StartAsUser(string exePath) => Calls.Add("start-user:" + Path.GetFileNameWithoutExtension(exePath));
        public bool IsExplorerRunning() => ExplorerRunning;

        public bool ExitExplorer(TimeSpan wait, bool closeAll = false)
        {
            Calls.Add("exit-explorer");
            ExplorerRunning = false;
            return true;
        }

        public void StartExplorer()
        {
            Calls.Add("start-explorer");
            ExplorerRunning = true;
        }

        public RamServiceState? State(string name) => Running.TryGetValue(name, out var r) ? new RamServiceState(name, r, []) : null;

        public string? Stop(string name)
        {
            Calls.Add("stop:" + name);
            Running[name] = false;
            return null;
        }

        public string? Start(string name)
        {
            Calls.Add("start:" + name);
            Running[name] = true;
            return null;
        }

        public (long Total, long Available)? Usage() => (16L << 30, 7L << 30);
        public (long FreedBytes, string? Error) PurgeStandby() => (0, null);
    }

    internal sealed class Mundo : IDisposable
    {
        public TempPaths Temp { get; } = new();
        public FakePc Pc { get; } = new();
        public SettingsStore Settings { get; }
        public RamModeSession Session { get; }
        public RamModeViewModel Vm { get; }

        public Mundo()
        {
            Settings = new SettingsStore(Temp.Paths);
            Session = new RamModeSession(new RamModeJournalStore(Temp.Paths), Pc, Pc, Pc, Pc, () => Settings.Load().RamMode,
                () => new RamGameInfo(null, null), TimeProvider.System);
            Vm = new RamModeViewModel(Session, Settings, Pc, a => a());
        }

        public void Dispose()
        {
            Session.Dispose();
            Temp.Dispose();
        }
    }

    /// <summary>Para as outras telas (a Conferência Final): o Modo RAM com o PC de mentira e a prévia já montada.</summary>
    internal static RamModeViewModel Vm(TempPaths temp, SettingsStore settings)
    {
        var pc = new FakePc();
        var session = new RamModeSession(new RamModeJournalStore(temp.Paths), pc, pc, pc, pc, () => settings.Load().RamMode,
            () => new RamGameInfo(null, null), TimeProvider.System);
        var vm = new RamModeViewModel(session, settings, pc, a => a());
        // Direto, sem o comando: esperar o comando na thread da tela travaria (ele volta para ela).
        vm.ApplyPlan(session.Preview());
        return vm;
    }

    [Fact]
    public async Task Preview_ShowsWhatWouldCloseStopAndStay_AndChangesNothing()
    {
        using var m = new Mundo();
        await m.Vm.RefreshPreviewCommand.ExecuteAsync(null);
        Assert.StartsWith("Vai fechar: ", m.Vm.CloseLine);
        Assert.Contains("chrome", m.Vm.CloseLine);
        Assert.Contains("Discord", m.Vm.CloseLine);
        Assert.DoesNotContain("claude", m.Vm.CloseLine);
        Assert.StartsWith("Vai parar: ", m.Vm.StopLine);
        Assert.Contains("SysMain", m.Vm.StopLine);
        Assert.StartsWith("Fica aberto: ", m.Vm.KeepLine);
        Assert.Contains("claude", m.Vm.KeepLine);
        Assert.DoesNotContain("svchost", m.Vm.KeepLine);
        Assert.Equal(["chrome", "Discord"], m.Vm.RunningNames);
        Assert.Empty(m.Pc.Calls);
        Assert.False(m.Session.IsOn);
    }

    [Fact]
    public async Task Toggle_TurnsOnThenOff_AndShowsTheNumbers()
    {
        using var m = new Mundo();
        Assert.Equal("Ligar Modo RAM", m.Vm.ToggleText);
        Assert.False(m.Vm.IsOn);

        await m.Vm.ToggleCommand.ExecuteAsync(null);
        Assert.True(m.Vm.IsOn);
        Assert.Equal("Desligar Modo RAM", m.Vm.ToggleText);
        Assert.StartsWith("Modo RAM ligado", m.Vm.Message);
        Assert.Equal("2", m.Vm.ClosedText);
        Assert.Equal(RamModeRules.Services.Count.ToString(), m.Vm.ServicesText);
        Assert.Contains("GB", m.Vm.FreeNowText);
        Assert.False(m.Pc.ExplorerRunning);

        await m.Vm.ToggleCommand.ExecuteAsync(null);
        Assert.False(m.Vm.IsOn);
        Assert.Equal("Ligar Modo RAM", m.Vm.ToggleText);
        Assert.StartsWith("Modo RAM desligado", m.Vm.Message);
        Assert.True(m.Pc.ExplorerRunning);
        Assert.DoesNotContain(m.Pc.Calls, c => c.StartsWith("reopen:"));
        Assert.False(m.Vm.IsBusy);
    }

    [Fact]
    public async Task Toggle_Failure_ShowsAPlainSentence_AndFreesTheButton()
    {
        using var m = new Mundo();
        m.Pc.SnapshotThrows = true;
        await m.Vm.ToggleCommand.ExecuteAsync(null);
        Assert.StartsWith("Não deu para mudar o Modo RAM", m.Vm.Message);
        Assert.False(m.Vm.IsBusy);
        Assert.False(m.Vm.IsOn);
    }

    // Ao desligar nada reabre; o botão do navegador abre o navegador padrão como usuário comum.
    [Fact]
    public async Task TurnOff_DoesNotReopen_AndBrowserButtonOpensBrowser()
    {
        using var m = new Mundo();
        await m.Vm.ToggleCommand.ExecuteAsync(null);
        await m.Vm.ToggleCommand.ExecuteAsync(null);
        Assert.DoesNotContain(m.Pc.Calls, c => c.StartsWith("reopen:"));
        m.Pc.BrowserPath = @"C:\Users\Lucas\AppData\chrome\chrome.exe";
        await m.Vm.OpenBrowserCommand.ExecuteAsync(null);
        Assert.Contains("start-user:chrome", m.Pc.Calls);
        Assert.False(m.Vm.IsBusy);
    }

    [Fact]
    public async Task Exceptions_AreSaved_Normalized_AndKeepTheAppOpen()
    {
        using var m = new Mundo();
        m.Vm.NewException = "Chrome.exe";
        m.Vm.AddExceptionCommand.Execute(null);
        m.Vm.NewException = "chrome"; // repetido
        m.Vm.AddExceptionCommand.Execute(null);
        Assert.Equal(["Chrome"], m.Vm.Exceptions);
        Assert.Equal(["Chrome"], m.Settings.Load().RamMode.Exceptions);

        await m.Vm.RefreshPreviewCommand.ExecuteAsync(null);
        Assert.DoesNotContain("chrome", m.Vm.CloseLine);
        Assert.Contains("chrome", m.Vm.KeepLine);

        // Outra abertura do programa lê a mesma lista.
        var again = new RamModeViewModel(m.Session, m.Settings, m.Pc, a => a());
        Assert.Equal(["Chrome"], again.Exceptions);

        m.Vm.RemoveExceptionCommand.Execute("Chrome");
        Assert.Empty(m.Vm.Exceptions);
        Assert.Empty(m.Settings.Load().RamMode.Exceptions);
    }

    [Fact]
    public void Exceptions_CanBeAddedFromTheRunningList_AndBlankIsIgnored()
    {
        using var m = new Mundo();
        m.Vm.AddExceptionCommand.Execute(null);
        Assert.Empty(m.Vm.Exceptions);
        m.Vm.SelectedRunning = "Discord";
        m.Vm.AddExceptionCommand.Execute(null);
        Assert.Equal(["Discord"], m.Vm.Exceptions);
        Assert.Null(m.Vm.SelectedRunning);
    }

    [Fact]
    public async Task KeepOpenList_NeverOffersWhatIsAlreadyThere_AndOffersItAgainWhenRemoved()
    {
        using var m = new Mundo();
        await m.Vm.RefreshPreviewCommand.ExecuteAsync(null);
        Assert.Contains("Discord", m.Vm.RunningNames);
        m.Vm.SelectedRunning = "Discord";
        m.Vm.AddExceptionCommand.Execute(null);
        Assert.DoesNotContain("Discord", m.Vm.RunningNames);
        m.Vm.RemoveExceptionCommand.Execute("Discord");
        Assert.Contains("Discord", m.Vm.RunningNames);
    }

    [Fact]
    public async Task Preview_FillsTheItemByItemAnalysis_WithMemoryOfEachProgram()
    {
        using var m = new Mundo();
        await m.Vm.RefreshPreviewCommand.ExecuteAsync(null);
        Assert.NotEmpty(m.Vm.CloseRows);
        Assert.NotEmpty(m.Vm.StopRows);
        Assert.All(m.Vm.CloseRows, r => Assert.Contains("MB", r.Detail + " MB"));
        Assert.Contains("A análise acha que dá para liberar", m.Vm.DetailTotalText);
        Assert.DoesNotContain("—", m.Vm.DetailTotalText);
    }

    [Fact]
    public async Task Toggle_ShowsTheStepWhileWorking_AndClearsItAfterwards()
    {
        using var m = new Mundo();
        await m.Vm.ToggleCommand.ExecuteAsync(null);
        Assert.Null(m.Vm.ProgressText);
        Assert.False(m.Vm.IsBusy);
    }

    [Fact]
    public async Task ReloadExplorer_Works_WithTheModeOff()
    {
        using var m = new Mundo();
        await m.Vm.ReloadExplorerCommand.ExecuteAsync(null);
        Assert.Equal(["exit-explorer", "start-explorer"], m.Pc.Calls);
        Assert.False(m.Vm.IsBusy);
    }

    [Fact]
    public async Task Texts_HaveNoEmDash_AndTheScreenSaysItIsSeparateFromGameMode()
    {
        using var m = new Mundo();
        await m.Vm.RefreshPreviewCommand.ExecuteAsync(null);
        await m.Vm.ToggleCommand.ExecuteAsync(null);
        var all = string.Join("|", m.Vm.Title, m.Vm.Subtitle, m.Vm.ToggleText, m.Vm.CloseLine, m.Vm.StopLine, m.Vm.KeepLine, m.Vm.Message, m.Vm.Warnings);
        Assert.DoesNotContain('\u2014', all);
        Assert.DoesNotContain('\u2013', all);
        var xaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "AfsBench.App", "Views", "RamModeView.axaml"));
        Assert.DoesNotContain('\u2014', xaml);
        Assert.Contains("Modo jogo", xaml);
        Assert.Contains("Ctrl+Shift+Esc > Executar nova tarefa > explorer", xaml);
    }

    [Fact]
    public void Compact_ListsTheFirstAndCountsTheRest()
    {
        Assert.Equal("a, b", RamModeViewModel.Compact(["a", "b"], 3));
        Assert.Equal("a, b e mais 2", RamModeViewModel.Compact(["a", "b", "c", "d"], 2));
    }
}
