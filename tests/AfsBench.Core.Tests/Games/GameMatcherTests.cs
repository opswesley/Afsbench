using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

public sealed class GameMatcherTests
{
    private static readonly GameMatchEntry[] Lib =
    [
        new("League of Legends", @"C:\Riot Games\League of Legends", ["LeagueClient", "League of Legends"]),
        new("Demon Slayer -Kimetsu no Yaiba- The Hinokami Chronicles", @"D:\Games\Demon", ["DemonSlayer-Win64-Shipping"]),
        new("Dead Cells", @"D:\Games\Dead Cells", ["deadcells"]),
        new("Dead Space", @"D:\Games\Dead Space", ["Dead Space"]),
    ];

    [Fact]
    public void ExeName_Wins_First()
    {
        Assert.Equal(0, GameMatcher.Find(Lib, "LeagueClient", null, "qualquer"));
        Assert.Equal(0, GameMatcher.Find(Lib, "League of Legends.exe", null));
    }

    [Fact]
    public void ExePath_InsideInstallDir_IsSecond()
    {
        Assert.Equal(2, GameMatcher.Find(Lib, "launcher2", @"D:\Games\Dead Cells\bin\launcher2.exe", "x"));
    }

    [Fact]
    public void FuzzyName_MatchesClientTitle_ButNotLooseWords()
    {
        Assert.Equal(0, GameMatcher.Find(Lib, "zzz", null, "League of Legends (TM) Client"));
        Assert.Equal(1, GameMatcher.Find(Lib, "zzz", null, "Demon Slayer -Kimetsu no Yaiba- The Hinokami Chronicles"));
        Assert.Equal(-1, GameMatcher.Find(Lib, "zzz", null, "Dead"));
        Assert.Equal(-1, GameMatcher.Find(Lib, "americas", null, "Americas | larp"));
    }

    [Fact]
    public void Upscale_IsSmooth_AndKeepsTransparencyInfo()
    {
        var px = new byte[4 * 4 * 4];
        for (var i = 0; i < 16; i++)
        {
            var v = (byte)(i % 2 == 0 ? 0 : 255);
            px[i * 4] = v; px[i * 4 + 1] = v; px[i * 4 + 2] = v; px[i * 4 + 3] = 255;
        }
        var (w, h, up) = IconScaler.Upscale(4, 4, px, 64);
        Assert.Equal((64, 64), (w, h));
        // Suave: existem tons intermediários (nearest só teria 0 e 255).
        Assert.Contains(up.Where((_, i) => i % 4 == 0), b => b is > 20 and < 235);
        Assert.False(IconScaler.HasTransparency(4, 4, px));
        Assert.True(IconScaler.HasTransparency(1, 2, [0, 0, 0, 0, 0, 0, 0, 0]));
        Assert.Same(px, IconScaler.Upscale(4, 4, px, 4).Bgra);
    }
}
