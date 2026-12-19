using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Linha de tabela com a capa pequena do jogo (a da Biblioteca). Começa sem capa: o Histórico a preenche ao abrir.</summary>
public abstract partial class ArtRow : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoverImage), nameof(IconImage), nameof(HasCover), nameof(HasLogo), nameof(LogoBackdrop), nameof(HasIcon), nameof(NoArt))]
    public partial GameArtImage? Art { get; set; }

    public Avalonia.Media.IImage? CoverImage => Art is { IsCover: true } a ? a.Image : null;
    public Avalonia.Media.IImage? IconImage => Art is { IsCover: false } a ? a.Image : null;
    /// <summary>Capa de verdade (imagem cheia, cortada para caber).</summary>
    public bool HasCover => Art is { IsCover: true, Transparent: false };
    /// <summary>Capa com fundo transparente (logo): aparece inteira, centralizada sobre um degradê.</summary>
    public bool HasLogo => Art is { IsCover: true, Transparent: true };
    public Avalonia.Media.IBrush LogoBackdrop => CoverBrushes.Gradient(Art?.Accent ?? CoverColors.FromName(Game));
    public bool HasIcon => Art is { IsCover: false };
    public bool NoArt => Art is null;

    /// <summary>Trocar a imagem do jogo (escolhe o arquivo). Montado pela tela de Jogos.</summary>
    public Func<ArtRow, Task>? ChangeCoverRequested { get; set; }
    public Action<ArtRow>? RemoveCoverRequested { get; set; }

    [RelayCommand]
    private Task ChangeCover() => ChangeCoverRequested?.Invoke(this) ?? Task.CompletedTask;

    [RelayCommand]
    private void RemoveCover() => RemoveCoverRequested?.Invoke(this);

    /// <summary>Processo do jogo: a identidade dele (o nome mostrado muda, o executável não).</summary>
    public abstract string ExeName { get; }

    /// <summary>Nome para mostrar: o escolhido pelo usuário para o executável ou o do registro já sem medições. O arquivo guardado não muda.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Initial), nameof(TileBrush), nameof(LogoBackdrop))]
    public partial string Game { get; set; } = "";

    /// <summary>Letra no quadradinho colorido, para o jogo sem imagem nenhuma.</summary>
    public string Initial => Game.FirstOrDefault(char.IsLetterOrDigit) is var c && c != default ? char.ToUpperInvariant(c).ToString() : "?";

    /// <summary>Cor fixa pelo nome (o mesmo jogo tem sempre a mesma cor).</summary>
    public Avalonia.Media.IBrush TileBrush => CoverBrushes.Solid(CoverColors.FromName(Game));

    /// <summary>Chamado ao confirmar o novo nome: (processo, nome). Montado pela tela de Jogos.</summary>
    public Action<string, string>? RenameRequested { get; set; }

    [ObservableProperty] public partial bool IsRenaming { get; set; }
    [ObservableProperty] public partial string? RenameText { get; set; }

    [RelayCommand]
    private void StartRename()
    {
        RenameText = Game;
        IsRenaming = true;
    }

    [RelayCommand]
    private void ConfirmRename()
    {
        IsRenaming = false;
        RenameRequested?.Invoke(ExeName, RenameText ?? "");
    }

    [RelayCommand]
    private void CancelRename() => IsRenaming = false;
}

/// <summary>Pincéis das capas geradas.</summary>
public static class CoverBrushes
{
    public static Avalonia.Media.IBrush Solid(Rgb c) => new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromRgb(c.R, c.G, c.B));

    /// <summary>Fundo da capa gerada: a cor em cima e uma versão mais escura embaixo, para o nome branco ler bem.</summary>
    public static Avalonia.Media.IBrush Gradient(Rgb c)
    {
        var top = CoverColors.ForBackground(c);
        var brush = new Avalonia.Media.LinearGradientBrush
        {
            StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
            EndPoint = new Avalonia.RelativePoint(1, 1, Avalonia.RelativeUnit.Relative),
        };
        brush.GradientStops.Add(new Avalonia.Media.GradientStop(Avalonia.Media.Color.FromRgb(top.R, top.G, top.B), 0));
        var bottom = top.Scale(0.45);
        brush.GradientStops.Add(new Avalonia.Media.GradientStop(Avalonia.Media.Color.FromRgb(bottom.R, bottom.G, bottom.B), 1));
        return brush;
    }
}

/// <summary>Uma linha da tabela de gravações. Mudar a anotação grava na hora.</summary>
public sealed partial class CaptureRow : ArtRow
{
    private readonly Action<CaptureRow> noteChanged;

    public CaptureRow(CaptureRecord r, Action<CaptureRow> noteChanged)
    {
        this.noteChanged = noteChanged;
        Info = r.Game;
        Id = r.Id;
        Date = r.StartedAt.ToLocalTime().ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
        Game = GameNaming.Display(r.Game.ExeName, r.Game.Name, null);
        Resolution = GamesViewModel.ResolutionText(r.Game);
        Min = GamesViewModel.Whole(r.Fps.Min);
        Average = GamesViewModel.Whole(r.Fps.Average);
        Max = GamesViewModel.Whole(r.Fps.Max);
        Low = GamesViewModel.Whole(r.Fps.OnePercentLow);
        Hardware = GamesViewModel.HardwareText(r.Gpu, r.Cpu);
        Note = r.Note;
        ready = true; // só a partir daqui mudar a anotação grava
    }

    private bool ready;

    public GameInfo Info { get; }
    public string Id { get; }
    public override string ExeName => Info.ExeName;
    public string Date { get; }
    public string Resolution { get; }
    public string Min { get; }
    public string Average { get; }
    public string Max { get; }
    public string Low { get; }
    public string Hardware { get; }

    [ObservableProperty] public partial string? Note { get; set; }

    partial void OnNoteChanged(string? value)
    {
        if (ready)
            noteChanged(this);
    }
}

public sealed record Choice(object Value, string Name);

public sealed record AccentOption(string Hex, string Name)
{
    public Avalonia.Media.IBrush Brush { get; } = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(Hex));
}

/// <summary>Um modelo no seletor do overlay.</summary>
/// <summary>Item do overlay personalizado, com a caixinha de marcar.</summary>
public sealed partial class CustomItemRow(OverlayItem item, bool isChecked, Action changed) : ObservableObject
{
    public OverlayItem Item { get; } = item;
    public string Text => $"{Item.Group}: {Item.Label}";
    [ObservableProperty] public partial bool IsChecked { get; set; } = isChecked;
    partial void OnIsCheckedChanged(bool value) => changed();
}

public sealed partial class OverlayStyleOption(string id, string name) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    [ObservableProperty] public partial bool IsFavorite { get; set; }
    [ObservableProperty] public partial bool IsSelected { get; set; }
}

/// <summary>Opção da caixa do relatório de jogos: um jogo (pelo processo) ou todos (Exe = null).</summary>
public sealed record ReportGameChoice(string? Exe, string Label)
{
    public override string ToString() => Label;
}

public sealed class SessionRow : ArtRow
{
    /// <summary>Botão e resposta da IA desta partida (null = sem IA, nos testes).</summary>
    public AiExplainState? Ai { get; init; }

    /// <summary>Calcula a análise por regra (funciona sem IA). Só roda quando a linha aparece, quando as peças já foram lidas.</summary>
    public Func<string>? TipsSource { get; init; }

    private string? tips;
    private bool tipsDone;

    /// <summary>A análise do próprio AfsBench: o que limitou a partida e o que fazer, com os números.</summary>
    public string? Tips
    {
        get
        {
            if (!tipsDone && TipsSource is not null)
            {
                tipsDone = true;
                tips = TipsSource();
            }

            return tips;
        }
    }

    public bool HasTips => !string.IsNullOrEmpty(Tips);

    public SessionRow(string date, string game, string duration, string resolution, string min, string average,
        string max, string low, string hardware, string bottlenecks = "", GameInfo? info = null)
    {
        Date = date;
        Game = game;
        Duration = duration;
        Resolution = resolution;
        Min = min;
        Average = average;
        Max = max;
        Low = low;
        Hardware = hardware;
        Bottlenecks = bottlenecks;
        Info = info;
    }

    public override string ExeName => Info?.ExeName ?? "";
    public string Date { get; }
    public string Duration { get; }
    public string Resolution { get; }
    public string Min { get; }
    public string Average { get; }
    public string Max { get; }
    public string Low { get; }
    public string Hardware { get; }
    public string Bottlenecks { get; }
    public GameInfo? Info { get; }

    public bool HasBottlenecks => Bottlenecks.Length > 0;

    private IEnumerable<string> Parts => Bottlenecks.Split(" · ", StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Os gargalos de verdade (etiqueta laranja). "Sem gargalo claro" e a dica do monitor ficam de fora.</summary>
    public string BottleneckTag => string.Join(" · ", Parts.Where(p => p != "Sem gargalo claro" && !p.StartsWith("Monitor em", StringComparison.Ordinal)));
    public bool HasBottleneckTag => BottleneckTag.Length > 0;
    public bool NoBottleneckTag => !HasBottleneckTag;

    /// <summary>A dica do monitor (Hz), em texto pequeno embaixo.</summary>
    public string? MonitorHint => Parts.FirstOrDefault(p => p.StartsWith("Monitor em", StringComparison.Ordinal));
}

/// <summary>
/// Aba "Jogos": jogo detectado, FPS ao vivo, tabela de gravações (tecla Insert) e histórico das partidas.
/// Os eventos do <see cref="GameTracker"/> chegam fora da thread da interface e passam por <c>post</c>.
/// </summary>
public sealed partial class GamesViewModel(GameTracker tracker, GameStore store, SettingsStore settings, Action<Action> post,
    Action? overlayChanged = null, Action? showPreview = null) : ObservableObject
{
    private const string NoGameHint = "Abra um jogo para gravar";

    public const string ExclusiveFullscreenText =
        "O jogo está em tela cheia exclusiva: o overlay não consegue aparecer por cima. Use janela sem bordas nas " +
        "configurações de vídeo do jogo. Em jogos OpenGL/Vulkan (como o Minecraft no F11), no Painel de Controle da NVIDIA: " +
        "Gerenciar as configurações 3D > Método de apresentação do Vulkan/OpenGL > Preferir em camadas na cadeia de troca DXGI.";

    // ---- Abas internas: Agora (resumo do jogo aberto), Overlay (modelos) e Histórico (gravações e partidas) ----
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNowTab), nameof(IsOverlayTab), nameof(IsHistoryTab), nameof(IsRamTab))]
    public partial string Tab { get; set; } = "agora";

    public bool IsNowTab => Tab == "agora";
    public bool IsOverlayTab => Tab == "overlay";
    public bool IsHistoryTab => Tab == "historico";
    public bool IsRamTab => Tab == "ram";

    /// <summary>Aba Modo RAM (modo exclusivo, separado do modo jogo). Sem ela (nos testes), a aba não aparece.</summary>
    public RamModeViewModel? RamMode { get; init; }

    [RelayCommand]
    private void ShowTab(string tab)
    {
        Tab = tab;
        RefreshAi();
    }

    /// <summary>Assistente de IA (opcional); null = sem IA (testes).</summary>
    public AfsBench.Core.Ai.AiService? Ai { get; init; }

    /// <summary>As peças do PC (para a análise ligar o resultado da partida às peças). Montado no App.</summary>
    public Func<AfsBench.Core.Hardware.HardwareInventory?>? Inventory { get; init; }

    // As partidas gravadas, para comparar uma com as outras do mesmo jogo.
    private readonly List<GameSessionRecord> records = [];

    private AfsBench.Core.Games.GameDiagnosis Diagnose(GameSessionRecord r) =>
        GameDiagnoser.Analyze(r, [.. records.Where(o => o.Id != r.Id && string.Equals(o.Game.ExeName, r.Game.ExeName, StringComparison.OrdinalIgnoreCase))], Inventory?.Invoke(), settings.Load().RamMode.Exceptions);

    /// <summary>O que o programa já sabe desta partida, entregue à IA: diagnóstico por regra, peças, anotação de configuração.</summary>
    private string ExtraFor(GameSessionRecord r)
    {
        var inv = Inventory?.Invoke();
        var parts = new List<string> { "DIAGNÓSTICO CALCULADO PELO AFSBENCH (números reais desta partida):", Diagnose(r).ToText() };
        if (settings.Load().GameNotes.TryGetValue(r.Game.ExeName, out var note) && !string.IsNullOrWhiteSpace(note))
            parts.Add("Configuração gráfica anotada pelo usuário: " + note.Trim());
        if (AfsBench.Core.Games.RamPrograms.ForAi(r.RamHogs, settings.Load().RamMode.Exceptions) is { Length: > 0 } hogs)
            parts.Add(hogs);
        if (inv is not null)
            parts.Add("PEÇAS DO PC:\n" + AfsBench.Core.Ai.AiContext.Build(inv, null, null, []));
        return string.Join("\n", parts);
    }

    /// <summary>Liga ou desliga o botão de IA nas partidas conforme os Ajustes de agora.</summary>
    private void RefreshAi()
    {
        // Nos testes a tela é criada sem construtor e a lista ainda não existe.
        if (Sessions is null)
            return;
        var on = Ai?.Enabled ?? false;
        foreach (var s in Sessions)
            if (s.Ai is { } ai)
                ai.Enabled = on;
    }

    [ObservableProperty] public partial string? FullscreenWarning { get; private set; }
    [ObservableProperty] public partial string? BottleneckLine { get; private set; }
    [ObservableProperty] public partial string? BottleneckAdvice { get; private set; }
    private bool unavailable;

    // ---- Overlay ----

    private static readonly Dictionary<string, string> StyleNames = AfsBench.App.Overlay.OverlayCatalog.All.ToDictionary(e => e.Id, e => e.Name);

    public IReadOnlyList<AccentOption> Accents { get; } =
        [new("#B06BFF", "Roxo"), new("#2CF58E", "Verde"), new("#29C8FF", "Azul"), new("#FF8A1F", "Laranja"), new("#FF3D6E", "Rosa")];
    public IReadOnlyList<Choice> Corners { get; } =
    [
        new(OverlayCorner.SuperiorEsquerdo, "Canto superior esquerdo"), new(OverlayCorner.SuperiorDireito, "Canto superior direito"),
        new(OverlayCorner.InferiorEsquerdo, "Canto inferior esquerdo"), new(OverlayCorner.InferiorDireito, "Canto inferior direito"),
        new(OverlayCorner.TopoCentro, "Topo, no centro"), new(OverlayCorner.BaseCentro, "Embaixo, no centro"),
        new(OverlayCorner.MeioEsquerdo, "Meio, na esquerda"), new(OverlayCorner.MeioDireito, "Meio, na direita"),
    ];
    public IReadOnlyList<Choice> FanModes { get; } =
        [new(FanMode.Automatico, "Automático (pelo sensor da placa)"), new(FanMode.Manual, "Manual (placa sem sensor)"), new(FanMode.Desligado, "Desligado (placa parada)")];

    public IReadOnlyList<OverlayStyleOption> Styles { get; } = BuildStyles(settings.Load().Overlay);

    public IEnumerable<OverlayStyleOption> VisibleStyles => OnlyFavorites ? Styles.Where(s => s.IsFavorite) : Styles;

    [ObservableProperty] public partial bool OverlayEnabled { get; set; } = settings.Load().Overlay.Enabled;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(VisibleStyles))] public partial bool OnlyFavorites { get; set; }
    [ObservableProperty] public partial double OverlayScale { get; set; } = settings.Load().Overlay.Scale;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ManualFanEnabled))] public partial FanMode Fans { get; set; } = settings.Load().Overlay.Fans;

    /// <summary>A velocidade manual só vale no modo Manual; em Automático (ou Desligado) o controle fica apagado.</summary>
    public bool ManualFanEnabled => Fans == FanMode.Manual;

    /// <summary>Galeria de modelos: fechada de saída (são 31 cartões que empurram a página); o cabeçalho mostra o modelo em uso.</summary>
    [ObservableProperty] public partial bool GalleryOpen { get; set; }

    [RelayCommand]
    private void ToggleGallery() => GalleryOpen = !GalleryOpen;
    [ObservableProperty] public partial int ManualFanPercent { get; set; } = settings.Load().Overlay.ManualFanPercent;
    [ObservableProperty] public partial string Accent { get; private set; } = settings.Load().Overlay.Accent;
    [ObservableProperty] public partial OverlayCorner Corner { get; set; } = settings.Load().Overlay.Corner;

    partial void OnCornerChanged(OverlayCorner value) => SaveOverlay(o => o with { Corner = value });

    [ObservableProperty] public partial bool ShowGameName { get; set; } = settings.Load().Overlay.ShowGameName;
    [ObservableProperty] public partial bool ShowLogo { get; set; } = settings.Load().Overlay.ShowLogo;

    partial void OnShowGameNameChanged(bool value) => SaveOverlay(o => o with { ShowGameName = value });
    partial void OnShowLogoChanged(bool value) => SaveOverlay(o => o with { ShowLogo = value });

    private static List<OverlayStyleOption> BuildStyles(OverlaySettings o) => OverlaySettings.Styles
        .Where(id => Environment.GetEnvironmentVariable("AFSBENCH_ESTILOS") is not { Length: > 0 } dev || dev.Split(',').Contains(id))
        .Select(id => new OverlayStyleOption(id, StyleNames[id]) { IsFavorite = o.Favorites.Contains(id), IsSelected = o.Style == id })
        .ToList();

    partial void OnOverlayEnabledChanged(bool value) => SaveOverlay(o => o with { Enabled = value });
    partial void OnFansChanged(FanMode value) => SaveOverlay(o => o with { Fans = value });
    partial void OnManualFanPercentChanged(int value) => SaveOverlay(o => o with { ManualFanPercent = value });

    partial void OnOverlayScaleChanged(double value)
    {
        var clamped = Math.Clamp(value, OverlaySettings.MinScale, OverlaySettings.MaxScale);
        if (clamped != value)
        {
            OverlayScale = clamped;
            return;
        }
        SaveOverlay(o => o with { Scale = clamped });
    }

    [RelayCommand]
    private void SelectStyle(OverlayStyleOption? option)
    {
        if (option is null)
            return;
        foreach (var s in Styles)
            s.IsSelected = s == option;
        SaveOverlay(o => o with { Style = option.Id });
        IsCustomStyle = option.Id == "personalizado";
        OnPropertyChanged(nameof(SelectedStyleName));
    }

    /// <summary>Nome do modelo de overlay escolhido (para o resumo da aba Agora).</summary>
    public string SelectedStyleName => Styles.FirstOrDefault(s => s.IsSelected)?.Name ?? "-";

    // ---- Overlay personalizado: o que aparece ----
    [ObservableProperty] public partial bool IsCustomStyle { get; private set; } = settings.Load().Overlay.Style == "personalizado";

    private IReadOnlyList<CustomItemRow>? customItems;

    public IReadOnlyList<CustomItemRow> CustomItems => customItems ??= BuildCustomItems();

    private List<CustomItemRow> BuildCustomItems()
    {
        var chosen = settings.Load().Overlay.CustomItems.ToHashSet();
        return [.. OverlayLines.All.Select(i => new CustomItemRow(i, chosen.Contains(i.Key), SaveCustomItems))];
    }

    private void SaveCustomItems() =>
        SaveOverlay(o => o with { CustomItems = [.. CustomItems.Where(r => r.IsChecked).Select(r => r.Item.Key)] });

    [RelayCommand]
    private void ToggleFavorite(OverlayStyleOption? option)
    {
        if (option is null)
            return;
        option.IsFavorite = !option.IsFavorite;
        SaveOverlay(o => o with { Favorites = Styles.Where(s => s.IsFavorite).Select(s => s.Id).ToList() });
        OnPropertyChanged(nameof(VisibleStyles));
    }

    [RelayCommand]
    private void SetAccent(string? hex)
    {
        if (hex is null)
            return;
        Accent = hex;
        SaveOverlay(o => o with { Accent = hex });
    }

    [RelayCommand]
    private void SetCorner(OverlayCorner corner) => Corner = corner;

    [RelayCommand]
    private void Preview() => showPreview?.Invoke();

    private void SaveOverlay(Func<OverlaySettings, OverlaySettings> change)
    {
        var s = settings.Load();
        TrySave(s with { Overlay = change(s.Overlay).Normalize() });
        overlayChanged?.Invoke();
    }

    public ObservableCollection<CaptureRow> Captures { get; } = [];
    public ObservableCollection<SessionRow> Sessions { get; } = [];

    [ObservableProperty] public partial string Status { get; private set; } = "Nenhum jogo detectado";
    [ObservableProperty] public partial string CurrentFps { get; private set; } = "-";
    [ObservableProperty] public partial string SessionLine { get; private set; } = "-";
    // Mínimo, médio, máximo e 1% low do jogo aberto (da gravação, se estiver gravando).
    [ObservableProperty] public partial string SessionMin { get; private set; } = "-";
    [ObservableProperty] public partial string SessionAvg { get; private set; } = "-";
    [ObservableProperty] public partial string SessionMax { get; private set; } = "-";
    [ObservableProperty] public partial string SessionLow { get; private set; } = "-";

    /// <summary>Configuração gráfica do jogo aberto, escrita à mão (vai junto nas gravações dele).</summary>
    [ObservableProperty] public partial string GraphicsNote { get; set; } = "";

    partial void OnCurrentGameExeChanged(string? value) =>
        GraphicsNote = value is not null && settings.Load().GameNotes.TryGetValue(value, out var note) ? note : "";

    [RelayCommand]
    private void SaveGraphicsNote()
    {
        if (CurrentGameExe is not { } exe)
            return;
        var s = settings.Load();
        var notes = AppSettings.Editable(s.GameNotes);
        if (string.IsNullOrWhiteSpace(GraphicsNote))
            notes.Remove(exe);
        else
            notes[exe] = GraphicsNote.Trim();
        TrySave(s with { GameNotes = notes });
        Hint = "Configuração salva: vai junto nas próximas gravações deste jogo";
    }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RecordButtonText))]
    public partial bool IsRecording { get; private set; }

    public string RecordButtonText => IsRecording ? "Parar gravação" : "Gravar";
    [ObservableProperty] public partial string? Hint { get; private set; }

    /// <summary>Quanto tempo o aviso "Gravação salva" fica na tela depois de uma gravação de verdade.</summary>
    public static readonly TimeSpan SavedNoticeFor = TimeSpan.FromSeconds(8);

    private DateTimeOffset captureSavedAt;

    /// <summary>Verdadeiro só logo depois de uma gravação salva; some depois de um tempo ou quando outra gravação começa.</summary>
    [ObservableProperty] public partial bool CaptureJustSaved { get; private set; }

    /// <summary>Resumo de uma linha da última partida salva (null enquanto não houver nenhuma).</summary>
    [ObservableProperty] public partial string? LastSessionLine { get; private set; }
    [ObservableProperty] public partial string? CurrentGameExe { get; private set; }
    [ObservableProperty] public partial string? RenameText { get; set; }

    // ---- Teclas (gravar e overlay) ----
    // A escolha das teclas fica no painel de Configurações (aba Teclas); aqui só mostra e usa.

    // As teclas ficam guardadas aqui (e mudam no RefreshKeys): antes cada tecla apertada no PC lia o arquivo do disco.
    private int captureVk = settings.Load().CaptureKey, overlayVk = settings.Load().OverlayKey, resetStatsVk = settings.Load().ResetStatsKey;

    [ObservableProperty] public partial string KeyName { get; private set; } = KeyNames.Of(settings.Load().CaptureKey);
    [ObservableProperty] public partial string OverlayKeyName { get; private set; } = KeyNames.Of(settings.Load().OverlayKey);
    [ObservableProperty] public partial string ResetStatsKeyName { get; private set; } = KeyNames.Of(settings.Load().ResetStatsKey);

    /// <summary>Dica do botão "Zerar mín/méd/máx", com a tecla de agora.</summary>
    public string ResetStatsTip => $"Zera só os números desta partida (não apaga o histórico). Atalho: {ResetStatsKeyName}";

    partial void OnResetStatsKeyNameChanged(string value) => OnPropertyChanged(nameof(ResetStatsTip));

    /// <summary>Relê os nomes das teclas depois que o painel de Configurações salvou.</summary>
    public void RefreshKeys()
    {
        var s = settings.Load();
        captureVk = s.CaptureKey;
        overlayVk = s.OverlayKey;
        resetStatsVk = s.ResetStatsKey;
        ResetStatsKeyName = KeyNames.Of(s.ResetStatsKey);
        KeyName = KeyNames.Of(s.CaptureKey);
        OverlayKeyName = KeyNames.Of(s.OverlayKey);
    }

    /// <summary>
    /// Tecla apertada em qualquer lugar (jogo ou programa), na thread da interface: a de gravar liga e para a
    /// gravação, a do overlay mostra e esconde o overlay.
    /// </summary>
    public void OnKey(int vk)
    {
        if (vk == captureVk)
            ToggleCaptureCommand.Execute(null);
        else if (vk == overlayVk)
            OverlayEnabled = !OverlayEnabled;
        else if (vk == resetStatsVk)
            ResetStatsCommand.Execute(null);
    }

    /// <summary>Quanto tempo o aviso "Mínima, média e máxima zeradas" fica na tela.</summary>
    public static readonly TimeSpan ResetNoticeFor = TimeSpan.FromSeconds(4);

    public const string ResetDoneText = "Mínima, média e máxima zeradas";
    private DateTimeOffset resetShownAt;

    /// <summary>Zera só os números ao vivo do jogo aberto (o histórico não muda). Usada pelo botão e pela tecla.</summary>
    [RelayCommand]
    private void ResetStats()
    {
        if (!tracker.ResetStats())
        {
            Hint = NoGameHint;
            return;
        }
        Hint = ResetDoneText;
        resetShownAt = Now();
    }

    // ---- Relatório de jogos (para comparar configurações e PCs) ----

    /// <summary>Gera o relatório de jogos (null = todos, ou o processo de um jogo) e devolve o arquivo. Montado no App.</summary>
    public Func<string?, string>? MakeGamesReport { get; init; }
    /// <summary>Mostra o arquivo na pasta (Explorer). Montado no App.</summary>
    public Action<string>? RevealFile { get; init; }
    public bool CanReport => MakeGamesReport is not null;

    /// <summary>Anota no log um erro ao gerar o relatório. Montado no App.</summary>
    public Action<Exception>? LogReportError { get; init; }

    public ObservableCollection<ReportGameChoice> ReportGames { get; } = [new(null, "Todos os jogos")];
    [ObservableProperty] public partial string? ReportText { get; private set; }

    /// <summary>Jogos com partida ou gravação, do mais recente para o mais antigo (os marcados como "não é jogo" ficam de fora).</summary>
    public void RefreshReportGames()
    {
        var ignored = settings.Load().IgnoredGames;
        var found = store.LoadSessions().Select(s => (s.Game, s.StartedAt))
            .Concat(store.LoadCaptures().Select(c => (c.Game, c.StartedAt)))
            .Where(x => !GameDetector.DefaultExcluded.Contains(x.Game.ExeName) && !ignored.Contains(x.Game.ExeName, StringComparer.OrdinalIgnoreCase))
            .GroupBy(x => x.Game.ExeName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.MaxBy(x => x.StartedAt))
            .OrderByDescending(x => x.StartedAt)
            .Select(x => new ReportGameChoice(x.Game.ExeName, NameOf(x.Game).Replace("*", "").Trim()))
            .ToList();
        ReportGames.Clear();
        ReportGames.Add(new(null, "Todos os jogos"));
        foreach (var g in found)
            ReportGames.Add(g);
    }

    /// <summary>Item do menu RELATÓRIO: gera fora da tela; qualquer erro vira mensagem e vai para o log.</summary>
    [RelayCommand]
    private async Task ExportReportAsync(ReportGameChoice? choice)
    {
        if (MakeGamesReport is null)
            return;
        var label = choice?.Label ?? "Todos os jogos";
        ReportText = $"Gerando o relatório ({label})...";
        try
        {
            var file = await Task.Run(() => MakeGamesReport(choice?.Exe));
            ReportText = $"Relatório salvo ({label}) em Documentos > AfsBench > Relatórios. Abri a pasta e o relatório.";
            RevealFile?.Invoke(file);
        }
        catch (Exception ex)
        {
            LogReportError?.Invoke(ex);
            ReportText = ex is IOException or UnauthorizedAccessException
                ? "Não foi possível salvar o relatório agora. Tente de novo."
                : "Não deu para gerar o relatório: " + ex.Message;
        }
    }

    // ---- Nomes: o executável é a identidade; o nome mostrado vem do mapa de nomes escolhidos (nada guardado é reescrito) ----

    private IReadOnlyDictionary<string, string> customNames = new Dictionary<string, string>();

    /// <summary>Relê os nomes escolhidos (a Biblioteca também grava nesse mapa) e atualiza o que está na tela.</summary>
    public void RefreshNames()
    {
        if (settings is null)
            return; // modelo montado sem construtor (alguns testes do Shell)
        customNames = settings.Load().GameNames;
        ApplyNamesToRows();
    }

    /// <summary>Nome para mostrar de um jogo: o escolhido para o executável ou o do registro já limpo de medições.</summary>
    public string NameOf(GameInfo g) => GameNaming.Display(g.ExeName, g.Name, customNames);

    private void ApplyNamesToRows()
    {
        foreach (var c in Captures)
            c.Game = NameOf(c.Info);
        foreach (var s in Sessions)
            if (s.Info is { } g)
                s.Game = NameOf(g);
        UpdateLastSession();
        OnPropertyChanged(nameof(GameName));
        OnPropertyChanged(nameof(GameDetail));
    }

    /// <summary>
    /// Dá novo nome a um jogo (pelo executável): vale para todas as gravações e partidas dele, as de antes e as de
    /// depois. Nome vazio volta ao nome do registro. Os arquivos do histórico não são mexidos.
    /// </summary>
    public void RenameExe(string exe, string? newName)
    {
        if (string.IsNullOrWhiteSpace(exe))
            return;
        var s = settings.Load();
        var names = AppSettings.Editable(s.GameNames);
        if (string.IsNullOrWhiteSpace(newName))
            names.Remove(exe);
        else
            names[exe] = newName.Trim();
        if (!TrySave(s with { GameNames = names }))
            return;
        customNames = names;
        ApplyNamesToRows();
        RefreshReportGames();
        Hint = string.IsNullOrWhiteSpace(newName) ? "Nome original de volta" : "Nome salvo: vale em todo o histórico deste jogo";
    }

    private ArtRow Wire(ArtRow row)
    {
        row.RenameRequested = RenameExe;
        row.ChangeCoverRequested = r => ChangeGameCover?.Invoke(r.ExeName, r.Game) ?? Task.CompletedTask;
        row.RemoveCoverRequested = r => RemoveGameCover?.Invoke(r.ExeName, r.Game);
        return row;
    }

    // ---- Agora: o nome do jogo aberto, editável ----

    [ObservableProperty] public partial bool IsNowRenaming { get; private set; }
    [ObservableProperty] public partial string? NowRenameText { get; set; }

    [RelayCommand]
    private void StartNowRename()
    {
        if (nowGame is null)
            return;
        NowRenameText = GameName;
        IsNowRenaming = true;
    }

    [RelayCommand]
    private void ConfirmNowRename()
    {
        IsNowRenaming = false;
        if (nowGame is { } g)
            RenameExe(g.ExeName, NowRenameText);
    }

    [RelayCommand]
    private void CancelNowRename() => IsNowRenaming = false;

    // ---- Limpar histórico: confirmação na própria tela, em dois passos; nada some sem o segundo clique ----

    /// <summary>"capturas" ou "partidas" enquanto espera a confirmação de apagar; null = nada pedido.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConfirmingCaptures), nameof(ConfirmingSessions), nameof(NotConfirmingCaptures), nameof(NotConfirmingSessions))]
    public partial string? ClearAsked { get; private set; }

    public bool ConfirmingCaptures => ClearAsked == "capturas";
    public bool ConfirmingSessions => ClearAsked == "partidas";
    public bool NotConfirmingCaptures => !ConfirmingCaptures;
    public bool NotConfirmingSessions => !ConfirmingSessions;

    /// <summary>Resultado da última limpeza (ou do erro), mostrado no topo do Histórico.</summary>
    [ObservableProperty] public partial string? HistoryNotice { get; private set; }

    [RelayCommand]
    private void AskClearCaptures() => ClearAsked = Captures.Count == 0 ? null : "capturas";

    [RelayCommand]
    private void AskClearSessions() => ClearAsked = Sessions.Count == 0 ? null : "partidas";

    [RelayCommand]
    private void CancelClear() => ClearAsked = null;

    [RelayCommand]
    private void ConfirmClear()
    {
        var what = ClearAsked;
        ClearAsked = null;
        if (what is null)
            return;
        try
        {
            if (what == "capturas")
            {
                var n = store.ClearCaptures();
                Captures.Clear();
                HistoryNotice = $"{n} gravações apagadas.";
            }
            else
            {
                var n = store.ClearSessions();
                Sessions.Clear();
                UpdateLastSession();
                RefreshReportGames();
                HistoryNotice = $"{n} partidas apagadas.";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            HistoryNotice = "Não deu para apagar tudo agora (algum arquivo está em uso). Tente de novo.";
        }
    }

    public void Start()
    {
        tracker.SetIgnored(settings.Load().IgnoredGames);
        customNames = settings.Load().GameNames;
        RefreshReportGames();
        foreach (var c in store.LoadCaptures())
            Captures.Add(ToRow(c));
        foreach (var s in store.LoadSessions())
        {
            records.Add(s);
            Sessions.Add(ToRow(s));
        }

        UpdateLastSession();
        tracker.Updated += live => post(() => Apply(live));
        tracker.CaptureSaved += r => post(() => OnCaptureSaved(r));
        tracker.SessionSaved += r => post(() => { records.Add(r); Sessions.Insert(0, ToRow(r)); UpdateLastSession(); RefreshRowArt(); RefreshReportGames(); });
        // A captura caiu no meio e não voltou: avisa na tela, em vez de ficar sem FPS calado.
        tracker.FramesStopped += reason => post(() =>
        {
            unavailable = true;
            Status = $"Medição de FPS parou: {reason}. Feche e abra o AfsBench para voltar a medir.";
        });
        if (tracker.Start() is { } error)
        {
            unavailable = true;
            Status = $"Medição de FPS indisponível: {error}";
        }
    }

    // ---- Medir o custo do overlay: 4 rodadas de 1 minuto (ligado, desligado, ligado, desligado) ----
    private OverlayCostMeter? costMeter;
    private bool overlayBeforeCost;

    /// <summary>Relógio (trocável nos testes) e tamanho das rodadas.</summary>
    public Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.UtcNow;
    public TimeSpan CostRound { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan CostSettle { get; init; } = TimeSpan.FromSeconds(5);

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CostButtonText))] public partial bool IsMeasuringCost { get; private set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CostButtonText))] public partial string? CostText { get; private set; }
    public string CostButtonText => IsMeasuringCost ? "Parar medição" : CostText is null ? "Medir" : "Medir de novo";

    [RelayCommand]
    private void MeasureCost()
    {
        if (IsMeasuringCost)
        {
            StopCost("Medição parada.");
            return;
        }
        if (CurrentGameExe is null)
        {
            CostText = "Abra um jogo primeiro e fique num lugar parado (ou numa cena que se repete).";
            return;
        }
        overlayBeforeCost = OverlayEnabled;
        costMeter = new OverlayCostMeter(CostRound, CostSettle);
        costMeter.Start(Now());
        IsMeasuringCost = true;
        OverlayEnabled = true;
        CostText = CostProgress();
    }

    private void CostTick(LiveGameState live)
    {
        if (costMeter is null)
            return;
        if (live.Game is null)
        {
            StopCost("O jogo fechou no meio da medição. Tente de novo com ele aberto.");
            return;
        }
        if (costMeter.Add(Now(), live.CurrentFps))
        {
            if (costMeter.Done)
            {
                var result = costMeter.Result();
                StopCost(result is null ? "Faltou leitura de FPS em alguma rodada (menu ou tela de carregamento?). Tente de novo jogando." : CostSummary(result));
                return;
            }
            OverlayEnabled = costMeter.OverlayOn;
        }
        CostText = CostProgress();
    }

    private string CostProgress()
    {
        var left = costMeter!.Remaining(Now());
        return $"Medindo: rodada {costMeter.Round + 1} de {OverlayCostMeter.Rounds}, overlay {(costMeter.OverlayOn ? "ligado" : "desligado")}, " +
               $"faltam {Math.Max(0, (int)left.TotalSeconds)} s nesta rodada. Fique parado no mesmo lugar.";
    }

    private void StopCost(string text)
    {
        costMeter = null;
        IsMeasuringCost = false;
        OverlayEnabled = overlayBeforeCost;
        CostText = text;
    }

    public static string CostSummary(OverlayCostResult r)
    {
        var pt = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
        var head = $"Com overlay: {r.OnAvg.ToString("0", pt)} FPS. Sem: {r.OffAvg.ToString("0", pt)} FPS. ";
        if (r.Unreliable)
            return head + $"O jogo variou {r.NoisePct.ToString("0.#", pt)}% sozinho entre rodadas iguais: não dá para concluir. " +
                   "Tente de novo parado num lugar só (sem câmera mexendo).";
        // FPS quase igual o tempo todo costuma ser limite de FPS ou V-Sync: o overlay cabe na folga da placa.
        var capped = Math.Abs(r.OffAvg - Math.Round(r.OffAvg / 10) * 10) <= 4 && r.NoisePct < 3
            ? " Se o jogo tem limite de FPS ou V-Sync, isso mostra que o overlay não derruba abaixo do limite; para o custo puro, deixe o FPS ilimitado e meça de novo."
            : "";
        if (Math.Abs(r.CostPct) < 1)
            return head + "O overlay não faz diferença que dê para medir (menos de 1%)." + capped;
        if (r.WithinNoise)
            return head + $"A diferença cabe na variação natural do jogo ({r.NoisePct.ToString("0.#", pt)}%): o overlay custa no máximo isso, provavelmente nada." + capped;
        return r.CostFps > 0
            ? head + $"O overlay custa cerca de {r.CostFps.ToString("0.#", pt)} FPS ({r.CostPct.ToString("0.#", pt)}%)."
            : head + "Com o overlay ficou até um pouco mais alto: na prática, não custa nada.";
    }

    public void Apply(LiveGameState live)
    {
        CostTick(live);
        if (unavailable)
            return;
        IsRecording = live.CaptureElapsed is not null;
        if (Hint == ResetDoneText && Now() - resetShownAt >= ResetNoticeFor)
            Hint = null;
        if (CaptureJustSaved && (IsRecording || Now() - captureSavedAt >= SavedNoticeFor))
            CaptureJustSaved = false;
        FullscreenWarning = live.ExclusiveFullscreen ? ExclusiveFullscreenText : null;
        BottleneckLine = live.Warning is { } w ? $"Gargalo agora: {w.Title} · {w.Detail}" : null;
        BottleneckAdvice = live.Warning is { } adv ? BottleneckAnalyzer.Advice(adv.Kind) : null;
        if (live.Game is not null && Hint == NoGameHint)
            Hint = null;
        CurrentGameExe = live.Game?.ExeName;
        CurrentFps = live.CurrentFps is { } f ? Whole(f) : "-";
        var summary = live.Capture ?? live.Session;
        SessionLine = summary is null ? "-"
            : $"MÍN {Whole(summary.Min)} · MÉD {Whole(summary.Average)} · MÁX {Whole(summary.Max)} · 1% LOW {Whole(summary.OnePercentLow)}";
        SessionMin = summary is null ? "-" : Whole(summary.Min);
        SessionAvg = summary is null ? "-" : Whole(summary.Average);
        SessionMax = summary is null ? "-" : Whole(summary.Max);
        SessionLow = summary is null ? "-" : Whole(summary.OnePercentLow);
        Status = live switch
        {
            { CaptureElapsed: { } t } => $"Gravando {(int)t.TotalMinutes:00}:{t.Seconds:00}",
            { Game: { } g } => string.Join(", ", new[] { $"Jogando: {NameOf(g)}", ResolutionText(g), g.RefreshHz is { } hz ? $"{hz} Hz" : "" }
                .Where(p => p.Length > 0)),
            _ => "Nenhum jogo detectado",
        };
        ApplyNow(live);
    }

    public void OnCaptureSaved(CaptureRecord r)
    {
        Captures.Insert(0, ToRow(r));
        RefreshRowArt();
        captureSavedAt = Now();
        CaptureJustSaved = true;
    }

    [RelayCommand]
    private void ToggleCapture()
    {
        var result = tracker.ToggleCapture();
        if (result == CaptureResult.Started)
            CaptureJustSaved = false;
        Hint = result switch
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

    /// <summary>"Não é jogo": o app em primeiro plano (player de vídeo, editor...) deixa de ser reconhecido como jogo.</summary>
    [RelayCommand]
    private void NotAGame()
    {
        if (tracker.IgnoreCurrentGame() is not { } exe)
        {
            Hint = "Nenhum jogo reconhecido agora";
            return;
        }
        var s = settings.Load();
        if (TrySave(s with { IgnoredGames = [.. s.IgnoredGames, exe] }))
            Hint = $"{exe} não será mais tratado como jogo";
        CurrentGameExe = null;
        Status = "Nenhum jogo detectado";
    }

    /// <summary>Grava as configurações sem derrubar o programa se o arquivo estiver preso (antivírus, outro programa).</summary>
    private bool TrySave(AppSettings s)
    {
        try
        {
            settings.Save(s);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Hint = "Não foi possível salvar as configurações agora. Tente de novo.";
            return false;
        }
    }

    [RelayCommand]
    private void RenameGame()
    {
        if (CurrentGameExe is not { } exe || string.IsNullOrWhiteSpace(RenameText))
            return;
        RenameExe(exe, RenameText);
        RenameText = null;
    }

    private void NoteChanged(CaptureRow row)
    {
        store.UpdateNote(row.Id, row.Note);
        var s = settings.Load();
        var notes = AppSettings.Editable(s.GameNotes);
        if (string.IsNullOrWhiteSpace(row.Note))
            notes.Remove(row.ExeName);
        else
            notes[row.ExeName] = row.Note.Trim();
        TrySave(s with { GameNotes = notes });
    }

    /// <summary>"Última partida: ..." numa linha (jogo, duração, média e 1% baixo, e o gargalo quando houve).</summary>
    private void UpdateLastSession() => LastSessionLine = Sessions.FirstOrDefault() is { } r
        ? $"Última partida: {r.Game}, {r.Duration}, média {r.Average} fps, 1% baixo {r.Low}" + (r.HasBottleneckTag ? $". Gargalo: {r.BottleneckTag}" : "")
        : null;

    private SessionRow ToRow(GameSessionRecord r)
    {
        var d = r.EndedAt - r.StartedAt;
        return (SessionRow)Wire(new SessionRow(r.StartedAt.ToLocalTime().ToString("dd/MM HH:mm", CultureInfo.InvariantCulture), NameOf(r.Game),
            d.TotalHours >= 1 ? $"{(int)d.TotalHours}h{d.Minutes:00}" : $"{(int)d.TotalMinutes} min", ResolutionText(r.Game),
            Whole(r.Fps.Min), Whole(r.Fps.Average), Whole(r.Fps.Max), Whole(r.Fps.OnePercentLow), HardwareText(r.Gpu, r.Cpu),
            string.Join(" · ", r.Bottlenecks ?? []), r.Game) { TipsSource = () => Diagnose(r).ToShortText(), Ai = Ai is { } svc ? new AiExplainState(() => svc.AnalyzeAsync(r, NameOf(r.Game), ExtraFor(r)), "Explicar esta partida com IA") { Enabled = svc.Enabled } : null });
    }

    private CaptureRow ToRow(CaptureRecord r)
    {
        var row = new CaptureRow(r, NoteChanged) { Game = NameOf(r.Game) };
        Wire(row);
        return row;
    }

    internal static string Whole(double v) => Math.Round(v).ToString("0", CultureInfo.InvariantCulture);

    internal static string ResolutionText(GameInfo g) => g.Width is { } w && g.Height is { } h ? $"{w}×{h}" : "";

    internal static string HardwareText(string? gpu, string? cpu) =>
        string.Join(" + ", new[] { gpu, cpu }.Where(x => !string.IsNullOrWhiteSpace(x)));
}
