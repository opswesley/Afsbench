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

    // ---- Capas: busca na loja em segundo plano, trocar, tirar e atualizar (rede e arquivos são falsos) ----

    private sealed class FakeImage(double w = 10, double h = 15) : Avalonia.Media.IImage
    {
        public Avalonia.Size Size => new(w, h);
        public void Draw(Avalonia.Media.DrawingContext context, Avalonia.Rect sourceRect, Avalonia.Rect destRect) { }
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
            await Task.Delay(5, TestContext.Current.CancellationToken);
        Assert.True(condition(), "a condição não chegou a tempo");
    }

    private static readonly LibraryGame Cyber = new(@"D:\Jogos\Cyberpunk", "Cyberpunk 2077", "Adicionado por você", @"D:\Jogos\Cyberpunk\Cyberpunk2077.exe", true);

    private sealed class CoverWorld
    {
        public bool HasStoreCover, HasUserCover, StoreFinds;
        public int Fetches, ForcedFetches;
        public bool OfflineOrNoMatch => !StoreFinds;

        public LibraryViewModel Vm(string? picked = null, bool setOk = true) => new(() => [Cyber], () => [], _ => null, () => { }, null)
        {
            LoadArt = _ => HasUserCover || HasStoreCover ? new GameArtImage(new FakeImage(), true)
                : new GameArtImage(new FakeImage(), false, new Rgb(200, 40, 40)),
            FetchCover = (_, force) =>
            {
                Fetches++;
                if (force) ForcedFetches++;
                if (StoreFinds)
                    HasStoreCover = true;
                return Task.FromResult(StoreFinds && !HasUserCover);
            },
            PickCoverFile = () => Task.FromResult(picked),
            SetCover = (_, _) => { if (setOk) HasUserCover = true; return setOk; },
            ClearCover = _ => HasUserCover = false,
            HasUserCover = _ => HasUserCover,
        };
    }

    [Fact]
    public async Task IconOnlyCard_SearchesStoreOnce_AndSwapsToTheCover()
    {
        var world = new CoverWorld { StoreFinds = true };
        var vm = world.Vm();
        await vm.RefreshAsync();
        var row = vm.Games.Single();
        vm.CardShown(row);
        await Until(() => row.Art is { IsCover: true });
        Assert.Equal(1, world.Fetches);
        Assert.False(row.ShowGenerated);
        vm.CardHidden(row);
        vm.CardShown(row);
        await Task.Delay(30, TestContext.Current.CancellationToken);
        Assert.Equal(1, world.Fetches); // não pergunta de novo na mesma abertura
    }

    [Fact]
    public async Task NoMatchOrOffline_KeepsGeneratedCover_WithIconColor_AndDoesNotRetryOnScroll()
    {
        var world = new CoverWorld { StoreFinds = false };
        var vm = world.Vm();
        await vm.RefreshAsync();
        var row = vm.Games.Single();
        vm.CardShown(row);
        await Until(() => row.Art is not null);
        await Until(() => world.Fetches == 1);
        Assert.True(row.ShowGenerated);
        Assert.True(row.HasIcon);
        Assert.NotNull(row.Backdrop);
        vm.CardHidden(row);
        vm.CardShown(row);
        await Task.Delay(30, TestContext.Current.CancellationToken);
        Assert.Equal(1, world.Fetches);
    }

    [Fact]
    public async Task CoverCard_NeverAsksTheStore()
    {
        var world = new CoverWorld { HasStoreCover = true };
        var vm = world.Vm();
        await vm.RefreshAsync();
        var row = vm.Games.Single();
        vm.CardShown(row);
        await Until(() => row.Art is { IsCover: true });
        await Task.Delay(30, TestContext.Current.CancellationToken);
        Assert.Equal(0, world.Fetches);
    }

    [Fact]
    public async Task ChangeCover_UsesChosenImage_RemoveGoesBack_AndBadFileOnlyWarns()
    {
        var world = new CoverWorld { StoreFinds = false };
        var vm = world.Vm(picked: @"C:\fotos\capa.png");
        await vm.RefreshAsync();
        var row = vm.Games.Single();
        vm.CardShown(row);
        await Until(() => row.Art is not null);
        Assert.False(row.HasCustomCover);

        await vm.ChangeCoverCommand.ExecuteAsync(row);
        Assert.True(row.HasCustomCover);
        Assert.True(row.Art is { IsCover: true });
        Assert.Contains("trocada", vm.Message);

        await vm.RemoveCoverCommand.ExecuteAsync(row);
        Assert.False(row.HasCustomCover);
        Assert.True(row.ShowGenerated);

        var bad = new CoverWorld().Vm(picked: @"C:\x\nota.txt", setOk: false);
        await bad.RefreshAsync();
        await bad.ChangeCoverCommand.ExecuteAsync(bad.Games.Single());
        Assert.Contains("não serve como capa", bad.Message);
    }

    [Fact]
    public async Task ChangeCover_Cancelled_DoesNothing()
    {
        var world = new CoverWorld();
        var vm = world.Vm(picked: null);
        await vm.RefreshAsync();
        await vm.ChangeCoverCommand.ExecuteAsync(vm.Games.Single());
        Assert.False(world.HasUserCover);
        Assert.Null(vm.Message);
    }

    [Fact]
    public async Task RefreshCover_ForcesTheSearch_AndExplainsWhenNothingFound()
    {
        var world = new CoverWorld { StoreFinds = false };
        var vm = world.Vm();
        await vm.RefreshAsync();
        var row = vm.Games.Single();
        await vm.RefreshCoverCommand.ExecuteAsync(row);
        Assert.Equal(1, world.ForcedFetches);
        Assert.Contains("Não achei a capa", vm.Message);
        Assert.Contains("Trocar capa", vm.Message);

        world.StoreFinds = true;
        await vm.RefreshCoverCommand.ExecuteAsync(row);
        Assert.Equal(2, world.ForcedFetches);
        Assert.Contains("atualizada", vm.Message);
    }

    [Fact]
    public async Task RowFor_FindsManualGameByExe_AndStoreGameByName()
    {
        var steam = new LibraryGame(@"C:\Steam\rdr2", "Red Dead Redemption 2", "Steam", "steam://rungameid/1174180");
        var vm = new LibraryViewModel(() => [Cyber, steam], () => [], _ => null, () => { }, null);
        await vm.RefreshAsync();
        Assert.Equal("Cyberpunk 2077", vm.RowFor("cyberpunk2077", "Janela qualquer")!.Name);
        Assert.Equal("Red Dead Redemption 2", vm.RowFor("rdr2", "x", "red dead redemption 2")!.Name);
        Assert.Null(vm.RowFor("gta6port", "Americas"));
    }

    [Fact]
    public void PrivacyNote_SaysOnlyTheGameNameIsSent() =>
        Assert.Equal("As capas vêm da loja Steam; só o nome do jogo é consultado.", LibraryViewModel.CoverNote);
}
