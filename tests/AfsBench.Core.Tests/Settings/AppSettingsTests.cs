using AfsBench.Core.Settings;

namespace AfsBench.Core.Tests.Settings;

public sealed class AppSettingsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(300)]
    public void Normalize_ResetsInvalidCaptureKey(int key) =>
        Assert.Equal(0x2D, new AppSettings { CaptureKey = key }.Normalize().CaptureKey);

    [Fact]
    public void Normalize_TrimsLongNotes()
    {
        var s = new AppSettings { GameNotes = new Dictionary<string, string> { ["game"] = new string('x', 500) } }.Normalize();
        Assert.Equal(200, s.GameNotes["game"].Length);
    }

    [Fact]
    public void Normalize_DropsEmptyKeysAndNames()
    {
        var s = new AppSettings { GameNames = new Dictionary<string, string> { [""] = "x", ["game"] = " ", ["ok"] = "Jogo" } }.Normalize();
        Assert.Equal("Jogo", Assert.Single(s.GameNames).Value);
    }

    [Fact]
    public void Defaults_UseInsert() => Assert.Equal(0x2D, new AppSettings().CaptureKey);
}
