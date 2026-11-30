using AfsBench.Core.RamMode;

namespace AfsBench.Core.Tests.RamMode;

/// <summary>O planejador é puro: recebe a lista de processos e devolve o que fecha, o que fica e o que para. Nada toca o PC.</summary>
public sealed class RamModePlannerTests
{
    private static RamPlanContext Ctx(string? game = null, string? fullscreen = null, params string[] exceptions) =>
        new(1, 4242, game, fullscreen, exceptions);

    private static RamProcess P(string name, string? path = null, int session = 1, bool windows = false, int pid = 10) =>
        new(pid, name, path ?? $@"C:\Users\Lucas\AppData\{name}\{name}.exe", session, windows, true, 50_000_000);

    private static IEnumerable<string> Closed(RamPlan plan) => plan.Close.Select(c => c.Name);

    // Peças que as IAs rodam por trás (achadas na prévia real do PC do Lucas): nunca fecham, senão o Claude e o Codex caem.
    [Theory]
    [InlineData("bun", @"C:\Users\Lucas\AppData\Local\Microsoft\WinGet\Packages\Oven-sh.Bun\bun.exe")]
    [InlineData("uv", @"C:\Users\Lucas\AppData\Local\Microsoft\WinGet\Packages\astral-sh.uv\uv.exe")]
    [InlineData("uvx", @"C:\Users\Lucas\AppData\Local\Microsoft\WinGet\Packages\astral-sh.uv\uvx.exe")]
    [InlineData("chroma-mcp", @"C:\Users\Lucas\AppData\Local\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Local\uv\cache\Scripts\chroma-mcp.exe")]
    [InlineData("node_repl", @"C:\Program Files\WindowsApps\OpenAI.Codex_26.1120.6357.0_x64__2p2nqsd0c76g0\app\resources\cua_node\bin\node_repl.exe")]
    [InlineData("sleep", @"C:\Program Files\Git\usr\bin\sleep.exe")]
    public void AiBackgroundTools_NeverClose(string name, string path)
    {
        var plan = RamModePlanner.Plan([P(name, path)], Ctx(), []);
        Assert.Empty(plan.Close);
        Assert.Equal(RamKeepKind.Protected, Assert.Single(plan.Kept).Kind);
    }

    [Fact]
    public void OrdinaryApps_Close_IncludingLaunchersChatAndBrowsers()
    {
        var plan = RamModePlanner.Plan(
            [P("steam"), P("steamwebhelper"), P("Discord"), P("chrome"), P("EpicGamesLauncher"), P("Launcher"), P("Spotify"), P("OneDrive")],
            Ctx(), []);
        Assert.Equal(8, plan.Close.Count);
        Assert.Contains("Discord", Closed(plan));
        Assert.Contains("steam", Closed(plan));
        Assert.Contains("Launcher", Closed(plan)); // Rockstar
    }

    [Theory]
    [InlineData("Taskmgr")]
    [InlineData("claude")]
    [InlineData("Claude")]
    [InlineData("claude-helper")]
    [InlineData("codex")]
    [InlineData("ChatGPT")]
    [InlineData("chatgpt")]
    [InlineData("obs64")]
    [InlineData("Streamlabs Desktop")]
    [InlineData("TikTok LIVE Studio")]
    [InlineData("HopToDesk")]
    [InlineData("AnyDesk")]
    [InlineData("Parsec")]
    [InlineData("parsecd")]
    [InlineData("TeamViewer")]
    [InlineData("TeamViewer_Desktop")]
    [InlineData("RustDesk")]
    [InlineData("voicemeeter8x64")]
    [InlineData("VoicemeeterMacroButtons")]
    [InlineData("nvcontainer")]
    [InlineData("PawnIO")]
    [InlineData("MsMpEng")]
    [InlineData("msedgewebview2")]
    [InlineData("node")]
    [InlineData("AfsBench")]
    public void KeepList_NeverCloses(string name)
    {
        var plan = RamModePlanner.Plan([P(name), P("chrome")], Ctx(), []);
        Assert.DoesNotContain(name, Closed(plan), StringComparer.OrdinalIgnoreCase);
        Assert.Equal(["chrome"], Closed(plan));
        Assert.Contains(plan.Kept, k => k.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && k.Reason.Length > 0);
    }

    [Fact]
    public void ExeSuffixAndCase_AreIgnored()
    {
        var plan = RamModePlanner.Plan([P("CHATGPT.EXE")], Ctx(), []);
        Assert.Empty(plan.Close);
    }

    [Fact]
    public void WindowsFolder_OtherSessionAndSession0_NeverClose()
    {
        var plan = RamModePlanner.Plan(
        [
            P("SomeWindowsThing", windows: true), P("OtherUser", session: 2), P("BackgroundService", session: 0), P("chrome"),
        ], Ctx(), []);
        Assert.Equal(["chrome"], Closed(plan));
        Assert.All(plan.Kept, k => Assert.Equal(RamKeepKind.System, k.Kind));
    }

    [Fact]
    public void UnknownPath_Stays()
    {
        var plan = RamModePlanner.Plan([new RamProcess(7, "mystery", null, 1, false, true)], Ctx(), []);
        Assert.Empty(plan.Close);
        Assert.Single(plan.Kept);
    }

    [Fact]
    public void OwnProcess_IsNeverClosed_EvenWithAnotherName()
    {
        var plan = RamModePlanner.Plan([P("renamed", pid: 4242)], Ctx(), []);
        Assert.Empty(plan.Close);
        Assert.Equal(RamKeepKind.Self, plan.Kept.Single().Kind);
    }

    [Fact]
    public void Game_AndFullscreenWindow_Stay()
    {
        var plan = RamModePlanner.Plan([P("gta6"), P("fullscreenthing"), P("chrome")], Ctx(game: "gta6.exe", fullscreen: "fullscreenthing"), []);
        Assert.Equal(["chrome"], Closed(plan));
        Assert.Equal(2, plan.Kept.Count(k => k.Kind == RamKeepKind.Game));
    }

    [Fact]
    public void Exceptions_Stay_AcceptingExeSuffix()
    {
        var plan = RamModePlanner.Plan([P("chrome"), P("firefox"), P("Discord")], Ctx(null, null, "Chrome.exe", " discord "), []);
        Assert.Equal(["firefox"], Closed(plan));
        Assert.Equal(2, plan.Kept.Count(k => k.Kind == RamKeepKind.Exception));
    }

    [Fact]
    public void SameProgramManyProcesses_GroupsIntoOneTarget_AndSamePathRule()
    {
        var plan = RamModePlanner.Plan([P("chrome", pid: 1), P("chrome", pid: 2), P("chrome", @"D:\Other\chrome.exe", pid: 3)], Ctx(), []);
        Assert.Equal(2, plan.Close.Count);
        Assert.Equal(2, plan.Close.Single(c => c.Path.StartsWith(@"C:\")).ProcessCount);
    }

    [Fact]
    public void Services_OnlyRunningOnesStop_OthersAreSkippedWithReason()
    {
        var states = new List<RamServiceState>
        {
            new("SysMain", true, []), new("WSearch", false, []), new("DiagTrack", true, []),
        };
        var plan = RamModePlanner.Plan([], Ctx(), states);
        Assert.Equal(["SysMain", "DiagTrack"], plan.Stop.Select(s => s.Name));
        Assert.Contains(plan.SkippedServices, s => s.Name == "WSearch" && s.Reason == "já está parado");
        Assert.Contains(plan.SkippedServices, s => s.Name == "BITS" && s.Reason.Contains("não existe"));
        Assert.All(plan.Stop, s => Assert.False(string.IsNullOrWhiteSpace(s.Reason)));
    }

    [Fact]
    public void Service_WithRunningDependentOutsideTheList_IsSkipped()
    {
        var states = new List<RamServiceState> { new("Spooler", true, ["PrintNotify"]), new("SysMain", true, []) };
        var plan = RamModePlanner.Plan([], Ctx(), states);
        Assert.Equal(["SysMain"], plan.Stop.Select(s => s.Name));
        Assert.Contains(plan.SkippedServices, s => s.Name == "Spooler" && s.Reason.Contains("PrintNotify"));
    }

    [Fact]
    public void Service_WhoseDependentsAreInTheList_StopsAfterThem()
    {
        var states = new List<RamServiceState>
        {
            new("XblAuthManager", true, ["XblGameSave", "XboxNetApiSvc"]), new("XblGameSave", true, []), new("XboxNetApiSvc", true, []),
        };
        var plan = RamModePlanner.Plan([], Ctx(), states);
        var order = plan.Stop.Select(s => s.Name).ToList();
        Assert.Equal(["XblGameSave", "XboxNetApiSvc", "XblAuthManager"], order);
    }

    [Theory]
    [InlineData("Audiosrv"), InlineData("AudioEndpointBuilder"), InlineData("Dhcp"), InlineData("Dnscache"), InlineData("Winmgmt")]
    [InlineData("EventLog"), InlineData("PlugPlay"), InlineData("Power"), InlineData("Themes"), InlineData("cbdhsvc")]
    [InlineData("TabletInputService"), InlineData("WinDefend"), InlineData("RpcSs"), InlineData("nsi"), InlineData("NlaSvc")]
    [InlineData("HopToDesk"), InlineData("AnyDesk"), InlineData("LanmanWorkstation"), InlineData("BFE"), InlineData("mpssvc")]
    [InlineData("CloudflareWARP"), InlineData("CodexSandboxService.OpenAI.Codex"), InlineData("CoworkVMService"), InlineData("XKWHardwareServices"), InlineData("seclogon")]
    public void ServiceList_NeverHasTheForbiddenOnes(string forbidden) =>
        Assert.DoesNotContain(RamModeRules.Services, s => s.Name.Equals(forbidden, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void ServiceList_IsTheVettedOne()
    {
        Assert.Equal(
            ["SysMain", "WSearch", "DiagTrack", "DoSvc", "BITS", "wuauserv", "WerSvc", "Spooler", "MapsBroker", "PcaSvc",
             "XblGameSave", "XboxNetApiSvc", "XblAuthManager", "lfsvc",
             "vgc", "Steam Client Service", "MSI_Center_Service", "MSI_Case_Service", "Mystic_Light_Service", "LightKeeperService"],
            RamModeRules.Services.Select(s => s.Name));
        Assert.All(RamModeRules.Services, s => Assert.DoesNotContain('\u2014', s.Reason + s.Display));
    }

    [Fact]
    public void Settings_NormalizeExceptions()
    {
        var s = new AfsBench.Core.Settings.RamModeSettings { Exceptions = ["Chrome.exe", "chrome", "  ", "firefox"] }.Normalize();
        Assert.Equal(["Chrome", "firefox"], s.Exceptions);
    }
}
