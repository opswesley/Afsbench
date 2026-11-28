using AfsBench.Core.Games;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Tests.Games;

public sealed class HistoryCacheTests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-historico", Guid.NewGuid().ToString("N")));
    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    private static readonly DateTimeOffset T0 = new(2026, 11, 13, 21, 0, 0, TimeSpan.FromHours(-3));
    private static readonly GameInfo Game = new("Cyberpunk2077", "Cyberpunk 2077", 1920, 1080, 144);
    private static readonly FpsSummary Fps = new(97, 131, 168, 88, 70, TimeSpan.FromSeconds(42));

    private static CaptureRecord Capture(DateTimeOffset at) =>
        new(GameStore.NewId(at, Game.ExeName), Game, null, "GPU", "CPU", at, at.AddSeconds(42), Fps);

    private static GameSessionRecord Session(DateTimeOffset at) =>
        new(GameStore.NewId(at, Game.ExeName), Game, "GPU", "CPU", at, at.AddMinutes(30), Fps, []);

    [Fact]
    public void Get_ReadsOnce_WhileStampIsTheSame()
    {
        var cache = new HistoryCache<int>();
        var a = cache.Get(() => "1", () => [1, 2]);
        var b = cache.Get(() => "1", () => [9]);
        Assert.Same(a, b);
        Assert.Equal(1, cache.Loads);
    }

    [Fact]
    public void Get_ReadsAgain_AfterInvalidate()
    {
        var cache = new HistoryCache<int>();
        cache.Get(() => "1", () => [1]);
        cache.Invalidate();
        Assert.Equal([2], cache.Get(() => "1", () => [2]));
        Assert.Equal(2, cache.Loads);
    }

    [Fact]
    public void Get_ReadsAgain_WhenStampChanges()
    {
        var cache = new HistoryCache<int>();
        cache.Get(() => "1", () => [1]);
        Assert.Equal([2], cache.Get(() => "2", () => [2]));
    }

    [Fact]
    public void Store_SaveSession_InvalidatesAndShowsNewSession()
    {
        var store = new GameStore(paths);
        store.Save(Session(T0));
        Assert.Single(store.LoadSessions());
        Assert.Single(store.LoadSessions());
        store.Save(Session(T0.AddHours(1)));
        Assert.Equal(2, store.LoadSessions().Count);
    }

    [Fact]
    public void Store_SaveAndDeleteCapture_Invalidate()
    {
        var store = new GameStore(paths);
        var a = Capture(T0);
        store.Save(a);
        Assert.Single(store.LoadCaptures());
        store.Save(Capture(T0.AddHours(1)));
        Assert.Equal(2, store.LoadCaptures().Count);
        store.DeleteCapture(a.Id);
        Assert.Single(store.LoadCaptures());
    }

    [Fact]
    public void Store_UpdateNote_ShowsNewNote()
    {
        var store = new GameStore(paths);
        var a = Capture(T0);
        store.Save(a);
        Assert.Null(store.LoadCaptures()[0].Note);
        store.UpdateNote(a.Id, "alto");
        Assert.Equal("alto", store.LoadCaptures()[0].Note);
    }

    [Fact]
    public void Store_ImportedFile_IsSeenThroughFolderStamp()
    {
        var store = new GameStore(paths);
        store.Save(Session(T0));
        Assert.Single(store.LoadSessions());
        // Arquivo copiado por fora (importação): a marca da pasta muda e a lista é relida.
        var other = new GameStore(new AppPaths(Path.Combine(paths.Root, "outro")));
        var file = other.Save(Session(T0.AddHours(2)));
        File.Copy(file, Path.Combine(store.SessionsDir, Path.GetFileName(file)));
        Directory.SetLastWriteTimeUtc(store.SessionsDir, DateTime.UtcNow.AddMinutes(1));
        Assert.Equal(2, store.LoadSessions().Count);
    }
}
