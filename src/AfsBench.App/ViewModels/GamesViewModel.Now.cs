using System.Globalization;
using AfsBench.App.Presentation;
using AfsBench.Core.Games;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Jogos > Agora com quadros (docs/design-salvo/jogos/agora-quadros.html, versão 2): a faixa com a capa, o nome e o
/// tempo, o aviso de gargalo, os quadros do FPS (com a linha do último minuto) e os das peças.
/// </summary>
public sealed partial class GamesViewModel
{
    /// <summary>Escala da linha do FPS no modelo aprovado; um jogo fora dela usa a faixa dele.</summary>
    public const double FpsScaleMin = 150, FpsScaleMax = 400;

    /// <summary>Um ponto por segundo: 60 pontos são o último minuto.</summary>
    public const int LastMinutePoints = 60;

    private static readonly TimeSpan PointEvery = TimeSpan.FromSeconds(1);
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private GameInfo? nowGame;
    private DateTimeOffset nowStarted;
    private DateTimeOffset? lastPoint;
    private string? artExe;

    /// <summary>FPS do último minuto (o mesmo anel o tempo todo; null corta a linha).</summary>
    public RollingSeries FpsSpark { get; } = new(LastMinutePoints);

    [ObservableProperty] public partial double FpsSparkMin { get; private set; } = FpsScaleMin;
    [ObservableProperty] public partial double FpsSparkMax { get; private set; } = FpsScaleMax;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GameName), nameof(GameDetail), nameof(ShowNowTile), nameof(ShowPlaceholder), nameof(NowInitial), nameof(NowTileBrush))]
    public partial bool HasGame { get; private set; }

    /// <summary>Nome do jogo aberto: o escolhido pelo usuário (pelo executável) ou o do jogo sem as medições do título da janela.</summary>
    public string GameName => nowGame is { } g ? NameOf(g) : "Nenhum jogo aberto";

    /// <summary>Quadradinho colorido com a letra, para o jogo aberto que ainda não tem imagem; sem jogo fica o ícone de controle.</summary>
    public bool ShowNowTile => HasGame && NoArt;
    public bool ShowPlaceholder => !HasGame && NoArt;
    public string NowInitial => GameName.FirstOrDefault(char.IsLetterOrDigit) is var c && c != default ? char.ToUpperInvariant(c).ToString() : "?";
    public Avalonia.Media.IBrush NowTileBrush => CoverBrushes.Solid(CoverColors.FromName(GameName));

    /// <summary>Processo, resolução e Hz do jogo; sem jogo, a situação (inclusive a medição indisponível).</summary>
    public string GameDetail => nowGame is { } g
        ? string.Join(", ", new[] { g.ExeName, ResolutionText(g), g.RefreshHz is { } hz ? $"{hz} Hz" : "" }.Where(p => p.Length > 0))
        : Status;

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(GameDetail));

    /// <summary>"jogando há 34:12" ou "gravando 00:42"; null sem jogo.</summary>
    [ObservableProperty] public partial string? PlayingText { get; private set; }

    /// <summary>Título do aviso de gargalo em frase simples (o do overlay vem em caixa alta).</summary>
    [ObservableProperty] public partial string? BottleneckTitle { get; private set; }

    // ---- Quadros das peças (dos sensores) ----
    [ObservableProperty] public partial string? ThreadValue { get; private set; }
    [ObservableProperty] public partial string? ThreadSub { get; private set; }
    [ObservableProperty] public partial string? GpuLoadValue { get; private set; }
    [ObservableProperty] public partial string CpuTempValue { get; private set; } = "-";
    [ObservableProperty] public partial string GpuTempValue { get; private set; } = "-";

    // ---- Capa do jogo aberto ----

    /// <summary>Imagem do jogo aberto (a da Biblioteca); null = ainda não tem. Montado no App.</summary>
    public Func<GameInfo, GameArtImage?>? FindArt { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoverImage), nameof(IconImage), nameof(HasCover), nameof(HasLogo), nameof(NowLogoBackdrop), nameof(HasIcon), nameof(NoArt), nameof(ShowNowTile), nameof(ShowPlaceholder))]
    public partial GameArtImage? Art { get; private set; }

    public Avalonia.Media.IImage? CoverImage => Art is { IsCover: true } a ? a.Image : null;
    public Avalonia.Media.IImage? IconImage => Art is { IsCover: false } a ? a.Image : null;
    public bool HasCover => Art is { IsCover: true, Transparent: false };
    /// <summary>Capa com fundo transparente (logo): inteira, centralizada sobre o degradê.</summary>
    public bool HasLogo => Art is { IsCover: true, Transparent: true };
    public Avalonia.Media.IBrush NowLogoBackdrop => CoverBrushes.Gradient(Art?.Accent ?? CoverColors.FromName(GameName));

    /// <summary>Escolher a imagem do jogo (por executável e nome mostrado). Montado no App.</summary>
    public Func<string, string, Task>? ChangeGameCover { get; set; }
    public Action<string, string>? RemoveGameCover { get; set; }

    [RelayCommand]
    private Task ChangeNowCover() => nowGame is { } g ? ChangeGameCover?.Invoke(g.ExeName, NameOf(g)) ?? Task.CompletedTask : Task.CompletedTask;

    [RelayCommand]
    private void RemoveNowCover()
    {
        if (nowGame is { } g)
            RemoveGameCover?.Invoke(g.ExeName, NameOf(g));
    }

    /// <summary>Mostra um aviso curto na tela de Jogos.</summary>
    public void ShowHint(string text) => Hint = text;

    /// <summary>Depois de trocar ou tirar a imagem de um jogo: as linhas dele e o Agora pegam a imagem de novo.</summary>
    public void ReloadArt(string exe)
    {
        foreach (var c in Captures.Where(c => string.Equals(c.ExeName, exe, StringComparison.OrdinalIgnoreCase)))
            c.Art = null;
        foreach (var s in Sessions.Where(s => string.Equals(s.ExeName, exe, StringComparison.OrdinalIgnoreCase)))
            s.Art = null;
        if (string.Equals(artExe, exe, StringComparison.OrdinalIgnoreCase))
        {
            artExe = null;
            Art = null;
        }
        RefreshRowArt();
        if (nowGame is { } g && string.Equals(g.ExeName, exe, StringComparison.OrdinalIgnoreCase) && FindArt?.Invoke(g) is { } found)
        {
            artExe = g.ExeName;
            Art = found;
        }
    }
    public bool HasIcon => Art is { IsCover: false };
    public bool NoArt => Art is null;

    /// <summary>Ao abrir o Histórico, cada linha pega a capa do jogo (a Biblioteca carrega as imagens depois da tela).</summary>
    partial void OnTabChanged(string value)
    {
        if (value is "historico" or "agora")
            RefreshNames(); // a Biblioteca também grava nomes (ao adicionar um jogo)
        if (value == "historico")
            RefreshRowArt();
        else if (value == "ram")
            RamMode?.RefreshStatus();
    }

    /// <summary>Dá a capa às linhas que ainda não têm (ao abrir a aba, ao entrar linha nova e quando a Biblioteca termina de ler).</summary>
    public void RefreshRowArt()
    {
        if (FindArt is null)
            return;
        var cache = new Dictionary<string, GameArtImage?>(StringComparer.CurrentCultureIgnoreCase);
        GameArtImage? Of(GameInfo g) => cache.TryGetValue(g.ExeName + "|" + g.Name, out var a) ? a : cache[g.ExeName + "|" + g.Name] = FindArt(g);
        // Linha só com ícone (ou sem nada) pega a capa quando ela chega.
        foreach (var c in Captures)
            if (c.Art is not { IsCover: true } && Of(c.Info) is { } a)
                c.Art = a;
        foreach (var r in Sessions)
            if (r.Info is { } g && r.Art is not { IsCover: true } && Of(g) is { } a)
                r.Art = a;
    }

    // ---- Momentos de gargalo da partida: "processador segurou de 05:12 a 06:40" (o analisador só guarda o total) ----

    /// <summary>Momentos mais curtos que isso não entram na lista (o aviso já espera 2 s para trocar).</summary>
    public static readonly TimeSpan MinMoment = TimeSpan.FromSeconds(3);

    /// <summary>Quantos momentos aparecem (os mais recentes).</summary>
    public const int MomentsShown = 4;

    private readonly List<(Bottleneck Kind, TimeSpan From, TimeSpan? To)> moments = [];

    /// <summary>"Nesta partida: processador segurou de 05:12 a 06:40"; null enquanto não houve gargalo.</summary>
    [ObservableProperty] public partial string? BottleneckMoments { get; private set; }

    /// <summary>Começo da frase de cada momento.</summary>
    public static string MomentLabel(Bottleneck kind) => kind switch
    {
        Bottleneck.TermicoGpu => "placa de vídeo esquentou",
        Bottleneck.TermicoCpu => "processador esquentou",
        Bottleneck.Vram => "memória da placa encheu",
        Bottleneck.Gpu => "placa de vídeo segurou",
        Bottleneck.Cpu => "processador segurou",
        Bottleneck.Ram => "RAM quase cheia",
        Bottleneck.FpsTravado => "FPS preso no limite",
        _ => "FPS acima do que a tela mostra",
    };

    /// <summary>Abre e fecha momentos conforme o gargalo de agora muda. <paramref name="at"/> é o tempo desde que o jogo abriu.</summary>
    private void TrackMoments(Bottleneck? kind, bool newGame, TimeSpan at)
    {
        if (newGame)
            moments.Clear();
        var changed = newGame;
        if (moments.Count > 0 && moments[^1].To is null && moments[^1].Kind != kind)
        {
            moments[^1] = moments[^1] with { To = at };
            changed = true;
        }
        if (kind is { } k && (moments.Count == 0 || moments[^1].To is not null))
        {
            moments.Add((k, at, null));
            changed = true;
        }
        if (!changed)
            return;
        var shown = moments.Where(m => m.To is null || m.To - m.From >= MinMoment).TakeLast(MomentsShown)
            .Select(m => $"{MomentLabel(m.Kind)} de {Clock(m.From)} " + (m.To is { } to ? $"a {Clock(to)}" : "até agora")).ToList();
        BottleneckMoments = shown.Count == 0 ? null : "Nesta partida: " + string.Join("; ", shown);
    }

    /// <summary>Frase do título do aviso de gargalo.</summary>
    public static string BottleneckHeadline(Bottleneck kind) => kind switch
    {
        Bottleneck.TermicoGpu => "A placa de vídeo está esquentando",
        Bottleneck.TermicoCpu => "O processador está esquentando",
        Bottleneck.Vram => "A memória da placa de vídeo encheu",
        Bottleneck.Gpu => "A placa de vídeo está segurando o FPS",
        Bottleneck.Cpu => "O processador está segurando o FPS",
        Bottleneck.Ram => "A memória RAM está quase cheia",
        Bottleneck.FpsTravado => "O FPS está preso num limite",
        _ => "O jogo faz mais FPS do que a tela mostra",
    };

    /// <summary>
    /// Escala da linha do FPS: 150 a 400 enquanto tudo cabe nela; senão a faixa do próprio jogo, com uma folga e em
    /// dezenas redondas (um jogo travado em 60 fica no meio da linha, não colado no chão).
    /// </summary>
    public static (double Min, double Max) FpsScale(IEnumerable<double?> values)
    {
        var v = values.Where(x => x is { } d && double.IsFinite(d)).Select(x => x!.Value).ToList();
        if (v.Count == 0)
            return (FpsScaleMin, FpsScaleMax);
        double lo = v.Min(), hi = v.Max();
        if (lo >= FpsScaleMin && hi <= FpsScaleMax)
            return (FpsScaleMin, FpsScaleMax);
        var pad = Math.Max((hi - lo) * 0.15, 5);
        return (Math.Max(0, Math.Floor((lo - pad) / 10) * 10), Math.Ceiling((hi + pad) / 10) * 10);
    }

    /// <summary>Leitura dos sensores (na thread da interface): os quadros da thread, da placa e das temperaturas.</summary>
    public void OnSensors(SensorSnapshot s)
    {
        ThreadValue = SensorPicker.CpuMaxCoreLoad(s) is { } t ? Whole(t) : null;
        ThreadSub = SensorPicker.CpuBusiestCore(s)?.ToLower(PtBr);
        GpuLoadValue = SensorPicker.GpuLoad(s) is { } g ? Whole(g) : null;
        CpuTempValue = SensorPicker.CpuTemp(s) is { } ct ? Whole(ct) : "-";
        GpuTempValue = SensorPicker.GpuTemp(s) is { } gt ? Whole(gt) : "-";
    }

    private void ApplyNow(LiveGameState live)
    {
        var now = Now();
        var newGame = live.Game is not null && live.Game.ExeName != nowGame?.ExeName;
        TrackMoments(live.Game is null ? null : live.Warning?.Kind, newGame, newGame ? TimeSpan.Zero : now - nowStarted);
        if (live.Game?.ExeName != nowGame?.ExeName)
        {
            nowStarted = now;
            FpsSpark.Clear();
            lastPoint = null;
        }
        nowGame = live.Game;
        HasGame = live.Game is not null;
        OnPropertyChanged(nameof(GameName));
        OnPropertyChanged(nameof(NowInitial));
        OnPropertyChanged(nameof(NowTileBrush));
        OnPropertyChanged(nameof(GameDetail));
        PlayingText = live switch
        {
            { Game: null } => null,
            { CaptureElapsed: { } rec } => "gravando " + Clock(rec),
            _ => "jogando há " + Clock(now - nowStarted),
        };
        BottleneckTitle = live.Warning is { } w ? BottleneckHeadline(w.Kind) : null;

        if (lastPoint is not { } last || now - last >= PointEvery || now < last)
        {
            lastPoint = now;
            FpsSpark.Push(live.Game is null ? null : live.CurrentFps);
            (FpsSparkMin, FpsSparkMax) = FpsScale(FpsSpark);
        }

        if (live.Game is not { } game)
        {
            artExe = null;
            Art = null;
            return;
        }
        if (!string.Equals(artExe, game.ExeName, StringComparison.OrdinalIgnoreCase))
        {
            artExe = game.ExeName;
            Art = null;
            artTriedAt = null;
        }
        // Até achar (a Biblioteca pode carregar depois), procura de novo; achou, não procura mais. A procura lê o disco e a
        // lista de processos na thread da interface, então não vai a cada leitura.
        if (Art is { IsCover: true } || FindArt is null || (artTriedAt is { } tried && now - tried < ArtRetry && now >= tried))
            return;
        artTriedAt = now;
        if (FindArt(game) is { } found)
            Art = found;
    }

    private static readonly TimeSpan ArtRetry = TimeSpan.FromSeconds(15);
    private DateTimeOffset? artTriedAt;

    private static string Clock(TimeSpan t)
    {
        if (t < TimeSpan.Zero)
            t = TimeSpan.Zero;
        return t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";
    }
}
