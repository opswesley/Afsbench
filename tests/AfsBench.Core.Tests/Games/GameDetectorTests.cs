using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

public sealed class GameDetectorTests
{
    private const int Game = 100, Other = 200;
    private readonly GameDetector detector = new(GameDetector.DefaultExcluded);
    private DateTimeOffset now = new(2026, 11, 13, 20, 0, 0, TimeSpan.Zero);
    private readonly Dictionary<int, double> fps = [];
    private readonly HashSet<int> dead = [];

    private GameEvent? Tick(ForegroundApp? fg)
    {
        now = now.AddSeconds(1);
        return detector.Tick(now, fg, pid => fps.GetValueOrDefault(pid), pid => !dead.Contains(pid));
    }

    private static readonly ForegroundApp GameApp = new(Game, "game");

    private void StartGame()
    {
        fps[Game] = 60;
        for (var i = 0; i < 5; i++) Tick(GameApp);
        Assert.Equal(Game, detector.ActivePid);
    }

    [Fact]
    public void StartsAfterFiveSecondsAtTwentyFps()
    {
        fps[Game] = 25;
        for (var i = 0; i < 4; i++) Assert.Null(Tick(GameApp));
        Assert.Equal(new GameEvent.Started(Game, "game"), Tick(GameApp));
    }

    [Fact]
    public void NeverStartsBelowTwentyFps()
    {
        fps[Game] = 15;
        for (var i = 0; i < 30; i++) Assert.Null(Tick(GameApp));
    }

    [Fact]
    public void ExcludedProcess_NeverStarts()
    {
        fps[Other] = 144;
        for (var i = 0; i < 30; i++) Assert.Null(Tick(new ForegroundApp(Other, "Chrome")));
    }

    [Fact]
    public void AltTab_DoesNotStop()
    {
        StartGame();
        for (var i = 0; i < 8; i++) Assert.Null(Tick(new ForegroundApp(Other, "explorer")));
        Assert.Equal(Game, detector.ActivePid);
    }

    [Fact]
    public void LowFpsAfterStart_DoesNotStop()
    {
        StartGame();
        fps[Game] = 15;
        for (var i = 0; i < 30; i++) Assert.Null(Tick(GameApp));
    }

    [Fact]
    public void StopsAfterTenSecondsWithoutFrames()
    {
        StartGame();
        fps[Game] = 0;
        for (var i = 0; i < 9; i++) Assert.Null(Tick(GameApp));
        Assert.Equal(new GameEvent.Stopped(Game), Tick(GameApp));
        Assert.Null(detector.ActivePid);
    }

    [Fact]
    public void StopsWhenProcessExits()
    {
        StartGame();
        dead.Add(Game);
        Assert.Equal(new GameEvent.Stopped(Game), Tick(null));
    }

    [Fact]
    public void ForegroundSwitchResetsTheFiveSeconds()
    {
        fps[Game] = 60;
        fps[Other] = 60;
        for (var i = 0; i < 3; i++) Assert.Null(Tick(GameApp));
        for (var i = 0; i < 3; i++) Assert.Null(Tick(new ForegroundApp(Other, "other")));
        Assert.Null(detector.ActivePid);
    }

    [Theory]
    [InlineData("HopToDesk")]
    [InlineData("anydesk")]
    [InlineData("parsecd")]
    [InlineData("mstsc")]
    public void RemoteDesktopApps_AreNotGames(string exe) => Assert.Contains(exe, GameDetector.DefaultExcluded);
}
