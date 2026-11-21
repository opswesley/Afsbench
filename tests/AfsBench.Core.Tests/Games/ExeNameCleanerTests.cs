using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

public sealed class ExeNameCleanerTests
{
    [Theory]
    [InlineData("Driveclub-PC", "Driveclub")]
    [InlineData("ufc4-runtime", "Ufc4")]
    [InlineData("Cyberpunk2077", "Cyberpunk2077")]
    [InlineData("Hogwarts Legacy", "Hogwarts Legacy")]
    [InlineData("RDR2", "RDR2")]
    [InlineData("Stray-Win64-Shipping", "Stray")]
    [InlineData("game_dx12", "Game")]
    [InlineData("eldenring", "Eldenring")]
    [InlineData("my_cool-game_x64", "My Cool Game")]
    [InlineData("-PC", "-PC")]
    public void Clean(string exe, string expected) => Assert.Equal(expected, ExeNameCleaner.Clean(exe));
}
