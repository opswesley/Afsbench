using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Uma linha da tabela de gravações. Mudar a anotação grava na hora.</summary>
public sealed partial class CaptureRow(CaptureRecord r, Action<CaptureRow> noteChanged) : ObservableObject
{
    public string Id { get; } = r.Id;
    public string ExeName { get; } = r.Game.ExeName;
    public string Date { get; } = r.StartedAt.ToLocalTime().ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
    public string Game { get; } = r.Game.Name;
    public string Resolution { get; } = GamesViewModel.ResolutionText(r.Game);
    public string Min { get; } = GamesViewModel.Whole(r.Fps.Min);
    public string Average { get; } = GamesViewModel.Whole(r.Fps.Average);
    public string Max { get; } = GamesViewModel.Whole(r.Fps.Max);
    public string Low { get; } = GamesViewModel.Whole(r.Fps.OnePercentLow);
    public string Hardware { get; } = GamesViewModel.HardwareText(r.Gpu, r.Cpu);

    [ObservableProperty] public partial string? Note { get; set; } = r.Note;

    partial void OnNoteChanged(string? value) => noteChanged(this);
}

public sealed record SessionRow(string Date, string Game, string Duration, string Resolution, string Min, string Average,
    string Max, string Low, string Hardware);

/// <summary>
/// Aba "Jogos": jogo detectado, FPS ao vivo, tabela de gravações (tecla Insert) e histórico das partidas.
/// Os eventos do <see cref="GameTracker"/> chegam fora da thread da interface e passam por <c>post</c>.
/// </summary>
public sealed partial class GamesViewModel(GameTracker tracker, GameStore store, SettingsStore settings, Action<Action> post) : ObservableObject
{
    private const string NoGameHint = "Abra um jogo para gravar";
    private bool unavailable;

    public ObservableCollection<CaptureRow> Captures { get; } = [];
    public ObservableCollection<SessionRow> Sessions { get; } = [];

    [ObservableProperty] public partial string Status { get; private set; } = "Nenhum jogo detectado";
    [ObservableProperty] public partial string CurrentFps { get; private set; } = "-";
    [ObservableProperty] public partial string SessionLine { get; private set; } = "-";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RecordButtonText))]
    public partial bool IsRecording { get; private set; }

    public string RecordButtonText => IsRecording ? "PARAR GRAVAÇÃO" : "GRAVAR BENCHMARK";
    [ObservableProperty] public partial string? Hint { get; private set; }
    [ObservableProperty] public partial string? CurrentGameExe { get; private set; }
    [ObservableProperty] public partial string? RenameText { get; set; }

    public string KeyName => settings.Load().CaptureKey == AppSettings.DefaultCaptureKey ? "Insert" : $"tecla 0x{settings.Load().CaptureKey:X2}";

    public void Start()
    {
        foreach (var c in store.LoadCaptures())
            Captures.Add(new CaptureRow(c, NoteChanged));
        foreach (var s in store.LoadSessions())
            Sessions.Add(ToRow(s));
        tracker.Updated += live => post(() => Apply(live));
        tracker.CaptureSaved += r => post(() => OnCaptureSaved(r));
        tracker.SessionSaved += r => post(() => Sessions.Insert(0, ToRow(r)));
        if (tracker.Start() is { } error)
        {
            unavailable = true;
            Status = $"Medição de FPS indisponível: {error}";
        }
    }

    public void Apply(LiveGameState live)
    {
        if (unavailable)
            return;
        IsRecording = live.CaptureElapsed is not null;
        if (live.Game is not null && Hint == NoGameHint)
            Hint = null;
        CurrentGameExe = live.Game?.ExeName;
        CurrentFps = live.CurrentFps is { } f ? Whole(f) : "-";
        var summary = live.Capture ?? live.Session;
        SessionLine = summary is null ? "-"
            : $"MÍN {Whole(summary.Min)} · MÉD {Whole(summary.Average)} · MÁX {Whole(summary.Max)} · 1% LOW {Whole(summary.OnePercentLow)}";
        Status = live switch
        {
            { CaptureElapsed: { } t } => $"● GRAVANDO {(int)t.TotalMinutes:00}:{t.Seconds:00}",
            { Game: { } g } => string.Join(" · ", new[] { $"Jogando: {g.Name}", ResolutionText(g), g.RefreshHz is { } hz ? $"{hz} Hz" : "" }
                .Where(p => p.Length > 0)),
            _ => "Nenhum jogo detectado",
        };
    }

    public void OnCaptureSaved(CaptureRecord r)
    {
        Captures.Insert(0, new CaptureRow(r, NoteChanged));
        Hint = "Gravação salva";
    }

    [RelayCommand]
    private void ToggleCapture()
    {
        Hint = tracker.ToggleCapture() switch
        {
            CaptureResult.NoGame => NoGameHint,
            CaptureResult.TooShort => "Gravação com menos de 10 segundos: descartada",
            CaptureResult.Started => null,
            _ => Hint,
        };
    }

    [RelayCommand]
    private void DeleteCapture(CaptureRow? row)
    {
        if (row is null)
            return;
        store.DeleteCapture(row.Id);
        Captures.Remove(row);
    }

    [RelayCommand]
    private void RenameGame()
    {
        if (CurrentGameExe is not { } exe || string.IsNullOrWhiteSpace(RenameText))
            return;
        var s = settings.Load();
        settings.Save(s with { GameNames = new Dictionary<string, string>(s.GameNames) { [exe] = RenameText.Trim() } });
        Hint = "Nome salvo: vale a partir da próxima vez que o jogo abrir";
        RenameText = null;
    }

    private void NoteChanged(CaptureRow row)
    {
        store.UpdateNote(row.Id, row.Note);
        var s = settings.Load();
        var notes = new Dictionary<string, string>(s.GameNotes);
        if (string.IsNullOrWhiteSpace(row.Note))
            notes.Remove(row.ExeName);
        else
            notes[row.ExeName] = row.Note.Trim();
        settings.Save(s with { GameNotes = notes });
    }

    private static SessionRow ToRow(GameSessionRecord r)
    {
        var d = r.EndedAt - r.StartedAt;
        return new SessionRow(r.StartedAt.ToLocalTime().ToString("dd/MM HH:mm", CultureInfo.InvariantCulture), r.Game.Name,
            d.TotalHours >= 1 ? $"{(int)d.TotalHours}h{d.Minutes:00}" : $"{(int)d.TotalMinutes} min", ResolutionText(r.Game),
            Whole(r.Fps.Min), Whole(r.Fps.Average), Whole(r.Fps.Max), Whole(r.Fps.OnePercentLow), HardwareText(r.Gpu, r.Cpu));
    }

    internal static string Whole(double v) => Math.Round(v).ToString("0", CultureInfo.InvariantCulture);

    internal static string ResolutionText(GameInfo g) => g.Width is { } w && g.Height is { } h ? $"{w}×{h}" : "";

    internal static string HardwareText(string? gpu, string? cpu) =>
        string.Join(" + ", new[] { gpu, cpu }.Where(x => !string.IsNullOrWhiteSpace(x)));
}
