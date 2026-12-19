using AfsBench.App.ViewModels;
using AfsBench.Core.Games;

namespace AfsBench.App.Tests;

/// <summary>Procura em pastas, chave do SteamGridDB, ligação do Histórico à Biblioteca e perfil sem engine chutada.</summary>
public sealed class LibraryDiscoveryTests
{
    private static LibraryViewModel Make(Func<CancellationToken, IReadOnlyList<LibraryGame>>? deep = null, Func<IReadOnlyList<LibraryGame>>? scan = null,
        Func<LibraryGame, IReadOnlyCollection<string>>? exes = null) =>
        new(scan ?? (() => [new LibraryGame(@"C:\Riot\LoL", "League of Legends", "Riot Games", @"C:\Riot\LoL\LeagueClient.exe")]),
            () => [], _ => null, () => { }, null)
        { DeepScan = deep, ExeNames = exes };

    [Fact]
    public async Task Rescan_RunsStoresThenFolders_AndShowsFoundGames()
    {
        var found = false;
        var vm = Make(deep: _ => { found = true; return [new LibraryGame(@"D:\G\X", "X", "Pasta", @"D:\G\X\x.exe")]; },
            scan: () => found ? [new LibraryGame(@"D:\G\X", "X", "Pasta", @"D:\G\X\x.exe")] : []);
        await vm.RescanCommand.ExecuteAsync(null);
        Assert.Single(vm.Games);
        Assert.False(vm.IsScanning);
        Assert.Contains("Achei 1 jogo", vm.Message);
    }

    [Fact]
    public async Task Folders_AddAndRemove_SaveAndRescan()
    {
        var folders = new List<FolderRow> { new(@"D:\Jogos", true) };
        var scans = 0;
        var vm = new LibraryViewModel(() => [], () => [], _ => null, () => { }, null)
        {
            DeepScan = _ => { scans++; return []; },
            LoadFolders = () => [.. folders],
            AddFolderSetting = d => folders.Add(new(d, false)),
            RemoveFolderSetting = f => folders.Remove(f),
            PickFolder = () => Task.FromResult<string?>(@"E:\Meus"),
        };
        vm.LoadSettings();
        Assert.Single(vm.Folders);
        await vm.AddFolderCommand.ExecuteAsync(null);
        Assert.Equal(2, vm.Folders.Count);
        Assert.Equal(1, scans);
        await vm.RemoveFolderCommand.ExecuteAsync(vm.Folders[1]);
        Assert.Single(vm.Folders);
        Assert.Equal(2, scans);
    }

    [Fact]
    public void GridKey_SavesOnChange_AndChangesPrivacyNote()
    {
        var saved = "";
        var vm = new LibraryViewModel(() => [], () => [], _ => null, () => { }, null) { LoadGridKey = () => "", SaveGridKey = k => saved = k };
        vm.LoadSettings();
        Assert.Equal(LibraryViewModel.CoverNote, vm.CoverNoteText);
        vm.GridKey = " abc ";
        Assert.Equal("abc", saved);
        Assert.Contains("SteamGridDB", vm.CoverNoteText);
    }

    [Fact]
    public async Task RowForPath_MatchesLeagueByExeAndByLooseName()
    {
        var vm = Make(exes: g => ["LeagueClient", "League of Legends"]);
        await vm.RefreshAsync();
        Assert.Equal("League of Legends", vm.RowForPath("LeagueClient", null, "x")!.Name);
        Assert.Equal("League of Legends", vm.RowForPath("League of Legends", null, "League of Legends (TM) Client")!.Name);
        Assert.Equal("League of Legends", vm.RowForPath("zzz", null, "League of Legends (TM) Client")!.Name);
        Assert.Null(vm.RowForPath("americas", null, "Americas"));
    }

    [Fact]
    public async Task RefreshAllCovers_RetriesGamesWithoutCover_WithForce()
    {
        var calls = new List<(string, bool)>();
        var vm = new LibraryViewModel(() => [new LibraryGame(@"C:\a", "A", "Pasta", @"C:\a\a.exe"), new LibraryGame(@"C:\b", "B", "Pasta", @"C:\b\b.exe")], () => [], _ => null, () => { }, null)
        {
            FetchCover = (g, force) => { calls.Add((g.Name, force)); return Task.FromResult(false); },
            NeedsCover = g => g.Name == "A",
        };
        await vm.RefreshAsync();
        await vm.RefreshAllCoversCommand.ExecuteAsync(null);
        Assert.Equal([("A", true)], calls);
    }

    private static LibraryViewModel NomeVm(IReadOnlyList<LibraryGame> games, Dictionary<string, string> names, List<string>? coverNames = null, Func<LibraryGame, LaunchProfile>? profile = null) =>
        new(() => games, () => [], _ => null, () => { }, null)
        {
            Names = () => names,
            SaveName = (k, n) => { if (n is null) names.Remove(k); else names[k] = n; },
            FetchCover = (g, _) => { coverNames?.Add(g.Name); return Task.FromResult(true); },
            GetProfile = profile ?? (_ => new LaunchProfile()), SaveProfile = (_, _) => { }, DetectStyle = _ => "generic",
        };

    [Fact]
    public async Task EditarNome_FicaNoPerfil_SalvaJuntoComOPerfil_BuscaACapaComONomeNovo_EVoltaAoOriginal()
    {
        var game = new LibraryGame(@"C:\g", "1111EA SPORTS FC 27-Insane Ram Zes", "Pasta", @"C:\g\fc.exe");
        var names = new Dictionary<string, string>();
        var coverNames = new List<string>();
        var vm = NomeVm([game], names, coverNames);
        await vm.RefreshAsync();
        vm.EditProfileCommand.Execute(vm.Games[0]);
        Assert.True(vm.IsRenaming);
        Assert.Equal("EA SPORTS FC 27-Insane Ram Zes", vm.CleanSuggestion);
        Assert.False(vm.HasCustomName);
        vm.RenameText = "EA SPORTS FC 27";
        await vm.SaveProfileCommand.ExecuteAsync(null);
        Assert.False(vm.IsRenaming);
        Assert.False(vm.IsEditing);
        Assert.Equal("EA SPORTS FC 27", vm.Games[0].Name);
        Assert.Equal(["EA SPORTS FC 27"], coverNames); // a capa foi procurada com o nome novo
        Assert.Equal("EA SPORTS FC 27", Assert.Single(names).Value);

        vm.EditProfileCommand.Execute(vm.Games[0]);
        Assert.True(vm.HasCustomName);
        await vm.ResetNameCommand.ExecuteAsync(null);
        Assert.Equal("1111EA SPORTS FC 27-Insane Ram Zes", vm.Games[0].Name);
        Assert.Empty(names);
    }

    [Fact]
    public async Task EditarNome_SemMudarNada_NaoMexeNoNomeNemBuscaCapa()
    {
        var game = new LibraryGame(@"C:\g", "Jogo", "Pasta", @"C:\g\g.exe");
        var names = new Dictionary<string, string>();
        var coverNames = new List<string>();
        var vm = NomeVm([game], names, coverNames);
        await vm.RefreshAsync();
        vm.EditProfileCommand.Execute(vm.Games[0]);
        await vm.SaveProfileCommand.ExecuteAsync(null);
        Assert.Empty(names);
        Assert.Empty(coverNames);
        Assert.False(vm.AiNameVisible);
    }

    [Fact]
    public async Task JogoIgualNaMesmaLoja_FicaUmaVezSo_ComPerfilTemPrioridade_ELojasDiferentesFicam()
    {
        var a = new LibraryGame(@"C:\a", "EA SPORTS FC 27", "Pasta", @"C:\a\fc.exe");
        var b = new LibraryGame(@"C:\b", "EA SPORTS FC 27-Insane", "Pasta", @"C:\b\fc.exe");
        var steam = new LibraryGame(@"C:\c", "EA SPORTS FC 27", "Steam", "steam://rungameid/4080220");
        var names = new Dictionary<string, string> { [LaunchProfile.KeyOf(b)] = "ea sports fc 27" };
        var vm = NomeVm([a, b, steam], names, null, g => g.InstallDir == b.InstallDir ? new LaunchProfile { HighPerfPlan = true } : new LaunchProfile());
        await vm.RefreshAsync();
        Assert.Equal(2, vm.Games.Count);                       // Pasta (uma só) + Steam
        Assert.Contains(vm.Games, r => r.Game.InstallDir == b.InstallDir);           // a que tem perfil foi a escolhida
        Assert.DoesNotContain(vm.Games, r => r.Game.InstallDir == a.InstallDir);
    }

    [Fact]
    public async Task TirarDaBiblioteca_EscondeOItem_ContaOsEscondidos_ETrazDeVolta()
    {
        var jogo = new LibraryGame(@"C:\j", "Jogo", "Pasta", @"C:\j\j.exe");
        var lixo = new LibraryGame(@"C:\u", "Utilitário", "Pasta", @"C:\u\u.exe");
        var hidden = new List<string>();
        var vm = new LibraryViewModel(() => [jogo, lixo], () => [], _ => null, () => { }, null)
        {
            Hidden = () => hidden, SaveHidden = k => { hidden.Clear(); hidden.AddRange(k); },
            GetProfile = _ => new LaunchProfile(), SaveProfile = (_, _) => { }, DetectStyle = _ => "generic",
        };
        await vm.RefreshAsync();
        Assert.Equal(2, vm.Games.Count);
        vm.EditProfileCommand.Execute(vm.Games.First(r => r.Game.InstallDir == lixo.InstallDir));
        await vm.HideGameCommand.ExecuteAsync(null);
        Assert.Single(vm.Games);
        Assert.Equal("Jogo", vm.Games[0].Name);
        Assert.Equal(1, vm.HiddenCount);
        Assert.True(vm.HasHidden);
        Assert.Contains("1 item", vm.HiddenText);
        await vm.ShowHiddenCommand.ExecuteAsync(null);
        Assert.Equal(2, vm.Games.Count);
        Assert.False(vm.HasHidden);
    }

    [Fact]
    public async Task ProfileEditor_ShowsEngineGroupsOnlyWhenDetectedOrChosen()
    {
        var game = new LibraryGame(@"C:\g", "G", "Pasta", @"C:\g\g.exe");
        var vm = new LibraryViewModel(() => [game], () => [], _ => null, () => { }, null)
        {
            GetProfile = _ => new LaunchProfile(), SaveProfile = (_, _) => { }, DetectStyle = _ => "generic",
        };
        await vm.RefreshAsync();
        vm.EditProfileCommand.Execute(vm.Games[0]);
        var ed = vm.Editor!;
        Assert.Empty(ed.PresetGroups);
        Assert.False(ed.HasPresets);
        Assert.Equal("Opcional. Só mexa se souber o que o jogo aceita; cada jogo entende argumentos diferentes.", ed.NoteText);
        ed.Style = LaunchProfileEditor.StyleChoices.Single(c => c.Value == "unity");
        Assert.Contains(ed.PresetGroups, g => g.Title == "Unity");
        Assert.DoesNotContain(ed.PresetGroups, g => g.Title.StartsWith("Valve"));
        ed.Style = LaunchProfileEditor.StyleChoices.Single(c => c.Value == "auto");
        Assert.Empty(ed.PresetGroups);
        // Perfil nunca mexido: abre do jeito de sempre.
        Assert.True(ed.ToProfile().IsDefault);
    }
}
