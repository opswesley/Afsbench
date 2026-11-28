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
        Assert.StartsWith("2 partidas, média de 135 FPS", vm.Games.Single(g => g.Name == "Dragon's Dogma 2").Measured);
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

    [Fact]
    public async Task Profile_EditSave_PlayUsesIt_AndResetGoesBackToNormal()
    {
        var saved = new Dictionary<string, LaunchProfile>();
        LaunchProfile? launchedWith = null;
        var plainLaunches = 0;
        var tick = 0;
        var watched = 0;
        var cs2 = new LibraryGame(@"C:\Steam\cs2", "Counter-Strike 2", "Steam", "steam://rungameid/730");
        var vm = new LibraryViewModel(() => [cs2], () => [], _ => { plainLaunches++; return null; }, () => { }, null)
        {
            GetProfile = g => saved.TryGetValue(LaunchProfile.KeyOf(g), out var p) ? p : new LaunchProfile(),
            SaveProfile = (g, p) => { if (p.IsDefault) saved.Remove(LaunchProfile.KeyOf(g)); else saved[LaunchProfile.KeyOf(g)] = p; },
            LaunchWithProfile = (g, p) => { launchedWith = p; return (null, ["teste"]); },
            Watch = (g, p, s) => { watched++; s("fechado"); return Task.CompletedTask; },
            Now = () => DateTime.UtcNow.AddSeconds(10 * ++tick),
        };
        await vm.RefreshAsync();
        vm.EditProfileCommand.Execute(vm.Games[0]);
        var ed = vm.Editor!;
        ed.Priority = LaunchProfileEditor.PriorityChoices.Single(c => c.Value == "high");
        ed.WinMode = LaunchProfileEditor.WinModeChoices.Single(c => c.Value == "full");
        ed.AddPresetCommand.Execute(LaunchArgs.Presets[0]);
        ed.AddPresetCommand.Execute(LaunchArgs.Presets[0]);
        Assert.Equal("-fullscreen -novid", ed.ArgsPreview);
        ed.Extra = "-novid & calc";
        Assert.NotNull(ed.ExtraError);
        await vm.SaveProfileCommand.ExecuteAsync(null);
        Assert.Empty(saved); // extras perigosos: não salva
        ed.Extra = "-novid";
        await vm.SaveProfileCommand.ExecuteAsync(null);
        Assert.False(vm.IsEditing);
        Assert.True(vm.Games[0].HasProfile);

        await vm.PlayCommand.ExecuteAsync(vm.Games[0]);
        Assert.Equal("high", launchedWith!.Priority);
        Assert.Equal(1, watched); // prioridade alta: acompanha o jogo
        Assert.Equal("fechado", vm.Message);

        vm.EditProfileCommand.Execute(vm.Games[0]);
        await vm.ResetProfileCommand.ExecuteAsync(null);
        Assert.Empty(saved);
        Assert.False(vm.Games[0].HasProfile);
        await vm.PlayCommand.ExecuteAsync(vm.Games[0]);
        Assert.Equal(1, plainLaunches); // sem perfil: abre do jeito de sempre
    }

    // Clique duplo em JOGAR: abre uma vez só; passado o tempo, abre de novo normalmente.
    [Fact]
    public async Task Play_DoubleClick_OpensOnce()
    {
        var launches = 0;
        var now = DateTime.UtcNow;
        var cs2 = new LibraryGame(@"C:\Steam\cs2", "Counter-Strike 2", "Steam", "steam://rungameid/730");
        var vm = new LibraryViewModel(() => [cs2], () => [], _ => { launches++; return null; }, () => { }, null) { Now = () => now };
        await vm.RefreshAsync();
        await vm.PlayCommand.ExecuteAsync(vm.Games[0]);
        await vm.PlayCommand.ExecuteAsync(vm.Games[0]);
        Assert.Equal(1, launches);
        now += LibraryViewModel.PlayAgainAfter;
        await vm.PlayCommand.ExecuteAsync(vm.Games[0]);
        Assert.Equal(2, launches);
    }

    [Fact]
    public async Task Filtro_PorLoja()
    {
        var manual = new LibraryGame(@"D:\Portateis\Hollow Knight", "Hollow Knight", "Portátil", @"D:\Portateis\Hollow Knight\hk.exe", Manual: true);
        var vm = new LibraryViewModel(() =>
            [new(@"C:\Steam\cs2", "Counter-Strike 2", "Steam", "steam://rungameid/730"), new(@"C:\Steam\gta", "GTA V", "Steam", "steam://rungameid/271590"),
             new(@"C:\Epicn", "Fortnite", "Epic Games"), new(@"C:\Riotal", "VALORANT", "Riot"), manual],
            () => [Session("Counter-Strike 2", 284, 30), Session("Counter-Strike 2", 284, 10)], _ => null, () => { }, null)
        {
            PickGameFile = () => Task.FromResult<string?>(null),
            AddManual = (_, _, _) => { },
        };
        await vm.RefreshAsync();
        Assert.Equal(["Todas", "Epic Games", "Riot", "Steam", LibraryRow.ManualStore], vm.StoreOptions);
        Assert.Equal(5, vm.Games.Count);
        Assert.IsType<LibraryAddTile>(vm.Tiles[^1]); // "Adicionar jogo" é a última capa
        Assert.Equal(6, vm.Tiles.Count);

        vm.StoreFilter = "Steam";
        Assert.Equal(["Counter-Strike 2", "GTA V"], vm.Games.Select(g => g.Name));
        vm.Search = "gta";
        Assert.Equal(["GTA V"], vm.Games.Select(g => g.Name)); // loja e busca valem juntas
        vm.Search = "";
        vm.StoreFilter = LibraryRow.ManualStore;
        Assert.Equal(["Hollow Knight"], vm.Games.Select(g => g.Name));
        vm.StoreFilter = LibraryViewModel.AllStores;
        Assert.Equal(5, vm.Games.Count);

        // Atualizar mantém a loja escolhida; se ela some, volta para Todas.
        vm.StoreFilter = "Riot";
        await vm.RefreshAsync();
        Assert.Equal("Riot", vm.StoreFilter);
        Assert.Equal(["VALORANT"], vm.Games.Select(g => g.Name));

        // O FPS médio da capa vem das partidas medidas.
        vm.StoreFilter = LibraryViewModel.AllStores;
        var cs2 = vm.Games.Single(g => g.Name == "Counter-Strike 2");
        Assert.Equal(284, cs2.Fps);
        Assert.Equal("284 FPS", cs2.FpsText);
        Assert.Null(vm.Games.Single(g => g.Name == "GTA V").FpsText);
    }

    [Fact]
    public async Task Play_QueFalha_NaoLigaOOverlay()
    {
        var overlayOn = 0;
        var vm = new LibraryViewModel(() => [new(@"C:\Jogos\A", "A", "Steam", "steam://rungameid/1")], () => [], _ => "falhou", () => overlayOn++, null);
        await vm.RefreshAsync();
        await vm.PlayCommand.ExecuteAsync(vm.Games[0]);
        Assert.Equal(0, overlayOn);
    }

    [Fact]
    public async Task Refresh_PedidoDuranteLeitura_RepeteEMostraOJogoNovo()
    {
        var manual = new List<LibraryGame>();
        var gate = new ManualResetEventSlim();
        var first = true;
        var vm = new LibraryViewModel(() =>
        {
            var snapshot = manual.ToList();
            if (first) { first = false; gate.Wait(); }
            return snapshot;
        }, () => [], _ => null, () => { }, null);
        var running = vm.RefreshAsync();
        manual.Add(new LibraryGame(@"D:\X", "X", LibraryRow.ManualStore, @"D:\X\x.exe", Manual: true));
        await vm.RefreshAsync(); // chega no meio da leitura: fica para depois
        gate.Set();
        await running;
        Assert.Single(vm.Games);
    }
}
