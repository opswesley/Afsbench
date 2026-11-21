using AfsBench.App.ViewModels;
using AfsBench.Core.Games;

namespace AfsBench.App.Tests;

public sealed class LibraryViewModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 18, 20, 0, 0, TimeSpan.Zero);

    private static GameSessionRecord Session(string name, double avg, int minutes) => new(Guid.NewGuid().ToString("N"),
        new GameInfo("x", name, 1920, 1080, 60), null, null, T0, T0.AddMinutes(minutes),
        new FpsSummary(40, avg, 70, 30, 20, TimeSpan.FromMinutes(minutes), TimeSpan.Zero), []);

    [Fact]
    public async Task Lists_Searches_AndShowsMeasuredFps()
    {
        string? opened = null;
        var vm = new LibraryViewModel(() => [new(@"C:\Jogos\DD2", "Dragon's Dogma 2", "Steam", "steam://rungameid/2054970"), new(@"C:\Jogos\FC", "EA SPORTS FC 27", "Epic Games")],
            () => [Session("Dragon's Dogma 2", 140, 30), Session("Dragon's Dogma 2", 120, 10)], g => { opened = g.LaunchUri; return null; }, () => { }, null);
        await vm.RefreshAsync();
        Assert.Equal(2, vm.Games.Count);
        Assert.StartsWith("2 partida(s), média de 135 FPS", vm.Games.Single(g => g.Name == "Dragon's Dogma 2").Measured);
        Assert.Equal("Ainda não medido pelo AfsBench", vm.Games.Single(g => g.Name == "EA SPORTS FC 27").Measured);
        vm.Search = "dragon";
        Assert.Single(vm.Games);
        await vm.PlayCommand.ExecuteAsync(vm.Games[0]);
        Assert.Equal("steam://rungameid/2054970", opened);
    }
}
