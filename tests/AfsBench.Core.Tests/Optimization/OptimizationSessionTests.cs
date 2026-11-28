using AfsBench.Core.Optimization;
using AfsBench.Core.Storage;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.Core.Tests.Optimization;

public sealed class OptimizationSessionTests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-otim", Guid.NewGuid().ToString("N")));
    private readonly OptimizationJournalStore store;
    private readonly List<string> log = [];

    public OptimizationSessionTests() => store = new OptimizationJournalStore(paths);

    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    /// <summary>Ajuste de mentira com um "valor do Windows" em memória.</summary>
    private sealed class FakeTweak(string id, OptimizationJournalStore store, List<string> log) : ITweak
    {
        public string Value { get; set; } = "original";
        public string? SkipReason { get; init; }
        public bool Throws { get; init; }
        public int RestoreFailures { get; set; }
        public string Id => id;
        public string Name => "Ajuste " + id;
        public string Description => "";
        public bool DefaultOn => true;
        public string? Capture() => Value;

        public string? Apply()
        {
            // O diário já tem de estar no disco, com este ajuste, antes de qualquer mudança.
            Assert.Contains(store.Load()!.Tweaks, e => e.TweakId == id && e.Original == Value);
            if (Throws)
                throw new UnauthorizedAccessException("acesso negado");
            if (SkipReason is not null)
                return SkipReason;
            Value = "jogo";
            log.Add("aplicou " + id);
            return null;
        }

        public void Restore(string? captured)
        {
            if (RestoreFailures > 0 && RestoreFailures-- > 0)
                throw new UnauthorizedAccessException("registro preso");
            Value = captured!;
            log.Add("voltou " + id);
        }
    }

    private sealed class FakeApps(List<string> log) : IBackgroundApps
    {
        public IReadOnlyList<RunningApp> List() => [];
        public IReadOnlyList<ClosedApp> Close(IEnumerable<RunningApp> apps) =>
            [.. apps.Where(a => a.ProcessName != "Teimoso").Select(a => new ClosedApp(a.ProcessName, a.Path))];
        public void Reopen(ClosedApp app) => log.Add("reabriu " + app.ProcessName);
    }

    private static RunningApp App(string name) => new(name, name, @"C:\x\" + name + ".exe", 100, false, true, "");

    [Fact]
    public void Apply_ThenRestore_PutsEverythingBack_InReverseOrder()
    {
        var a = new FakeTweak("a", store, log);
        var b = new FakeTweak("b", store, log);
        var session = new OptimizationSession(store, [a, b], new FakeApps(log), new FakeTimeProvider());

        var on = session.Apply(["a", "b"], [App("OneDrive")]);
        Assert.True(session.IsOn);
        Assert.Equal("jogo", a.Value);
        Assert.Contains("Fechados: OneDrive", on.Done);

        session.Restore();
        Assert.False(session.IsOn);
        Assert.Equal("original", a.Value);
        Assert.Equal("original", b.Value);
        Assert.Equal(["aplicou a", "aplicou b", "voltou b", "voltou a", "reabriu OneDrive"], log);
    }

    [Fact]
    public void Crash_WithModeOn_NextSessionRestores()
    {
        var a = new FakeTweak("a", store, log);
        new OptimizationSession(store, [a], new FakeApps(log), new FakeTimeProvider()).Apply(["a"], []);

        // "AfsBench caiu": um objeto novo, lendo o mesmo diário do disco.
        var next = new OptimizationSession(store, [a], new FakeApps(log), new FakeTimeProvider());
        Assert.True(next.IsOn);
        next.Restore();
        Assert.Equal("original", a.Value);
        Assert.False(store.Exists);
    }

    [Fact]
    public void SkippedOrFailingTweak_IsReported_AndTheRestStillApplies()
    {
        var skip = new FakeTweak("energia", store, log) { SkipReason = "plano não existe" };
        var fail = new FakeTweak("dvr", store, log) { Throws = true };
        var ok = new FakeTweak("modo", store, log);
        var r = new OptimizationSession(store, [skip, fail, ok], new FakeApps(log), new FakeTimeProvider()).Apply(["energia", "dvr", "modo"], []);

        Assert.Equal(["Ajuste modo"], r.Done);
        Assert.Contains(r.Warnings, w => w.Contains("plano não existe"));
        Assert.Contains(r.Warnings, w => w.Contains("acesso negado"));
        Assert.Equal("jogo", ok.Value);
    }

    [Fact]
    public void OnlyChosenTweaks_AndAppsThatRefuseToClose_AreReported()
    {
        var a = new FakeTweak("a", store, log);
        var b = new FakeTweak("b", store, log);
        var r = new OptimizationSession(store, [a, b], new FakeApps(log), new FakeTimeProvider()).Apply(["b"], [App("Teimoso")]);
        Assert.Equal("original", a.Value);
        Assert.Contains(r.Warnings, w => w.Contains("Teimoso não fechou"));
    }

    [Fact]
    public void ApplyTwice_IsRefused_RestoreWithoutJournal_DoesNothing()
    {
        var session = new OptimizationSession(store, [], new FakeApps(log), new FakeTimeProvider());
        Assert.Empty(session.Restore().Done);
        session.Apply([], []);
        Assert.Throws<InvalidOperationException>(() => session.Apply([], []));
    }

    [Theory]
    [InlineData("TikTok LIVE Studio")]
    [InlineData("obs64")]
    [InlineData("Discord")]
    [InlineData("AfsBench")]
    [InlineData("HopToDesk")]
    [InlineData("svchost")]
    public void LiveAndSystem_AreNeverClosed(string name) => Assert.Contains(name, BackgroundAppRules.Protected);

    // Um ajuste que não volta continua anotado: desligar de novo tenta outra vez, em vez de perder o original para sempre.
    [Fact]
    public void Restore_ThatFails_KeepsOnlyThatTweakForAnotherTry()
    {
        var a = new FakeTweak("a", store, log);
        var b = new FakeTweak("b", store, log) { RestoreFailures = 1 };
        var session = new OptimizationSession(store, [a, b], new FakeApps(log), new FakeTimeProvider());
        session.Apply(["a", "b"], [App("OneDrive")]);

        var first = session.Restore();
        Assert.True(session.IsOn);
        Assert.Equal("original", a.Value);
        Assert.Equal("jogo", b.Value);
        Assert.Contains(first.Warnings, w => w.Contains("continua anotado"));
        var left = Assert.Single(store.Load()!.Tweaks);
        Assert.Equal("b", left.TweakId);
        Assert.Empty(store.Load()!.ClosedApps);

        session.Restore();
        Assert.False(session.IsOn);
        Assert.Equal("original", b.Value);
        Assert.Single(log, l => l == "reabriu OneDrive");
    }
}
