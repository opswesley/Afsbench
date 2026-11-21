using AfsBench.Core.Games;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Games;

public sealed class GameStoreTests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-games", Guid.NewGuid().ToString("N")));
    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    private static readonly DateTimeOffset T0 = new(2026, 11, 13, 21, 0, 0, TimeSpan.FromHours(-3));
    private static readonly GameInfo Cyberpunk = new("Cyberpunk2077", "Cyberpunk 2077", 1920, 1080, 144);
    private static readonly FpsSummary Fps = new(97, 131, 168, 88, 70, TimeSpan.FromSeconds(42));

    private static CaptureRecord Capture(DateTimeOffset at, string? note = "meu preset ultra") =>
        new(GameStore.NewId(at, Cyberpunk.ExeName), Cyberpunk, note, "RTX 5060", "Xeon E5-2667 v4", at, at.AddSeconds(42), Fps);

    [Fact]
    public void SaveAndLoad_RoundTripsSessionAndCapture()
    {
        var store = new GameStore(paths);
        var session = new GameSessionRecord(GameStore.NewId(T0, "Cyberpunk2077"), Cyberpunk, "RTX 5060", "Xeon", T0, T0.AddMinutes(30), Fps,
            [new MetricRecord("GpuTemp", 60, 70, 80)]);
        store.Save(session);
        store.Save(Capture(T0));

        var s = Assert.Single(store.LoadSessions());
        Assert.Equal(session.Id, s.Id);
        Assert.Equal(131, s.Fps.Average);
        Assert.Equal(80, Assert.Single(s.Metrics).Max);
        var c = Assert.Single(store.LoadCaptures());
        Assert.Equal("meu preset ultra", c.Note);
        Assert.Equal(1080, c.Game.Height);
    }

    [Fact]
    public void LoadCaptures_NewestFirst()
    {
        var store = new GameStore(paths);
        store.Save(Capture(T0));
        store.Save(Capture(T0.AddHours(1)));
        Assert.Equal(T0.AddHours(1), store.LoadCaptures()[0].StartedAt);
    }

    [Fact]
    public void UpdateNote_ChangesOnlyThatCapture()
    {
        var store = new GameStore(paths);
        var a = Capture(T0);
        var b = Capture(T0.AddHours(1));
        store.Save(a);
        store.Save(b);
        store.UpdateNote(a.Id, "baixo");
        var all = store.LoadCaptures();
        Assert.Equal("baixo", all.Single(c => c.Id == a.Id).Note);
        Assert.Equal("meu preset ultra", all.Single(c => c.Id == b.Id).Note);
    }

    [Fact]
    public void DeleteCapture_RemovesFile()
    {
        var store = new GameStore(paths);
        var a = Capture(T0);
        store.Save(a);
        store.DeleteCapture(a.Id);
        Assert.Empty(store.LoadCaptures());
    }

    [Fact]
    public void CorruptedFile_IsSkipped()
    {
        var store = new GameStore(paths);
        store.Save(Capture(T0));
        File.WriteAllText(Path.Combine(store.CapturesDir, "quebrado.json"), "{");
        Assert.Single(store.LoadCaptures());
    }

    [Fact]
    public void NewId_IsSafeAsFileName() =>
        Assert.DoesNotContain(GameStore.NewId(T0, "a:b/c"), Path.GetInvalidFileNameChars());
}
