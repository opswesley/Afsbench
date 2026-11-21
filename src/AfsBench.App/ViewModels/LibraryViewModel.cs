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
            Message = all.Count == 0 ? "Nenhum jogo encontrado na Steam, Epic, GOG ou Ubisoft Connect." : null;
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
