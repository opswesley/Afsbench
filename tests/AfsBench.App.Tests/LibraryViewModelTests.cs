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

    [Fact]
    public async Task ManualGame_AddsWithFolderName_AndRemoves()
    {
        var manual = new List<LibraryGame>();
        var vm = new LibraryViewModel(() => [.. manual], () => [], _ => null, () => { }, null)
        {
            PickGameFile = () => Task.FromResult<string?>(@"D:\Portateis\Hollow Knight\hollow_knight.exe"),
            AddManual = (n, f, from) => manual.Add(new LibraryGame(Path.GetDirectoryName(f)!, n, from ?? LibraryRow.ManualStore, f, Manual: true)),
            RemoveManual = f => manual.RemoveAll(g => g.LaunchUri == f),
        };
        await vm.PickCommand.ExecuteAsync(null);
        Assert.True(vm.HasPending);
        Assert.Equal("Hollow Knight", vm.NewGameName); // nome sugerido pela pasta, dá para mudar antes de adicionar
        vm.NewGameStore = "Portátil";
        await vm.AddCommand.ExecuteAsync(null);
        var row = Assert.Single(vm.Games);
        Assert.Equal("Hollow Knight", row.Name);
        Assert.Equal("Portátil", row.Store);
        Assert.True(row.IsManual);
        Assert.False(vm.HasPending);
        await vm.RemoveCommand.ExecuteAsync(row);
        Assert.Empty(vm.Games);
        vm.Drop([@"C:\x\leia-me.txt"]);
        Assert.False(vm.HasPending); // arrastar algo que não é jogo só avisa
        vm.Drop([@"C:\x\leia-me.txt", @"E:\Jogos\Dead Cells\deadcells.exe"]);
        Assert.Equal("Dead Cells", vm.NewGameName);
        Assert.Equal("Game", LibraryViewModel.NameFromFile(Path.Combine("C:\\", "Jogos", "X", "bin", "Game.exe"))); // pasta genérica: usa o nome do arquivo
    }
}
