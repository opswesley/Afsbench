using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Imagem do jogo: a capa da loja (vertical) ou o ícone do .exe ampliado.</summary>
public sealed record GameArtImage(Avalonia.Media.IImage Image, bool IsCover);

/// <summary>
/// Uma capa da grade. A imagem (<see cref="Art"/>) só existe enquanto o cartão está na tela: a grade virtualizada a
/// pede ao mostrar o cartão e solta ao tirar (ver <see cref="LibraryViewModel.CardShown"/>).
/// </summary>
public sealed class LibraryRow(LibraryGame Game, string Measured, bool HasProfile = false, GameArtImage? Art = null, int? Fps = null) : ObservableObject
{
    public LibraryGame Game { get; } = Game;
    public string Measured { get; } = Measured;
    public bool HasProfile { get; } = HasProfile;
    public int? Fps { get; } = Fps;

    /// <summary>Imagem do jogo agora (null = ainda não carregou, saiu da tela ou o jogo não tem).</summary>
    public GameArtImage? Art
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
                OnPropertyChanged(string.Empty);
        }
    } = Art;

    /// <summary>"284 FPS" no canto da capa (média das partidas medidas); null = ainda não medido.</summary>
    public string? FpsText => Fps is { } f ? $"{f} FPS" : null;
    public bool HasFps => Fps is not null;
    public Avalonia.Media.IImage? Cover => Art is { IsCover: true } a ? a.Image : null;
    public Avalonia.Media.IImage? Icon => Art is { IsCover: false } a ? a.Image : null;
    public bool HasCover => Art is { IsCover: true };
    public bool HasIcon => Art is { IsCover: false };
    public bool NoArt => Art is null;
    /// <summary>Letra grande quando não tem imagem nenhuma.</summary>
    public string Initial => Name.FirstOrDefault(char.IsLetterOrDigit) is var c && c != default ? char.ToUpperInvariant(c).ToString() : "?";

    public string Name => Game.Name;
    public string Store => Game.Store;

    public const string ManualStore = "Adicionado por você";
    public bool IsManual => Game.Manual;
}

/// <summary>A última "capa" da grade: o atalho para adicionar um jogo (o .exe).</summary>
public sealed record LibraryAddTile
{
    public static LibraryAddTile Instance { get; } = new();
}

/// <summary>
/// Biblioteca: os jogos instalados nas lojas (Steam, Epic, GOG, Ubisoft), com o FPS que o AfsBench já mediu em cada um,
/// e o botão JOGAR (pela loja, como usuário comum). Antes de abrir, pode ligar o overlay e o modo jogo.
/// </summary>
public sealed partial class LibraryViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly Func<IReadOnlyList<LibraryGame>> scan;
    private readonly Func<IReadOnlyList<GameSessionRecord>> sessions;
    private readonly Func<LibraryGame, string?> launch;
    private readonly Action enableOverlay;
    private readonly Func<Task>? turnOnGameMode;
    private List<LibraryRow> all = [];

    public LibraryViewModel(Func<IReadOnlyList<LibraryGame>> scan, Func<IReadOnlyList<GameSessionRecord>> sessions,
        Func<LibraryGame, string?> launch, Action enableOverlay, Func<Task>? turnOnGameMode)
    {
        this.scan = scan;
        this.sessions = sessions;
        this.launch = launch;
        this.enableOverlay = enableOverlay;
        this.turnOnGameMode = turnOnGameMode;
    }

    /// <summary>Abre a janela para escolher o arquivo do jogo; null se cancelou.</summary>
    public Func<Task<string?>>? PickGameFile { get; init; }
    /// <summary>Salva (nome, arquivo, loja) entre os jogos adicionados à mão.</summary>
    public Action<string, string, string?>? AddManual { get; init; }
    /// <summary>Tira um jogo adicionado à mão (pelo arquivo).</summary>
    public Action<string>? RemoveManual { get; init; }

    public bool CanAdd => PickGameFile is not null && AddManual is not null;

    /// <summary>Perfil salvo do jogo (o padrão quando não tem).</summary>
    public Func<LibraryGame, LaunchProfile>? GetProfile { get; init; }
    /// <summary>Salva o perfil do jogo (o padrão apaga) e já acerta a placa e a tela cheia no .exe.</summary>
    public Action<LibraryGame, LaunchProfile>? SaveProfile { get; init; }
    /// <summary>Abre o jogo com o perfil: o motivo de não ter aberto (null = abriu) e avisos.</summary>
    public Func<LibraryGame, LaunchProfile, (string? Error, IReadOnlyList<string> Notes)>? LaunchWithProfile { get; init; }
    /// <summary>Acompanha o jogo depois de aberto (prioridade, voltar o plano de energia, fechar auxiliares).</summary>
    public Func<LibraryGame, LaunchProfile, Action<string>, Task>? Watch { get; init; }
    /// <summary>Escolhe o .exe de um programa auxiliar; null se cancelou.</summary>
    public Func<Task<string?>>? PickHelperFile { get; init; }

    public bool CanProfile => GetProfile is not null && SaveProfile is not null;

    /// <summary>Carrega a imagem do jogo (roda fora da tela); null = sem imagem. Montado no App.</summary>
    public Func<LibraryGame, GameArtImage?>? LoadArt { get; init; }
    private readonly Dictionary<string, GameArtImage> art = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> artFailedAt = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan ArtRetryAfter = TimeSpan.FromMinutes(2);
    private bool refreshAgain;

    /// <summary>Perfil sendo editado (null = editor fechado).</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsEditing))] public partial LaunchProfileEditor? Editor { get; private set; }
    public bool IsEditing => Editor is not null;

    [ObservableProperty] public partial string NewGameName { get; set; } = "";
    [ObservableProperty] public partial string NewGameStore { get; set; } = "";
    /// <summary>Arquivo escolhido ou arrastado, esperando confirmar o nome e a loja.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasPending))] public partial string? PendingFile { get; private set; }
    public bool HasPending => PendingFile is not null;

    /// <summary>Sugestões para "de onde veio" (dá para escrever outra coisa).</summary>
    public IReadOnlyList<string> StoreSuggestions { get; } =
        ["Steam (não oficial)", "Original de outra região", "Launcher de mod", "Portátil", "Emulador", "Outro launcher"];

    /// <summary>Arquivos soltos na janela: o primeiro jogo vira o formulário para conferir nome e loja.</summary>
    public void Drop(IEnumerable<string> files)
    {
        var file = files.FirstOrDefault(f => Path.GetExtension(f).ToLowerInvariant() is ".exe" or ".jar" or ".lnk" or ".url");
        if (file is null)
        {
            Message = "Solte o .exe do jogo (ou do launcher, .jar ou atalho).";
            return;
        }
        Prepare(file);
    }

    private void Prepare(string file)
    {
        PendingFile = file;
        NewGameName = NameFromFile(file);
        NewGameStore = "";
        Message = null;
    }

    public ObservableCollection<LibraryRow> Games { get; } = [];
    /// <summary>O que a grade desenha: as capas de Games e, no fim, o "Adicionar jogo" (quando dá para adicionar).</summary>
    public ObservableCollection<object> Tiles { get; } = [];

    public const string AllStores = "Todas";
    /// <summary>Filtros por loja: Todas, as lojas que aparecem na lista e "Adicionados por você".</summary>
    public ObservableCollection<string> StoreOptions { get; } = [AllStores];
    private bool rebuildingStores;
    public bool CanGameMode => turnOnGameMode is not null;

    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial bool WithOverlay { get; set; } = true;
    [ObservableProperty] public partial bool WithGameMode { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }

    /// <summary>Loja escolhida no filtro (Todas = sem filtro).</summary>
    [ObservableProperty] public partial string StoreFilter { get; set; } = AllStores;

    partial void OnSearchChanged(string value) => Filter();

    partial void OnStoreFilterChanged(string value)
    {
        if (rebuildingStores)
            return;
        if (value is null)
        {
            // A caixa de escolha solta a seleção ao trocar a lista; volta para Todas.
            StoreFilter = AllStores;
            return;
        }
        Filter();
    }

    private bool StoreMatches(LibraryRow r) =>
        StoreFilter == AllStores
        || (StoreFilter == LibraryRow.ManualStore ? r.IsManual : !r.IsManual && string.Equals(r.Store, StoreFilter, StringComparison.CurrentCultureIgnoreCase));

    private void RefreshStoreOptions()
    {
        var wanted = new List<string> { AllStores };
        wanted.AddRange(all.Where(r => !r.IsManual).Select(r => r.Store).Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase));
        if (all.Any(r => r.IsManual))
            wanted.Add(LibraryRow.ManualStore);
        if (wanted.SequenceEqual(StoreOptions))
            return;
        var keep = wanted.Contains(StoreFilter) ? StoreFilter : AllStores;
        rebuildingStores = true;
        try
        {
            StoreOptions.Clear();
            foreach (var w in wanted)
                StoreOptions.Add(w);
            StoreFilter = keep;
        }
        finally { rebuildingStores = false; }
        OnPropertyChanged(nameof(StoreFilter));
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (IsBusy)
        {
            // Pedido no meio de uma leitura (ex.: jogo adicionado): repete ao terminar.
            refreshAgain = true;
            return;
        }
        await ScreenOperation.RunAsync(async () =>
        {
            do
            {
                refreshAgain = false;
                var (games, played) = await Task.Run(() => (scan(), sessions()));
                all = [.. games
                    .GroupBy(g => g.InstallDir, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                    .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(g => new LibraryRow(g, Measured(g, played), GetProfile?.Invoke(g) is { IsDefault: false }, Fps: AverageFps(g, played)))];
                RefreshStoreOptions();
                Filter();
                Message = all.Count == 0 ? "Nenhum jogo encontrado na Steam, Epic, GOG, Ubisoft Connect ou Riot." : null;
            } while (refreshAgain);
        }, m => Message = m, "atualizar a biblioteca", b => IsBusy = b);
    }

    /// <summary>JOGAR de novo no mesmo jogo antes disso é ignorado (clique duplo abria o jogo duas vezes).</summary>
    public static readonly TimeSpan PlayAgainAfter = TimeSpan.FromSeconds(5);

    private readonly Dictionary<string, DateTime> lastPlay = [];

    /// <summary>Relógio do "acabou de abrir" (os testes trocam).</summary>
    public Func<DateTime> Now { get; init; } = () => DateTime.UtcNow;

    [RelayCommand]
    private async Task PlayAsync(LibraryRow row)
    {
        var key = LaunchProfile.KeyOf(row.Game);
        var now = Now();
        if (lastPlay.TryGetValue(key, out var at) && now - at < PlayAgainAfter)
            return;
        lastPlay[key] = now;
        if (WithGameMode && turnOnGameMode is not null)
            await turnOnGameMode();
        var profile = GetProfile?.Invoke(row.Game) ?? new LaunchProfile();
        var (error, notes) = LaunchWithProfile is not null && !profile.IsDefault
            ? LaunchWithProfile(row.Game, profile)
            : (launch(row.Game), []);
        if (error is not null)
        {
            Message = $"Não deu para abrir {row.Name}: {error}.";
            return;
        }
        // Só liga o overlay depois que o jogo abriu de fato.
        if (WithOverlay)
            enableOverlay();
        Message = $"Abrindo {row.Name}" + (row.Game.LaunchUri is { } u && u.Contains("://") ? $" pela {row.Store}" : "")
                  + (profile.IsDefault ? "" : " com o perfil") + "..." + string.Concat(notes.Select(n => $" Aviso: {n}."));
        // Só acompanha quando tem o que fazer depois de abrir.
        if (Watch is not null && (profile.Priority != "normal" || profile.HighPerfPlan || profile.Helpers.Any(h => h.CloseWithGame)))
            _ = WatchQuietly(row.Game, profile);
    }

    /// <summary>Acompanha sem segurar o botão JOGAR (dá para abrir outro jogo enquanto este roda).</summary>
    private async Task WatchQuietly(LibraryGame game, LaunchProfile profile)
    {
        try { await Watch!(game, profile, s => Message = s); }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            Message = $"Parei de acompanhar o {game.Name}: {ex.Message}";
        }
    }

    [RelayCommand]
    private void EditProfile(LibraryRow row)
    {
        if (GetProfile is null)
            return;
        Editor = new LaunchProfileEditor(row, GetProfile(row.Game));
    }

    [RelayCommand]
    private void CloseProfile() => Editor = null;

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        if (Editor is not { } ed || SaveProfile is null)
            return;
        if (ed.ExtraError is not null)
        {
            Message = "Os extras têm algo que não é opção de jogo: " + ed.ExtraError;
            return;
        }
        var profile = ed.ToProfile();
        try { SaveProfile(ed.Row.Game, profile); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = "Não deu para salvar o perfil agora. Tente de novo.";
            return;
        }
        Editor = null;
        await RefreshAsync();
        Message = profile.IsDefault
            ? $"{ed.Row.Name} volta a abrir do jeito normal."
            : $"Perfil de {ed.Row.Name} salvo. Vale no próximo Jogar.";
    }

    [RelayCommand]
    private async Task ResetProfileAsync()
    {
        if (Editor is not { } ed || SaveProfile is null)
            return;
        try { SaveProfile(ed.Row.Game, new LaunchProfile()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não deu para salvar agora."; return; }
        Editor = null;
        await RefreshAsync();
        Message = $"{ed.Row.Name} volta a abrir do jeito normal (placa e tela cheia do Windows voltaram também).";
    }

    [RelayCommand]
    private async Task AddHelperAsync()
    {
        if (Editor is { } ed && PickHelperFile is not null && await PickHelperFile() is { } file)
            ed.AddHelper(file);
    }

    [RelayCommand]
    private async Task PickAsync()
    {
        if (PickGameFile is not null && await PickGameFile() is { } file)
            Prepare(file);
    }

    [RelayCommand]
    private void CancelAdd() => PendingFile = null;

    [RelayCommand]
    private async Task AddAsync()
    {
        if (AddManual is null || PendingFile is not { } file)
            return;
        var name = NewGameName.Trim().Length > 0 ? NewGameName.Trim() : NameFromFile(file);
        try
        {
            AddManual(name, file, string.IsNullOrWhiteSpace(NewGameStore) ? null : NewGameStore.Trim());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = "Não deu para salvar o jogo agora. Tente de novo.";
            return;
        }
        NewGameName = "";
        NewGameStore = "";
        PendingFile = null;
        await RefreshAsync();
        Message = $"{name} adicionado. Quando jogar com o AfsBench aberto, o FPS aparece aqui.";
    }

    [RelayCommand]
    private async Task RemoveAsync(LibraryRow row)
    {
        if (!row.IsManual || RemoveManual is null || row.Game.LaunchUri is not { } file)
            return;
        try { RemoveManual(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não deu para remover agora."; return; }
        if (Editor?.Row.Game == row.Game)
            Editor = null;
        await RefreshAsync();
        Message = $"{row.Name} saiu da Biblioteca (o jogo continua no PC).";
    }

    /// <summary>
    /// Imagem do jogo com este nome da Biblioteca (para a faixa de Jogos > Agora e as capas do FPS esperado); null se
    /// o jogo não está na Biblioteca ou não tem imagem. Abre na hora se ainda não estava na memória (poucos jogos).
    /// </summary>
    public GameArtImage? ArtFor(string gameName)
    {
        var row = all.FirstOrDefault(r => string.Equals(r.Name, gameName, StringComparison.CurrentCultureIgnoreCase));
        if (row is null || LoadArt is null)
            return row?.Art;
        var key = LaunchProfile.KeyOf(row.Game);
        if (art.TryGetValue(key, out var cached))
        {
            Touch(key);
            return cached;
        }
        if (artFailedAt.TryGetValue(key, out var failed) && DateTime.UtcNow - failed < ArtRetryAfter)
            return null;
        var img = SafeArt(row.Game);
        Remember(key, img);
        return img;
    }

    // ---- Imagens sob demanda: só as capas que aparecem na tela ficam abertas (mais um punhado recente) ----

    /// <summary>Quantas imagens ficam na memória além das que estão na tela (voltar a rolar não lê o disco de novo).</summary>
    internal const int ArtCacheExtra = 24;
    private readonly HashSet<LibraryRow> shown = [];
    private readonly List<string> artOrder = []; // da mais antiga para a mais recente

    /// <summary>Quantos cartões estão na tela agora (existe para os testes).</summary>
    internal int ShownCount => shown.Count;

    /// <summary>Quantas imagens estão guardadas na memória agora (existe para os testes).</summary>
    internal int CachedArtCount => art.Count(a => a.Value is not null);

    /// <summary>A grade criou o cartão deste jogo (entrou na tela): abre a imagem, fora da thread da tela.</summary>
    public void CardShown(LibraryRow row)
    {
        shown.Add(row);
        _ = LoadRowArtAsync(row);
    }

    /// <summary>O cartão saiu da tela: solta a imagem (ela fica só no pequeno guardado recente).</summary>
    public void CardHidden(LibraryRow row)
    {
        shown.Remove(row);
        row.Art = null;
    }

    private async Task LoadRowArtAsync(LibraryRow row)
    {
        if (LoadArt is null)
            return;
        var key = LaunchProfile.KeyOf(row.Game);
        if (art.TryGetValue(key, out var cached))
            Touch(key);
        else if (artFailedAt.TryGetValue(key, out var failed) && DateTime.UtcNow - failed < ArtRetryAfter)
            return;
        else
        {
            cached = await Task.Run(() => SafeArt(row.Game));
            Remember(key, cached);
        }
        if (cached is not null && shown.Contains(row))
            row.Art = cached;
    }

    private void Touch(string key)
    {
        artOrder.Remove(key);
        artOrder.Add(key);
    }

    private void Remember(string key, GameArtImage? img)
    {
        if (img is null)
        {
            artFailedAt[key] = DateTime.UtcNow; // tenta de novo mais tarde
            return;
        }
        artFailedAt.Remove(key);
        art[key] = img;
        Touch(key);
        if (art.Count <= shown.Count + ArtCacheExtra)
            return;
        // Solta as mais antigas que não estão na tela.
        var visible = shown.Select(r => LaunchProfile.KeyOf(r.Game)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var old in artOrder.ToList())
        {
            if (art.Count <= shown.Count + ArtCacheExtra)
                break;
            if (visible.Contains(old))
                continue;
            art.Remove(old);
            artOrder.Remove(old);
        }
    }

    private GameArtImage? SafeArt(LibraryGame g)
    {
        try { return LoadArt!(g); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
                                       or ArgumentException or System.Runtime.InteropServices.COMException) { return null; }
    }

    /// <summary>"D:\Jogos\Hollow Knight\hollow_knight.exe" vira "Hollow Knight" (o nome da pasta costuma ser o do jogo).</summary>
    public static string NameFromFile(string file)
    {
        var dir = Path.GetFileName(Path.GetDirectoryName(file) ?? "");
        string[] generic = ["bin", "bin64", "win64", "x64", "binaries", "game", "release"];
        return dir.Length > 0 && !generic.Contains(dir, StringComparer.OrdinalIgnoreCase)
            ? dir
            : Path.GetFileNameWithoutExtension(file);
    }

    private void Filter()
    {
        Games.Clear();
        foreach (var r in all.Where(r => StoreMatches(r) && (Search.Length == 0 || r.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase))))
            Games.Add(r);
        Tiles.Clear();
        foreach (var r in Games)
            Tiles.Add(r);
        if (CanAdd)
            Tiles.Add(LibraryAddTile.Instance);
    }

    /// <summary>FPS médio das partidas medidas do jogo (ponderado pelo tempo medido); null = nenhuma.</summary>
    private static int? AverageFps(LibraryGame g, IReadOnlyList<GameSessionRecord> played)
    {
        var mine = played.Where(s => s.Game.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (mine.Count == 0)
            return null;
        var secs = mine.Sum(s => s.Fps.Measured.TotalSeconds);
        var avg = secs > 0 ? mine.Sum(s => s.Fps.Average * s.Fps.Measured.TotalSeconds) / secs : mine.Average(s => s.Fps.Average);
        return (int)Math.Round(avg);
    }

    /// <summary>"3 partidas, média de 58 FPS, última em 18/11" (o nome do jogo nas partidas vem da própria loja).</summary>
    private static string Measured(LibraryGame g, IReadOnlyList<GameSessionRecord> played)
    {
        var mine = played.Where(s => s.Game.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (mine.Count == 0)
            return "Ainda não medido pelo AfsBench";
        var secs = mine.Sum(s => s.Fps.Measured.TotalSeconds);
        var avg = secs > 0 ? mine.Sum(s => s.Fps.Average * s.Fps.Measured.TotalSeconds) / secs : mine.Average(s => s.Fps.Average);
        var last = mine.Max(s => s.StartedAt).ToLocalTime();
        return $"{mine.Count} {(mine.Count == 1 ? "partida" : "partidas")}, média de {Math.Round(avg).ToString("0", PtBr)} FPS, última em {last:dd/MM}";
    }
}
