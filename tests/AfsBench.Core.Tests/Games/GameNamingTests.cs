using AfsBench.Core.Games;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Tests.Games;

public sealed class GameNamingTests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-naming", Guid.NewGuid().ToString("N")));
    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    [Theory]
    [InlineData("Americas | larp 857 fps 1.2 ms/frame 1 draws/frame", "Americas")]
    [InlineData("Americas | larp 86 fps 1,1 ms/frame", "Americas")]
    [InlineData("Americas | LarpCity v0.5", "Americas | LarpCity v0.5")]
    [InlineData("Cyberpunk 2077", "Cyberpunk 2077")]
    [InlineData("Cyberpunk 2077 - 144 FPS", "Cyberpunk 2077")]
    [InlineData("Jogo (60 fps)", "Jogo")]
    [InlineData("857 fps 1.2 ms/frame", "857 fps 1.2 ms/frame")] // nada sobraria: fica o original
    [InlineData("  ", "")]
    public void CleanTitle_StripsLiveMetrics(string title, string expected) => Assert.Equal(expected, GameNaming.CleanTitle(title));

    [Fact]
    public void CleanTitle_NullIsEmpty() => Assert.Equal("", GameNaming.CleanTitle(null));

    [Fact]
    public void Display_CustomNameByExe_BeatsStoredName_CaseInsensitive()
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal) { ["GTA6"] = "GTA VI" };
        Assert.Equal("GTA VI", GameNaming.Display("GTA6", "Americas | larp 857 fps", names));
        Assert.Equal("GTA VI", GameNaming.Display("gta6", "Americas | LarpCity v1", names));
        Assert.Equal("Americas", GameNaming.Display("outro", "Americas | larp 857 fps", names));
        Assert.Equal("Americas", GameNaming.Display("outro", "Americas | larp 857 fps", null));
    }

    [Fact]
    public void ClearHistory_DeletesOnlyWhenAsked_AndOnlyThatList()
    {
        var store = new GameStore(paths);
        var t = new DateTimeOffset(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);
        var info = new GameInfo("gta6", "Americas | larp 857 fps", 1920, 1080, 75);
        var fps = new FpsSummary(1, 2, 3, 1, 1, TimeSpan.FromMinutes(5));
        store.Save(new CaptureRecord("c1", info, null, null, null, t, t.AddMinutes(1), fps));
        store.Save(new CaptureRecord("c2", info, null, null, null, t.AddHours(1), t.AddHours(1).AddMinutes(1), fps));
        store.Save(new GameSessionRecord("s1", info, null, null, t, t.AddMinutes(30), fps, []));

        // Só olhar não apaga nada, e o nome guardado fica como veio.
        Assert.Equal(2, store.LoadCaptures().Count);
        Assert.Equal("Americas | larp 857 fps", store.LoadSessions().Single().Game.Name);

        Assert.Equal(2, store.ClearCaptures());
        Assert.Empty(store.LoadCaptures());
        Assert.Single(store.LoadSessions()); // as partidas ficam
        Assert.Equal(1, store.ClearSessions());
        Assert.Empty(store.LoadSessions());
        Assert.Equal(0, store.ClearSessions()); // pasta vazia: não falha
    }

    [Fact]
    public void CoverColors_FromName_IsStable_AndDominantIgnoresGrayAndTransparent()
    {
        Assert.Equal(CoverColors.FromName("Cyberpunk 2077"), CoverColors.FromName(" cyberpunk 2077 "));
        Assert.NotEqual(CoverColors.FromName("Cyberpunk 2077"), CoverColors.FromName("Red Dead Redemption 2"));

        // 2x2: um pixel vermelho vivo, um cinza, um branco e um transparente (BGRA).
        byte[] px = [0, 0, 255, 255, 128, 128, 128, 255, 255, 255, 255, 255, 0, 0, 0, 0];
        var c = CoverColors.Dominant(px, 2, 2)!.Value;
        Assert.True(c.R > c.G + 60 && c.R > c.B + 60, $"esperava avermelhado, veio {c}");
        Assert.Null(CoverColors.Dominant(new byte[16], 2, 2)); // tudo transparente
    }
}
