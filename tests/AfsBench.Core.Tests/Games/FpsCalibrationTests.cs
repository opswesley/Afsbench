using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

public sealed class FpsCalibrationTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 20, 0, 0, TimeSpan.Zero);

    private static GameSessionRecord S(string game, double avg, double max, int minutes = 10, int width = 1920) =>
        new(Guid.NewGuid().ToString("N"), new GameInfo("x", game, width, width * 9 / 16, 75), null, null, T0, T0.AddMinutes(minutes),
            new FpsSummary(avg * 0.7, avg, max, avg * 0.8, avg * 0.6, TimeSpan.FromMinutes(minutes)), []);

    [Fact]
    public void LolStuckAt120_IsCapped_AndDoesNotTeachTheFactor()
    {
        Assert.True(FpsCalibration.LooksCapped(new FpsSummary(90, 117, 121, 100, 80, TimeSpan.FromMinutes(5))));
        Assert.False(FpsCalibration.LooksCapped(new FpsSummary(60, 140, 190, 100, 80, TimeSpan.FromMinutes(5))));
        var measured = FpsCalibration.Measure([S("League of Legends", 117, 121)]);
        Assert.True(measured[0].Capped);
        Assert.Null(FpsCalibration.Factor(measured, 85, 45));
    }

    [Fact]
    public void Factor_IsTheMedianOfMeasuredOverPredicted()
    {
        // Previsto para Xeon (45) + RTX 5060 (85) em 1080p Alto: CS2 = 189, Fortnite = 112.
        var measured = FpsCalibration.Measure([S("Counter-Strike 2", 170.1, 260), S("Fortnite", 100.8, 160)]);
        var f = FpsCalibration.Factor(measured, 85, 45)!;
        Assert.Equal(2, f.Games);
        Assert.Equal(0.9, f.Value, 2);
    }

    [Fact]
    public void Measure_WeighsByTimePlayed_AndKeepsTheMostPlayedResolution()
    {
        var m = FpsCalibration.Measure([S("Minecraft", 100, 200, 30), S("minecraft", 200, 300, 10, 2560)]).Single();
        Assert.Equal(125, m.Average, 3);
        Assert.Equal(1920, m.Width);
        Assert.Equal(2, m.Sessions);
    }

    [Fact]
    public void CatalogLookup_AcceptsVersionSuffix()
    {
        Assert.Equal("Minecraft", FpsEstimator.Find("Minecraft* 1.21.11 - Singleplayer")?.Name);
        Assert.Equal("League of Legends", FpsEstimator.Find("League of Legends (TM) Client")?.Name);
        Assert.Null(FpsEstimator.Find("Minecraftia"));
        var m = FpsCalibration.Measure([S("Minecraft* 1.21.11", 100, 200), S("Minecraft* Forge 1.20.1 - Um jogador", 100, 200)]);
        Assert.Equal("Minecraft", Assert.Single(m).Game);
    }
}
