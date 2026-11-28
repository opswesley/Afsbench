using AfsBench.Windows.Games;

namespace AfsBench.Windows.Tests.Games;

public class GameProcessPrefilterTests
{
    [Fact]
    public void CandidateNames_ExePrincipalEOsDaPasta_SemExtensao()
    {
        var names = GameLauncher.CandidateNames(@"C:\Jogos\X\Game.exe",
            [@"C:\Jogos\X\Binaries\Win64\Game-Win64-Shipping.exe", @"C:\Jogos\X\CrashReporter.EXE"]);
        Assert.Equal(3, names.Count);
        Assert.True(GameLauncher.IsCandidateName(names, "Game"));
        Assert.True(GameLauncher.IsCandidateName(names, "game-win64-shipping"));
        Assert.True(GameLauncher.IsCandidateName(names, "CrashReporter"));
    }

    [Fact]
    public void IsCandidateName_ProcessoDeFora_Descartado()
    {
        var names = GameLauncher.CandidateNames(null, [@"C:\Jogos\X\Game.exe"]);
        Assert.False(GameLauncher.IsCandidateName(names, "chrome"));
        Assert.False(GameLauncher.IsCandidateName(names, "Game.exe"));
    }

    [Fact]
    public void CandidateNames_SemExeESemPasta_FicaVazio()
    {
        Assert.Empty(GameLauncher.CandidateNames(null, []));
    }
}
