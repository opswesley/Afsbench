using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed record LibraryRow(LibraryGame Game, string Measured)
{
    public string Name => Game.Name;
    public string Store => Game.Store;

    public const string ManualStore = "Adicionado por você";
    public bool IsManual => Game.Manual;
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
    public bool CanGameMode => turnOnGameMode is not null;

    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial bool WithOverlay { get; set; } = true;
    [ObservableProperty] public partial bool WithGameMode { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }

    partial void OnSearchChanged(string value) => Filter();

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (IsBusy)
            return;
        IsBusy = true;
        try
        {
            var (games, played) = await Task.Run(() => (scan(), sessions()));
            all = [.. games
                .GroupBy(g => g.InstallDir, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(g => new LibraryRow(g, Measured(g, played)))];
            Filter();
            Message = all.Count == 0 ? "Nenhum jogo encontrado na Steam, Epic, GOG, Ubisoft Connect ou Riot." : null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task PlayAsync(LibraryRow row)
    {
        if (WithOverlay)
            enableOverlay();
        if (WithGameMode && turnOnGameMode is not null)
            await turnOnGameMode();
        Message = launch(row.Game) is { } error
            ? $"Não deu para abrir {row.Name}: {error}."
            : $"Abrindo {row.Name}" + (row.Game.LaunchUri is not null ? $" pela {row.Store}" : "") + "...";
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
        await RefreshAsync();
        Message = $"{row.Name} saiu da Biblioteca (o jogo continua no PC).";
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
        foreach (var r in all.Where(r => Search.Length == 0 || r.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase)))
            Games.Add(r);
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
        return $"{mine.Count} partida(s), média de {Math.Round(avg).ToString("0", PtBr)} FPS, última em {last:dd/MM}";
    }
}
