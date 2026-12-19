using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Imagem do jogo: a capa (da loja ou escolhida pelo usuário) ou o ícone do .exe, com a cor dominante dele para a capa gerada.
/// <paramref name="Transparent"/>: PNG com fundo transparente (logo): aparece inteiro, centralizado sobre o degradê, sem cortar.
/// </summary>
public sealed record GameArtImage(Avalonia.Media.IImage Image, bool IsCover, Rgb? Accent = null, bool Transparent = false);

/// <summary>Pasta de jogos da lista da Biblioteca (padrão de cada unidade ou posta pelo usuário).</summary>
public sealed record FolderRow(string Path, bool IsDefault)
{
    public string Kind => IsDefault ? "padrão" : "sua";
}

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
    public bool HasCover => Art is { IsCover: true, Transparent: false };
    /// <summary>Capa com transparência (logo): mostrada inteira sobre a capa gerada.</summary>
    public bool HasLogo => Art is { IsCover: true, Transparent: true };
    public bool HasIcon => Art is { IsCover: false };
    public bool NoArt => Art is null;
    /// <summary>Sem capa de verdade: o cartão mostra a capa gerada (cor do ícone ou do nome, o nome grande e o ícone no meio).</summary>
    public bool ShowGenerated => Art is not { IsCover: true, Transparent: false };
    /// <summary>O nome grande da capa gerada (o logo já diz o nome).</summary>
    public bool ShowGeneratedName => !HasLogo;
    /// <summary>Fundo da capa gerada: degradê da cor dominante do ícone (ou, sem ícone, uma cor fixa pelo nome).</summary>
    public Avalonia.Media.IBrush Backdrop => CoverBrushes.Gradient(Art?.Accent ?? CoverColors.FromName(Name));
    /// <summary>Letra grande quando não tem imagem nenhuma.</summary>
    public string Initial => Name.FirstOrDefault(char.IsLetterOrDigit) is var c && c != default ? char.ToUpperInvariant(c).ToString() : "?";

    /// <summary>O usuário escolheu uma imagem para este jogo (aparece "Remover capa").</summary>
    public bool HasCustomCover
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
                OnPropertyChanged(nameof(HasCustomCover));
        }
    }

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

    /// <summary>Engine pela pasta do jogo ("generic" = nenhuma reconhecida). Montado no App.</summary>
    public Func<LibraryGame, string>? DetectStyle { get; init; }

    public bool CanProfile => GetProfile is not null && SaveProfile is not null;

    /// <summary>Carrega a imagem do jogo (roda fora da tela); null = sem imagem. Montado no App.</summary>
    public Func<LibraryGame, GameArtImage?>? LoadArt { get; init; }
    /// <summary>
    /// Procura a capa na loja em segundo plano (jogo, forçar): true = tem capa nova para mostrar. Sem internet ou sem
    /// resultado devolve false sem barulho. Montado no App.
    /// </summary>
    public Func<LibraryGame, bool, Task<bool>>? FetchCover { get; init; }

    // ---- Editar o nome do jogo (cópias não oficiais vêm com nome sujo): vale só na biblioteca e na busca da capa ----

    /// <summary>Nomes escolhidos pelo usuário (chave do jogo -> nome). Montado no App.</summary>
    public Func<IReadOnlyDictionary<string, string>>? Names { get; init; }

    /// <summary>Guarda (ou, com null, apaga) o nome escolhido para um jogo.</summary>
    public Action<string, string?>? SaveName { get; init; }

    /// <summary>Itens que o usuário tirou da biblioteca (chaves). Montado no App.</summary>
    public Func<IReadOnlyList<string>>? Hidden { get; init; }

    /// <summary>Guarda a lista de itens tirados da biblioteca. Montado no App.</summary>
    public Action<IReadOnlyList<string>>? SaveHidden { get; init; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasHidden), nameof(HiddenText))] public partial int HiddenCount { get; private set; }
    public bool HasHidden => HiddenCount > 0;
    public string HiddenText => HiddenCount == 1 ? "1 item que você tirou da biblioteca" : $"{HiddenCount} itens que você tirou da biblioteca";

    /// <summary>Tira da biblioteca um item que não é jogo (o programa continua no PC; dá para trazer de volta).</summary>
    [RelayCommand]
    private async Task HideGameAsync()
    {
        if (Editor is not { } ed || SaveHidden is null)
            return;
        var key = LaunchProfile.KeyOf(ed.Row.Game);
        SaveHidden([.. (Hidden?.Invoke() ?? []).Where(k => !string.Equals(k, key, StringComparison.OrdinalIgnoreCase)), key]);
        Editor = null;
        Renaming = null;
        await RefreshNowAsync();
        Message = $"{ed.Row.Name} saiu da biblioteca (o programa continua no PC). Para trazer de volta, use o aviso de itens tirados.";
    }

    [RelayCommand]
    private async Task ShowHiddenAsync()
    {
        if (SaveHidden is null)
            return;
        SaveHidden([]);
        await RefreshNowAsync();
        Message = "Os itens que você tinha tirado voltaram para a biblioteca.";
    }

    /// <summary>A IA (opcional): só aparece o botão "achar o nome com IA" quando ela está ligada nos Ajustes.</summary>
    public AfsBench.Core.Ai.AiService? Ai { get; init; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsRenaming), nameof(CleanSuggestion), nameof(HasCleanSuggestion), nameof(AiNameVisible), nameof(HasCustomName))]
    public partial LibraryRow? Renaming { get; private set; }

    [ObservableProperty] public partial string RenameText { get; set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasAiSuggestion))] public partial string? AiSuggestion { get; private set; }
    [ObservableProperty] public partial bool AiNameBusy { get; private set; }

    public bool IsRenaming => Renaming is not null;

    /// <summary>O jogo já tem um nome escolhido por você (aparece o "Voltar ao nome original").</summary>
    public bool HasCustomName => Renaming is { } r && Names?.Invoke().ContainsKey(LaunchProfile.KeyOf(r.Game)) == true;
    public string? CleanSuggestion => Renaming is { } r && GameTitleCleaner.Clean(r.Name) is var c && !string.Equals(c, r.Name, StringComparison.Ordinal) ? c : null;
    public bool HasCleanSuggestion => CleanSuggestion is not null;
    public bool HasAiSuggestion => AiSuggestion is not null;
    public bool AiNameVisible => Renaming is not null && Ai?.Enabled == true;

    [RelayCommand]
    private void UseSuggestion(string? name)
    {
        if (!string.IsNullOrWhiteSpace(name))
            RenameText = name;
    }

    [RelayCommand]
    private async Task ResetNameAsync()
    {
        if (Renaming is not { } row || SaveName is null)
            return;
        SaveName(LaunchProfile.KeyOf(row.Game), null);
        Renaming = null;
        Editor = null;
        await RefreshNowAsync();
        Message = "O nome voltou ao que o AfsBench achou na pasta.";
    }

    /// <summary>Pede à IA o nome oficial (só com a IA ligada). Ela só sugere: quem aplica é o usuário, e a capa só vale se a loja confirmar o nome.</summary>
    [RelayCommand]
    private async Task AskAiNameAsync()
    {
        if (Renaming is not { } row || Ai is not { Enabled: true } ai || AiNameBusy)
            return;
        AiNameBusy = true;
        AiSuggestion = null;
        try
        {
            var reply = await ai.AskAsync(AiGameName.System, AiGameName.Prompt(row.Name), CancellationToken.None);
            if (!reply.Ok)
                Message = reply.Error;
            else if (AiGameName.Parse(reply.Text) is { } name)
                AiSuggestion = name;
            else
                Message = "A IA não teve certeza de qual jogo é. Escreva o nome você mesmo.";
        }
        finally
        {
            AiNameBusy = false;
        }
    }
    /// <summary>Abre a janela para escolher a imagem da capa (png, jpg, webp); null se cancelou.</summary>
    public Func<Task<string?>>? PickCoverFile { get; init; }
    /// <summary>Guarda a imagem escolhida como capa do jogo; false se não é uma imagem aceita.</summary>
    public Func<LibraryGame, string, bool>? SetCover { get; init; }
    /// <summary>Tira a imagem escolhida pelo usuário.</summary>
    public Action<LibraryGame>? ClearCover { get; init; }
    /// <summary>O jogo tem uma imagem escolhida pelo usuário?</summary>
    public Func<LibraryGame, bool>? HasUserCover { get; init; }

    public bool CanCover => PickCoverFile is not null && SetCover is not null;

    /// <summary>Nota de privacidade mostrada na Biblioteca (sem a chave do SteamGridDB).</summary>
    public const string CoverNote = "As capas vêm da loja Steam; só o nome do jogo é consultado.";

    /// <summary>Nota com a chave do SteamGridDB posta: ele também é consultado, só com o nome do jogo.</summary>
    public const string CoverNoteGrid = "As capas vêm da loja Steam e, com a sua chave, do SteamGridDB; só o nome do jogo é consultado.";

    public string CoverNoteText => HasGridKey ? CoverNoteGrid : CoverNote;

    // ---- Configurações da Biblioteca: pastas de jogos, chave do SteamGridDB, atualizar capas ----

    /// <summary>Chave do SteamGridDB guardada (vazia = desligado). Montado no App.</summary>
    public Func<string>? LoadGridKey { get; init; }
    public Action<string>? SaveGridKey { get; init; }

    /// <summary>Texto da chave na tela; salva sozinho ao mudar (só neste PC).</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasGridKey), nameof(CoverNoteText))] public partial string GridKey { get; set; } = "";

    public bool HasGridKey => !string.IsNullOrWhiteSpace(GridKey);

    partial void OnGridKeyChanged(string value)
    {
        if (loadingSettings)
            return;
        try { SaveGridKey?.Invoke(value.Trim()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não deu para salvar a chave agora."; }
    }

    private bool loadingSettings;

    /// <summary>Pastas de jogos na lista: (caminho, é padrão). Montado no App.</summary>
    public Func<IReadOnlyList<FolderRow>>? LoadFolders { get; init; }
    public Action<string>? AddFolderSetting { get; init; }
    public Action<FolderRow>? RemoveFolderSetting { get; init; }
    public Func<Task<string?>>? PickFolder { get; init; }

    public ObservableCollection<FolderRow> Folders { get; } = [];
    public bool CanFolders => LoadFolders is not null && AddFolderSetting is not null;

    /// <summary>Procura jogos nas pastas, em segundo plano e cancelável (acha o que as lojas não listam). Montado no App.</summary>
    public Func<CancellationToken, IReadOnlyList<LibraryGame>>? DeepScan { get; init; }

    /// <summary>Quais jogos ainda não têm capa de verdade (nem a escolhida, nem a da Steam, nem a baixada). Montado no App.</summary>
    public Func<LibraryGame, bool>? NeedsCover { get; init; }

    [ObservableProperty] public partial bool IsScanning { get; private set; }

    private CancellationTokenSource? scanCts;

    /// <summary>Carrega a chave e as pastas guardadas na tela (ao abrir o app e depois de mudar).</summary>
    public void LoadSettings()
    {
        loadingSettings = true;
        try { GridKey = LoadGridKey?.Invoke() ?? ""; }
        finally { loadingSettings = false; }
        ReloadFolders();
    }

    private void ReloadFolders()
    {
        if (LoadFolders is null)
            return;
        Folders.Clear();
        foreach (var f in LoadFolders())
            Folders.Add(f);
    }

    /// <summary>
    /// Procura jogos nas pastas de jogos e junta os achados à lista. Uma nova procura cancela a anterior. Nunca trava a
    /// tela: a leitura dos arquivos roda fora dela.
    /// </summary>
    public async Task DeepScanAsync()
    {
        if (DeepScan is null)
            return;
        scanCts?.Cancel();
        var cts = scanCts = new CancellationTokenSource();
        IsScanning = true;
        try
        {
            var found = await Task.Run(() => DeepScan(cts.Token), CancellationToken.None);
            if (cts.IsCancellationRequested)
                return;
            await RefreshAsync();
            if (found.Count > 0)
                Message = $"Achei {found.Count} {(found.Count == 1 ? "jogo" : "jogos")} nas pastas de jogos.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Message = "Não deu para olhar as pastas agora. Tente de novo.";
        }
        finally
        {
            if (ReferenceEquals(scanCts, cts))
            {
                IsScanning = false;
                scanCts = null;
            }
        }
    }

    /// <summary>Botão "Procurar jogos de novo": lojas primeiro (rápido) e depois as pastas.</summary>
    [RelayCommand]
    public async Task RescanAsync()
    {
        await RefreshAsync();
        await DeepScanAsync();
    }

    [RelayCommand]
    private async Task AddFolderAsync()
    {
        if (AddFolderSetting is null || PickFolder is null || await PickFolder() is not { } dir)
            return;
        try { AddFolderSetting(dir); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não deu para salvar a pasta agora."; return; }
        ReloadFolders();
        await DeepScanAsync();
    }

    [RelayCommand]
    private async Task RemoveFolderAsync(FolderRow folder)
    {
        if (RemoveFolderSetting is null)
            return;
        try { RemoveFolderSetting(folder); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não deu para salvar agora."; return; }
        ReloadFolders();
        await DeepScanAsync();
    }

    /// <summary>
    /// Procura em segundo plano a capa dos jogos que ainda não têm (jogo novo, ou "sem resultado" vencido). Sem
    /// <paramref name="force"/> o serviço já pula o que está baixado ou foi tentado há pouco; com ele (botão "Atualizar todas
    /// as capas") tenta de novo os "sem resultado" lembrados. Nunca mexe nas imagens escolhidas pelo usuário.
    /// </summary>
    public async Task FetchMissingCoversAsync(bool force = false)
    {
        if (FetchCover is null)
            return;
        var todo = all.Where(r => NeedsCover?.Invoke(r.Game) ?? true).ToList();
        var done = 0;
        var got = 0;
        foreach (var row in todo)
        {
            done++;
            if (force)
                Message = $"Atualizando capas: {done} de {todo.Count}...";
            coverTried.Add(LaunchProfile.KeyOf(row.Game));
            if (await FetchAndReloadAsync(row, force))
                got++;
        }
        if (force)
            Message = todo.Count == 0 ? "Todos os jogos já têm capa."
                : got == 0 ? $"Não achei capas novas ({todo.Count} jogos sem capa). Sem internet ou a loja não conhece esses jogos."
                : $"{got} {(got == 1 ? "capa nova" : "capas novas")} de {todo.Count} jogos sem capa.";
    }

    [RelayCommand]
    private Task RefreshAllCoversAsync() => FetchMissingCoversAsync(force: true);

    private readonly HashSet<string> coverTried = new(StringComparer.OrdinalIgnoreCase);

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
                matchEntries = null;
                var names = Names?.Invoke();
                var hiddenKeys = new HashSet<string>(Hidden?.Invoke() ?? [], StringComparer.OrdinalIgnoreCase);
                HiddenCount = games.Count(g => hiddenKeys.Contains(LaunchProfile.KeyOf(g)));
                all = [.. games
                    .Where(g => !hiddenKeys.Contains(LaunchProfile.KeyOf(g)))
                    .GroupBy(g => g.InstallDir, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                    // O nome escolhido pelo usuário vale em tudo (cartão, busca da capa, partidas ligadas ao jogo).
                    .Select(g => names is not null && names.TryGetValue(LaunchProfile.KeyOf(g), out var n) && !string.IsNullOrWhiteSpace(n) ? g with { Name = n } : g)
                    // O mesmo jogo achado em duas pastas pela mesma loja ou launcher (original e cópia, por exemplo) fica uma vez só;
                    // vale o que tem perfil de abertura.
                    .GroupBy(g => StoreCoverService.NormalizeName(g.Name) + "|" + (g.Store ?? "").Trim().ToLowerInvariant())
                    .Select(grp => grp.OrderByDescending(g => GetProfile?.Invoke(g) is { IsDefault: false }).First())
                    .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(g => new LibraryRow(g, Measured(g, played), GetProfile?.Invoke(g) is { IsDefault: false }, Fps: AverageFps(g, played)))];
                RefreshStoreOptions();
                Filter();
                Message = all.Count == 0 ? "Nenhum jogo encontrado nas lojas nem nas pastas de jogos. Use \"Adicionar pasta\" nas configurações abaixo, ou arraste o .exe do jogo." : null;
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
        Editor = new LaunchProfileEditor(row, GetProfile(row.Game), DetectStyle?.Invoke(row.Game) ?? "generic");
        // O nome fica no mesmo lugar do perfil: editar aqui e apertar Salvar perfil.
        Renaming = row;
        RenameText = row.Name;
        AiSuggestion = null;
    }

    [RelayCommand]
    private void CloseProfile()
    {
        Editor = null;
        Renaming = null;
    }

    /// <summary>Espera uma leitura da biblioteca em andamento terminar (até 10 s) e lê de novo, para o nome e a capa novos aparecerem de verdade.</summary>
    private async Task RefreshNowAsync()
    {
        for (var i = 0; IsBusy && i < 100; i++)
            await Task.Delay(100);
        await RefreshAsync();
    }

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

        var key = LaunchProfile.KeyOf(ed.Row.Game);
        var newName = RenameText.Trim();
        var renamed = SaveName is not null && newName.Length > 0 && !string.Equals(newName, ed.Row.Name, StringComparison.Ordinal);
        if (renamed)
            SaveName!(key, newName);
        Editor = null;
        Renaming = null;
        await RefreshNowAsync();
        Message = renamed ? $"Nome mudado para {newName}. Procurando a capa com o nome novo..."
            : profile.IsDefault ? $"{ed.Row.Name} volta a abrir do jeito normal."
            : $"Perfil de {ed.Row.Name} salvo. Vale no próximo Jogar.";
        if (renamed && all.FirstOrDefault(r => string.Equals(LaunchProfile.KeyOf(r.Game), key, StringComparison.OrdinalIgnoreCase)) is { } fresh)
            await RefreshCoverAsync(fresh);
    }

    [RelayCommand]
    private async Task ResetProfileAsync()
    {
        if (Editor is not { } ed || SaveProfile is null)
            return;
        try { SaveProfile(ed.Row.Game, new LaunchProfile()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não deu para salvar agora."; return; }
        Editor = null;
        Renaming = null;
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
    public GameArtImage? ArtFor(string gameName) =>
        ArtOf(all.FirstOrDefault(r => string.Equals(r.Name, gameName, StringComparison.CurrentCultureIgnoreCase)));

    /// <summary>
    /// Jogo da Biblioteca que é este jogo do histórico ou do Agora: pelo executável (jogos adicionados à mão) ou pelo nome
    /// (o guardado no registro ou o mostrado). Null = não está na Biblioteca.
    /// </summary>
    public LibraryRow? RowFor(string exeName, params string[] names) => RowForPath(exeName, null, names);

    /// <summary>Nomes dos .exe de cada jogo da Biblioteca (para ligar o executável do Histórico ao jogo). Montado no App.</summary>
    public Func<LibraryGame, IReadOnlyCollection<string>>? ExeNames { get; init; }

    private List<GameMatchEntry>? matchEntries;

    /// <summary>
    /// Igual a <see cref="RowFor"/> e, quando o caminho do .exe é conhecido, também pela pasta de instalação. Ordem: nome do
    /// executável (jogos adicionados à mão e os que têm esse .exe na pasta); caminho; nome parecido (sem "Client", ™ e
    /// afins: "League of Legends (TM) Client" é o "League of Legends").
    /// </summary>
    public LibraryRow? RowForPath(string exeName, string? exePath, params string[] names)
    {
        var manual = all.FirstOrDefault(r => r.Game.Manual && r.Game.LaunchUri is { } f && exeName.Length > 0
                                             && string.Equals(Path.GetFileNameWithoutExtension(f), exeName, StringComparison.OrdinalIgnoreCase));
        if (manual is not null)
            return manual;
        var exact = all.FirstOrDefault(r => names.Any(n => string.Equals(r.Name, n, StringComparison.CurrentCultureIgnoreCase)));
        if (exact is not null)
            return exact;
        var entries = matchEntries;
        if (entries is null || entries.Count != all.Count)
        {
            // A lista dos .exe vem do disco: monta uma vez por leitura da Biblioteca.
            entries = matchEntries = [.. all.Select(r => new GameMatchEntry(r.Name, r.Game.InstallDir, ExeNamesOf(r.Game)))];
        }
        var i = GameMatcher.Find(entries, exeName, exePath, names);
        return i >= 0 && i < all.Count ? all[i] : null;
    }

    private IReadOnlyCollection<string> ExeNamesOf(LibraryGame g)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (g.LaunchUri is { } u && !u.Contains("://") && u.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            names.Add(Path.GetFileNameWithoutExtension(u));
        try
        {
            if (ExeNames?.Invoke(g) is { } more)
                foreach (var n in more)
                    names.Add(n);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return names;
    }

    /// <summary>A imagem (capa ou ícone) de um jogo da Biblioteca, abrindo na hora se ainda não estava na memória.</summary>
    public GameArtImage? ArtOf(LibraryRow? row)
    {
        if (row is null || LoadArt is null)
            return row?.Art;
        var key = LaunchProfile.KeyOf(row.Game);
        GameArtImage? img;
        if (art.TryGetValue(key, out var cached))
        {
            Touch(key);
            img = cached;
        }
        else if (artFailedAt.TryGetValue(key, out var failed) && DateTime.UtcNow - failed < ArtRetryAfter)
            img = null;
        else
        {
            img = SafeArt(row.Game);
            Remember(key, img);
        }
        // Só o ícone (ou nada): procura a capa na loja em segundo plano, uma vez por abertura do app.
        if (img is not { IsCover: true } && FetchCover is not null && coverTried.Add(key))
            _ = FetchAndReloadAsync(row, force: false);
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
        row.HasCustomCover = HasUserCover?.Invoke(row.Game) == true;
        if (cached is not null && shown.Contains(row))
            row.Art = cached;
        // Sem capa de verdade (só o ícone): procura na loja uma vez por abertura do app; o resultado fica guardado no disco.
        if (cached is not { IsCover: true } && FetchCover is not null && coverTried.Add(key))
            _ = FetchAndReloadAsync(row, force: false);
    }

    /// <summary>Procura a capa na loja e, achando, recarrega a imagem do cartão (se ele ainda estiver na tela).</summary>
    private async Task<bool> FetchAndReloadAsync(LibraryRow row, bool force)
    {
        if (FetchCover is null)
            return false;
        bool got;
        try { got = await FetchCover(row.Game, force); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or HttpRequestException) { return false; }
        if (got)
            await ReloadArtAsync(row);
        return got;
    }

    /// <summary>Esquece a imagem guardada na memória e lê de novo (depois de trocar, tirar ou baixar a capa).</summary>
    public Task ReloadCoverAsync(LibraryRow row) => ReloadArtAsync(row);

    private async Task ReloadArtAsync(LibraryRow row)
    {
        var key = LaunchProfile.KeyOf(row.Game);
        art.Remove(key);
        artOrder.Remove(key);
        artFailedAt.Remove(key);
        row.HasCustomCover = HasUserCover?.Invoke(row.Game) == true;
        if (LoadArt is null)
            return;
        var img = await Task.Run(() => SafeArt(row.Game));
        Remember(key, img);
        if (img is not null && shown.Contains(row))
            row.Art = img;
        CoverChanged?.Invoke();
    }

    /// <summary>Uma capa mudou (baixada, trocada ou tirada): o Histórico e o Agora pegam a imagem de novo.</summary>
    public event Action? CoverChanged;

    [RelayCommand]
    private async Task ChangeCoverAsync(LibraryRow row)
    {
        if (PickCoverFile is null || SetCover is null || await PickCoverFile() is not { } file)
            return;
        bool ok;
        try { ok = SetCover(row.Game, file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ok = false; }
        if (!ok)
        {
            Message = "Esse arquivo não serve como capa. Escolha uma imagem PNG, JPG ou WebP de até 8 MB.";
            return;
        }
        await ReloadArtAsync(row);
        Message = $"Capa de {row.Name} trocada.";
    }

    [RelayCommand]
    private async Task RemoveCoverAsync(LibraryRow row)
    {
        if (ClearCover is null)
            return;
        ClearCover(row.Game);
        await ReloadArtAsync(row);
        Message = $"A imagem escolhida para {row.Name} foi tirada.";
    }

    [RelayCommand]
    private async Task RefreshCoverAsync(LibraryRow row)
    {
        if (FetchCover is null)
            return;
        Message = $"Procurando a capa de {row.Name} na loja Steam...";
        var got = await FetchAndReloadAsync(row, force: true);
        Message = got ? $"Capa de {row.Name} atualizada."
            : row.HasCustomCover ? $"{row.Name} usa a imagem que você escolheu. Use \"Remover capa\" para voltar à da loja."
            : $"Não achei a capa de {row.Name} na loja Steam (ou está sem internet). Use \"Trocar capa\" para escolher uma imagem sua.";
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
