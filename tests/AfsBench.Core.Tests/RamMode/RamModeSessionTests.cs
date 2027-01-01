using AfsBench.Core.RamMode;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.Core.Tests.RamMode;

/// <summary>Liga e desliga o Modo RAM com um PC de mentira (<see cref="FakeRamPc"/>) e uma pasta temporária para o diário.</summary>
public sealed class RamModeSessionTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "afsbench-ram-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeRamPc pc = new();
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    private RamModeSettings settings = new();
    private RamGameInfo game = new(null, null);
    private readonly RamModeJournalStore store;

    public RamModeSessionTests()
    {
        Directory.CreateDirectory(dir);
        store = new RamModeJournalStore(new AppPaths(dir));
        pc.AllServicesRunning();
        pc.Add("steam");
        pc.Add("Discord");
        pc.Add("chrome");
        pc.Add("obs64");
        pc.Add("claude");
        pc.Add("svchost", @"C:\Windows\System32\svchost.exe", windows: true);
    }

    public void Dispose()
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private RamModeSession NewSession() => new(store, pc, pc, pc, pc, () => settings, () => game, time);

    [Fact]
    public void TurnOnAndOff_ReportTheCurrentStep_InOrder()
    {
        using var s = NewSession();
        var steps = new List<string>();
        s.Progress = steps.Add;
        s.TurnOn();
        Assert.Equal("Analisando o que dá para fechar...", steps[0]);
        Assert.Contains(steps, t => t.StartsWith("Fechando programas (1 de 3): ", StringComparison.Ordinal));
        Assert.Contains(steps, t => t.StartsWith($"Parando serviços (1 de {RamModeRules.Services.Count}", StringComparison.Ordinal));
        Assert.True(steps.FindIndex(t => t.StartsWith("Fechando programas", StringComparison.Ordinal)) < steps.FindIndex(t => t.StartsWith("Parando serviços", StringComparison.Ordinal)));
        steps.Clear();
        s.TurnOff();
        Assert.Equal("Devolvendo o Explorer...", steps[0]);
        Assert.Contains(steps, t => t.StartsWith("Devolvendo serviços (1 de ", StringComparison.Ordinal));
        Assert.Equal("Terminando...", steps[^1]);
    }

    [Fact]
    public void TurnOn_ReleasesStandbyMemory_AndReportsFreeRamBeforeAndAfter()
    {
        using var s = NewSession();
        var report = s.TurnOn();
        Assert.Equal(1, pc.Purges);
        Assert.Contains(report.Done, d => d.StartsWith("Memória em espera liberada: ", StringComparison.Ordinal));
        Assert.Contains(report.Done, d => d.StartsWith("RAM livre: de ", StringComparison.Ordinal));
        Assert.Equal(1, s.Stats.Cleanups);
    }

    [Fact]
    public void TurnOff_ListsEachServiceThatDidNotComeBack_ForTheRedWarning()
    {
        using var s = NewSession();
        s.TurnOn();
        pc.ServiceStartFails.Add("SysMain");
        pc.ServiceStartFails.Add("Spooler");
        var report = s.TurnOff();
        Assert.NotNull(report.NeedsReboot);
        Assert.Equal(["Impressão", "SysMain (pré-carregamento)"], report.NeedsReboot!.Order());
        Assert.Contains(report.Warnings, w => w.StartsWith("SysMain: não voltou", StringComparison.Ordinal));
        // Quando tudo volta, a lista vermelha fica vazia.
        using var ok = new RamModeSessionTests().NewSession();
        ok.TurnOn();
        Assert.Empty(ok.TurnOff().NeedsReboot ?? []);
    }

    [Fact]
    public void ProgressThatThrows_DoesNotBreakTheMode()
    {
        using var s = NewSession();
        s.Progress = _ => throw new InvalidOperationException("tela fechada");
        s.TurnOn();
        Assert.True(s.IsOn);
        s.TurnOff();
        Assert.False(s.IsOn);
    }

    [Fact]
    public void TurnOn_ClosesAppsExplorerAndServices_AndKeepsTheKeepList()
    {
        using var s = NewSession();
        var report = s.TurnOn();
        Assert.True(s.IsOn);
        Assert.Equal(["claude", "obs64", "svchost"], pc.Procs.Select(p => p.Name).Order());
        Assert.False(pc.ExplorerRunning);
        Assert.All(RamModeRules.Services, r => Assert.False(pc.ServiceStates[r.Name].Running));
        Assert.Empty(report.Warnings);
        var journal = store.Load()!;
        Assert.Equal(["chrome", "Discord", "steam"], journal.ClosedApps.Select(a => a.ProcessName).Order());
        Assert.True(journal.ClosedExplorer);
        Assert.Equal(RamModeRules.Services.Count, journal.StoppedServices.Count);
        Assert.Equal(3, s.Stats.ClosedApps);
    }

    [Fact]
    public void TurnOn_WritesTheJournalBeforeEachChange()
    {
        var seen = new List<string>();
        pc.Before = what =>
        {
            var j = store.Load();
            Assert.NotNull(j); // o diário já existe antes de qualquer mudança
            if (what == "close:steam")
                Assert.Contains(j.ClosedApps, a => a.ProcessName == "steam");
            if (what == "exit-explorer")
                Assert.True(j.ClosedExplorer);
            if (what == "stop:SysMain")
                Assert.Contains("SysMain", j.StoppedServices);
            seen.Add(what);
        };
        using var s = NewSession();
        s.TurnOn();
        Assert.Contains("close:steam", seen);
        Assert.Contains("exit-explorer", seen);
        Assert.Contains("stop:SysMain", seen);
    }

    [Fact]
    public void TurnOn_NeverTouchesServicesOutsideTheList_OrKillsKeptApps()
    {
        using var s = NewSession();
        s.TurnOn();
        var stopped = pc.Calls.Where(c => c.StartsWith("stop:")).Select(c => c[5..]).ToList();
        Assert.All(stopped, n => Assert.Contains(RamModeRules.Services, r => r.Name == n));
        Assert.DoesNotContain("close:claude", pc.Calls);
        Assert.DoesNotContain("close:obs64", pc.Calls);
        Assert.DoesNotContain("close:svchost", pc.Calls);
    }

    [Fact]
    public void TurnOn_SkipsServicesNotRunning()
    {
        pc.ServiceStates["WSearch"] = new RamServiceState("WSearch", false, []);
        using var s = NewSession();
        s.TurnOn();
        Assert.DoesNotContain("stop:WSearch", pc.Calls);
        Assert.DoesNotContain("WSearch", store.Load()!.StoppedServices);
    }

    [Fact]
    public void TurnOn_RefusedApp_IsReportedAndStaysOutOfTheJournal()
    {
        pc.Refusing.Add("steam");
        pc.ForcedOnes.Add("Discord");
        using var s = NewSession();
        var report = s.TurnOn();
        Assert.Contains(report.Warnings, w => w.Contains("steam"));
        Assert.DoesNotContain(store.Load()!.ClosedApps, a => a.ProcessName == "steam");
        Assert.Contains(report.Done, d => d.Contains("1 à força"));
    }

    [Fact]
    public void TurnOn_ExplorerThatDoesNotExit_IsReported_NotKilled_AndNotJournaled()
    {
        pc.ExplorerWillExit = false;
        using var s = NewSession();
        var report = s.TurnOn();
        Assert.Contains(report.Warnings, w => w.Contains("Explorer"));
        Assert.False(store.Load()!.ClosedExplorer);
    }

    [Fact]
    public void TurnOn_TaskbarGoneButSomeWindowLeft_TurningOffReopensExplorer()
    {
        pc.ExplorerLeftover = true;
        using var s = NewSession();
        s.TurnOn();
        Assert.True(store.Load()!.ClosedExplorer);
        s.TurnOff();
        Assert.True(pc.ExplorerRunning);
    }

    [Fact]
    public void TurnOn_FailedServiceStillRunning_LeavesTheJournalAndGoesOn()
    {
        pc.ServiceStopFails.Add("SysMain");
        using var s = NewSession();
        var report = s.TurnOn();
        Assert.Contains(report.Warnings, w => w.Contains("SysMain"));
        Assert.DoesNotContain("SysMain", store.Load()!.StoppedServices);
        Assert.Contains("stop:lfsvc", pc.Calls);
    }

    [Fact]
    public void TurnOn_Twice_Throws()
    {
        using var s = NewSession();
        s.TurnOn();
        Assert.Throws<InvalidOperationException>(() => s.TurnOn());
    }

    [Fact]
    public void TurnOff_RestoresExplorerAndServices_AndDeletesJournal_WithoutReopeningByDefault()
    {
        using var s = NewSession();
        s.TurnOn();
        pc.Calls.Clear();
        var report = s.TurnOff();
        Assert.True(pc.ExplorerRunning);
        Assert.All(RamModeRules.Services, r => Assert.True(pc.ServiceStates[r.Name].Running));
        Assert.DoesNotContain(pc.Calls, c => c.StartsWith("reopen:"));
        Assert.False(store.Exists);
        Assert.False(s.IsOn);
        Assert.Empty(report.Warnings);
        // Volta na ordem contrária à de parar (Xbox: o login primeiro).
        Assert.True(pc.Calls.IndexOf("start:XblAuthManager") < pc.Calls.IndexOf("start:XblGameSave"));
    }

    // Ligar fecha o Explorer por completo (pastas abertas também); o Recarregar não fecha as pastas.
    [Fact]
    public void TurnOn_ClosesEveryExplorer_ReloadKeepsFolders()
    {
        using var s = NewSession();
        s.TurnOn();
        Assert.True(pc.LastCloseAll);
        pc.ExplorerRunning = true;
        s.ReloadExplorer();
        Assert.False(pc.LastCloseAll);
    }

    // O Windows reabria o Explorer na hora: com o modo ligado a regra fica desligada, e volta ao desligar.
    [Fact]
    public void AutoRestart_IsHeldWhileOn_AndRestoredOnOff()
    {
        using var s = NewSession();
        s.TurnOn();
        Assert.Equal(0, pc.AutoRestart);
        Assert.Equal(1, store.Load()!.AutoRestartShell);
        s.ReloadExplorer();
        Assert.Equal(0, pc.AutoRestart); // recarregar com o modo ligado não devolve a regra
        s.TurnOff();
        Assert.Equal(1, pc.AutoRestart);
    }

    // Caiu com o modo ligado: na próxima abertura a regra volta ao valor de antes.
    [Fact]
    public void AutoRestart_IsRestoredAfterACrash()
    {
        using (var first = NewSession())
            first.TurnOn();
        Assert.Equal(0, pc.AutoRestart);
        pc.ExplorerRunning = false;
        using var second = NewSession();
        second.TurnOff();
        Assert.Equal(1, pc.AutoRestart);
    }

    // Recarregar com o modo desligado: a regra só fica desligada durante a troca.
    [Fact]
    public void Reload_WithModeOff_LeavesAutoRestartAsItWas()
    {
        using var s = NewSession();
        s.ReloadExplorer();
        Assert.Equal(1, pc.AutoRestart);
        Assert.Contains("hold-autorestart", pc.Calls);
    }

    // Botão "Abrir Documentos": abre a pasta pelo Explorer mesmo com a barra fechada.
    [Fact]
    public void OpenDocuments_OpensThePersonalFolder()
    {
        using var s = NewSession();
        s.TurnOn();
        Assert.Empty(s.OpenDocuments().Warnings);
        Assert.Contains("open-folder:shell:Personal", pc.Calls);
    }

    // Reabrir no meio dava erro em vários programas: ao desligar, nada reabre (nem com a opção antiga ligada).
    [Fact]
    public void TurnOff_NeverReopensClosedApps()
    {
        settings = new RamModeSettings { ReopenOnOff = true };
        using var s = NewSession();
        s.TurnOn();
        var report = s.TurnOff();
        Assert.DoesNotContain(pc.Calls, c => c.StartsWith("reopen:"));
        Assert.Contains(report.Done, d => d.Contains("reiniciar o PC"));
    }

    // Botão "Abrir o navegador": abre como usuário comum e, com o modo ligado, ele sai da lista do que é fechado de novo.
    [Fact]
    public void OpenBrowser_StartsAsUser_AndIsNotReclosed()
    {
        using var s = NewSession();
        s.TurnOn();
        var chrome = $@"C:\Users\Lucas\AppData\chrome\chrome.exe";
        pc.BrowserPath = chrome;
        var report = s.OpenBrowser();
        Assert.Empty(report.Warnings);
        Assert.Contains("start-user:chrome", pc.Calls);
        Assert.DoesNotContain(store.Load()!.ClosedApps, a => a.ProcessName == "chrome");
        pc.Add("chrome");
        time.Advance(TimeSpan.FromSeconds(20));
        s.Tick();
        Assert.Single(pc.Calls, c => c == "close:chrome"); // só o fechamento do começo
    }

    [Fact]
    public void OpenBrowser_WithoutDefaultBrowser_Warns()
    {
        using var s = NewSession();
        Assert.Single(s.OpenBrowser().Warnings);
    }

    [Fact]
    public void TurnOff_KeepsGoingWhenOneStepFails()
    {
        settings = new RamModeSettings { ReopenOnOff = true };
        using var s = NewSession();
        s.TurnOn();
        pc.StartExplorerThrows = true;
        pc.ServiceStartFails.Add("WSearch");
        pc.ReopenThrows = true;
        pc.Calls.Clear();
        var report = s.TurnOff();
        Assert.Contains("start-explorer", pc.Calls);
        Assert.Equal(RamModeRules.Services.Count, pc.Calls.Count(c => c.StartsWith("start:")));
        Assert.DoesNotContain(pc.Calls, c => c.StartsWith("reopen:"));
        Assert.Equal(1 + 1, report.Warnings.Count); // Explorer e serviço
        Assert.False(store.Exists);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutoRestartThatCouldNotBeRestored_IsKeptAndRetried(bool turnOnAgain)
    {
        using var s = NewSession();
        s.TurnOn();
        pc.RestoreAutoRestartThrows = true;
        Assert.NotEmpty(s.TurnOff().Warnings);
        Assert.False(s.IsOn);
        Assert.Equal(0, pc.AutoRestart);

        pc.RestoreAutoRestartThrows = false;
        if (turnOnAgain)
        {
            // O Explorer voltou e o modo é ligado de novo: o valor de antes continua sendo o de fábrica, não o 0.
            s.TurnOn();
            s.TurnOff();
        }
        else
            s.RetryAutoRestart();
        Assert.Equal(1, pc.AutoRestart);
    }

    [Fact]
    public void LeftOverJournal_FromACrash_IsUndoneOnTheNextStart()
    {
        using (var first = NewSession())
            first.TurnOn(); // "cai" sem desligar: o diário fica em disco
        Assert.True(store.Exists);
        pc.ExplorerRunning = false;
        foreach (var r in RamModeRules.Services)
            pc.ServiceStates[r.Name] = pc.ServiceStates[r.Name] with { Running = false };

        using var second = NewSession();
        Assert.True(second.IsOn);
        second.TurnOff();
        Assert.True(pc.ExplorerRunning);
        Assert.All(RamModeRules.Services, r => Assert.True(pc.ServiceStates[r.Name].Running));
        Assert.False(store.Exists);
    }

    [Fact]
    public void TurnOff_WithoutJournal_DoesNothing()
    {
        using var s = NewSession();
        var report = s.TurnOff();
        Assert.Empty(report.Done);
        Assert.Empty(pc.Calls);
    }

    [Fact]
    public void Reclose_OnlyClosesWhatTheJournalClosed_AndOnlyEvery15Seconds()
    {
        using var s = NewSession();
        s.TurnOn();
        pc.Add("steam");            // voltou sozinho
        pc.Add("firefox");          // o dono abriu de propósito
        pc.Calls.Clear();

        time.Advance(TimeSpan.FromSeconds(10)); // timer de 5 s rodou duas vezes, mas ainda não deu 15 s
        Assert.DoesNotContain("close:steam", pc.Calls);

        time.Advance(TimeSpan.FromSeconds(5));
        Assert.Contains("close:steam", pc.Calls);
        Assert.DoesNotContain("close:firefox", pc.Calls);
        Assert.Contains(pc.Procs, p => p.Name == "firefox");
        Assert.Equal(1, s.Stats.ReClosed);
    }

    [Fact]
    public void Reclose_NeverClosesTheGame_EvenIfItIsInTheJournalList()
    {
        using var s = NewSession();
        s.TurnOn();
        pc.Add("steam");
        game = new RamGameInfo("steam.exe", null); // virou o jogo detectado
        pc.Calls.Clear();
        time.Advance(TimeSpan.FromSeconds(15));
        Assert.DoesNotContain("close:steam", pc.Calls);
        Assert.Contains(pc.Procs, p => p.Name == "steam");
    }

    [Fact]
    public void Purge_OnlyBelowTheThreshold_AndAtMostEvery30Seconds()
    {
        using var s = NewSession();
        s.TurnOn();               // ao ligar já faz uma limpeza da memória em espera (conta à parte)
        var inicio = pc.Purges;
        var limpezasInicio = s.Stats.Cleanups;
        pc.Total = 16 * FakeRamPc.Gb;
        pc.PurgeFreesBytes = 0;

        pc.Available = 4 * FakeRamPc.Gb; // acima de 2 GB e de 10%: não limpa
        s.Tick();
        Assert.Equal(inicio, pc.Purges);

        pc.Available = FakeRamPc.Gb; // abaixo
        s.Tick();
        Assert.Equal(inicio + 1, pc.Purges);

        s.Tick(); // mesmo instante: limitado
        time.Advance(TimeSpan.FromSeconds(25));
        Assert.Equal(inicio + 1, pc.Purges);

        time.Advance(TimeSpan.FromSeconds(5)); // 30 s depois
        Assert.Equal(inicio + 2, pc.Purges);
        Assert.Equal(limpezasInicio + 2, s.Stats.Cleanups);
    }

    [Fact]
    public void PurgeThreshold_IsTheLargerOf2GbAnd10Percent()
    {
        Assert.Equal(2L << 30, RamModeSession.PurgeThreshold(8L << 30));
        Assert.Equal(2L << 30, RamModeSession.PurgeThreshold(16L << 30));
        Assert.Equal((64L << 30) / 10, RamModeSession.PurgeThreshold(64L << 30));
    }

    [Fact]
    public void Tick_AfterTurnOff_DoesNothing()
    {
        using var s = NewSession();
        s.TurnOn();
        s.TurnOff();
        pc.Available = 1;
        pc.Calls.Clear();
        time.Advance(TimeSpan.FromMinutes(1));
        s.Tick();
        Assert.Empty(pc.Calls);
    }

    [Fact]
    public void Preview_ChangesNothing()
    {
        using var s = NewSession();
        var plan = s.Preview();
        Assert.Equal(["chrome", "Discord", "steam"], plan.Close.Select(c => c.Name).Order());
        Assert.Equal(RamModeRules.Services.Count, plan.Stop.Count);
        Assert.Empty(pc.Calls);
        Assert.False(store.Exists);
    }

    // Os passos do Explorer, sem os da regra AutoRestartShell (que envolvem a troca).
    private List<string> ExplorerCalls() => [.. pc.Calls.Where(c => !c.EndsWith("-autorestart", StringComparison.Ordinal))];

    [Fact]
    public void ReloadExplorer_ClosesThenStarts_AndNeverStartsOnTopOfOneThatWontExit()
    {
        using var s = NewSession();
        var ok = s.ReloadExplorer();
        Assert.Equal(["exit-explorer", "start-explorer"], ExplorerCalls());
        Assert.Empty(ok.Warnings);

        pc.Calls.Clear();
        pc.ExplorerRunning = true;
        pc.ExplorerWillExit = false;
        var bad = s.ReloadExplorer();
        Assert.Equal(["exit-explorer"], ExplorerCalls());
        Assert.Single(bad.Warnings);
    }

    [Fact]
    public void ReloadExplorer_WhenNotRunning_JustStarts_AndReportsFailure()
    {
        pc.ExplorerRunning = false;
        pc.StartExplorerThrows = true;
        using var s = NewSession();
        var report = s.ReloadExplorer();
        Assert.Equal(["start-explorer"], ExplorerCalls());
        Assert.Contains("Ctrl+Shift+Esc", report.Warnings.Single());
    }

    [Fact]
    public void SeparateJournal_FromGameMode()
    {
        Assert.EndsWith("modo-ram.json", store.File);
        Assert.NotEqual(new AfsBench.Core.Optimization.OptimizationJournalStore(new AppPaths(dir)).File, store.File);
    }
}
