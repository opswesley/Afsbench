namespace AfsBench.Core.Settings;

/// <summary>Jogo adicionado à mão: o nome, o arquivo que abre ele (.exe, .jar ou atalho) e de onde veio (texto livre).</summary>
public sealed record ManualGame(string Name, string Path, string? Store = null);

/// <summary>
/// Jogo que o usuário colocou em Jogos > FPS esperado por conta própria: copia a exigência de um jogo do catálogo
/// (<see cref="SimilarTo"/>) e multiplica pelo quanto é mais leve (abaixo de 1) ou mais pesado (acima de 1).
/// </summary>
public sealed record CustomEstimateGame(string Name, string SimilarTo, double Heaviness = 1.0)
{
    public const int MaxCount = 40, MaxNameLength = 60;
    public const double MinHeaviness = 0.6, MaxHeaviness = 1.6;

    /// <summary>Corrige o jogo (nome aparado, parecido com um jogo do catálogo, peso entre 0,6x e 1,6x); null quando não dá para usar.</summary>
    public CustomEstimateGame? Normalized()
    {
        var name = (Name ?? "").Trim();
        if (name.Length == 0)
            return null;
        if (name.Length > MaxNameLength)
            name = name[..MaxNameLength].TrimEnd();
        var similar = AfsBench.Core.Games.FpsEstimator.Games.FirstOrDefault(g => g.Name.Equals((SimilarTo ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        if (similar is null)
            return null;
        var weight = double.IsFinite(Heaviness) ? Math.Round(Math.Clamp(Heaviness, MinHeaviness, MaxHeaviness), 2) : 1.0;
        return new CustomEstimateGame(name, similar.Name, weight);
    }
}

public sealed record AppSettings
{
    public const int MinIntervalMs = 250;
    /// <summary>A proteção dos testes depende das leituras: mais devagar que 1 s ela demora a agir.</summary>
    public const int MaxIntervalMs = 1000;
    private static readonly string[] Themes = ["escuro", "claro", "sistema"];

    /// <summary>Jeitos de mostrar o FPS esperado (o padrão é o primeiro).</summary>
    public static readonly IReadOnlyList<string> EstimateViews = ["capas", "tabela"];

    /// <summary>Ambientes de cor do visual (o padrão é o primeiro).</summary>
    public static readonly IReadOnlyList<string> Ambientes = ["noite", "cobre", "vidro", "papel", "blocos", "areia", "floresta", "rosaneon", "oceano", "vinhoeouro", "pretopuro", "ultravioleta", "personalizado"];

    /// <summary>Skins (jeito e forma do visual, independente da cor); o padrão é o primeiro.</summary>
    public static readonly IReadOnlyList<string> Skins = ["padrao", "reto", "macio", "contorno", "vidro"];

    public int MonitoringIntervalMs { get; init; } = 1000;
    /// <summary>Modo: "escuro", "claro" ou "sistema" (igual ao Windows).</summary>
    public string Theme { get; init; } = "escuro";

    /// <summary>Ambiente de cor escolhido, um dos <see cref="Ambientes"/>.</summary>
    public string Ambiente { get; init; } = "noite";

    /// <summary>Skin escolhida, uma das <see cref="Skins"/>: muda a forma (cantos, linhas, sombras), não as cores.</summary>
    public string Skin { get; init; } = "padrao";

    /// <summary>Cores do ambiente "personalizado", escolhidas à mão em Aparência.</summary>
    public CustomTheme CustomTheme { get; init; } = CustomTheme.Default;
    /// <summary>Jeito de mostrar Jogos > FPS esperado: "capas" (padrão) ou "tabela".</summary>
    public string EstimateView { get; init; } = "capas";

    public IReadOnlyList<string> ProtectedComponentIds { get; init; } = [];

    public const int DefaultCaptureKey = 0x2D; // Insert
    public const int DefaultOverlayKey = 0x91; // Scroll Lock: quase nenhum jogo usa
    public const int DefaultResetStatsKey = 0x2E; // Delete
    public const int MaxNoteLength = 200;

    /// <summary>Código virtual da tecla que inicia e para a captura de benchmark nos jogos.</summary>
    public int CaptureKey { get; init; } = DefaultCaptureKey;

    /// <summary>
    /// Proteção de temperatura dos testes e benchmarks. Ligada de fábrica: o teste para sozinho no limite da CPU/GPU.
    /// Desligada, o teste vai até o fim (ou até o usuário parar) e só avisa; a temperatura continua aparecendo.
    /// </summary>
    public bool ThermalProtection { get; init; } = true;

    /// <summary>Código virtual da tecla que liga e desliga o overlay.</summary>
    public int OverlayKey { get; init; } = DefaultOverlayKey;

    /// <summary>Código virtual da tecla que zera a mínima, a média e a máxima do jogo aberto (não apaga o histórico).</summary>
    public int ResetStatsKey { get; init; } = DefaultResetStatsKey;

    /// <summary>Nome do processo do jogo -> nome dado pelo usuário.</summary>
    public IReadOnlyDictionary<string, string> GameNames { get; init; } = new Dictionary<string, string>();

    /// <summary>Jogo da biblioteca (chave do jogo: o endereço de abrir ou a pasta) -> nome escolhido pelo usuário (para jogos que vêm com nome sujo).</summary>
    public IReadOnlyDictionary<string, string> LibraryNames { get; init; } = new Dictionary<string, string>();

    /// <summary>Chaves dos itens que o usuário tirou da biblioteca (programas que não são jogos); o item continua no PC e dá para trazer de volta.</summary>
    public IReadOnlyList<string> LibraryHidden { get; init; } = [];

    /// <summary>Nome do processo do jogo -> última anotação usada numa captura.</summary>
    public IReadOnlyDictionary<string, string> GameNotes { get; init; } = new Dictionary<string, string>();

    public OverlaySettings Overlay { get; init; } = new();

    /// <summary>Modo RAM: exceções e se reabre os programas ao desligar.</summary>
    public RamModeSettings RamMode { get; init; } = new();

    /// <summary>Aviso no canto da tela ao conectar ou desconectar pendrive, HD externo ou dispositivo USB.</summary>
    public bool DeviceToasts { get; init; } = true;

    /// <summary>Atualizar sozinho ao abrir (só com o programa parado). Ligado de fábrica.</summary>
    public bool AutoUpdate { get; init; } = true;

    /// <summary>Última versão que a atualização automática tentou instalar (evita tentar de novo em laço se a troca voltou atrás).</summary>
    public string? LastAutoUpdateTry { get; init; }

    /// <summary>Versão cujo download ou preparo falhou, e quantas vezes seguidas.</summary>
    public string? FailedUpdateVersion { get; init; }
    public int FailedUpdateCount { get; init; }

    public DateTimeOffset? FailedUpdateAt { get; init; }

    /// <summary>
    /// Depois de tantas falhas a atualização automática dá um tempo nessa versão (o botão continua valendo). Não é para
    /// sempre: três aberturas sem internet não podem deixar o PC sem atualização.
    /// </summary>
    public const int MaxUpdateFailures = 3;

    public static readonly TimeSpan UpdateRetryPause = TimeSpan.FromDays(3);

    public bool AutoUpdateGivenUp(string version, DateTimeOffset now) =>
        FailedUpdateVersion == version && FailedUpdateCount >= MaxUpdateFailures
        && FailedUpdateAt is { } at && now - at < UpdateRetryPause;

    public AppSettings WithUpdateFailure(string version, DateTimeOffset now) => this with
    {
        FailedUpdateVersion = version,
        FailedUpdateCount = FailedUpdateVersion == version ? FailedUpdateCount + 1 : 1,
        FailedUpdateAt = now,
    };

    /// <summary>Modo leve (PC fraco): sem brilho, desfoque, sombras e animações nas telas e no overlay. Desligado por padrão.</summary>
    public bool LightMode { get; init; }

    /// <summary>Jogos que o usuário adicionou à Biblioteca à mão (portáteis, outros launchers).</summary>
    public IReadOnlyList<ManualGame> ManualGames { get; init; } = [];

    /// <summary>Pastas de jogos que o usuário pôs (a Biblioteca procura jogos dentro delas, além das padrão de cada unidade).</summary>
    public IReadOnlyList<string> GameFolders { get; init; } = [];

    /// <summary>Pastas de jogos padrão que o usuário tirou da procura.</summary>
    public IReadOnlyList<string> GameFoldersIgnored { get; init; } = [];

    /// <summary>Chave do SteamGridDB (opcional). Vazia = desligado. Fica só neste PC e nunca vai para o registro de erros.</summary>
    public string SteamGridDbKey { get; init; } = "";

    /// <summary>Nome do processo do jogo -> onde o .exe estava na última vez que o AfsBench o viu aberto (para achar o ícone dele).</summary>
    public IReadOnlyDictionary<string, string> GameExePaths { get; init; } = new Dictionary<string, string>();

    /// <summary>Jeito de abrir cada jogo da Biblioteca (chave: <see cref="AfsBench.Core.Games.LaunchProfile.KeyOf"/>).</summary>
    public IReadOnlyDictionary<string, AfsBench.Core.Games.LaunchProfile> LaunchProfiles { get; init; } =
        new Dictionary<string, AfsBench.Core.Games.LaunchProfile>();

    /// <summary>Onde o balão do assistente ficou na janela, de 0 a 1 (esquerda/cima = 0). O usuário arrasta; o padrão é no canto de baixo à direita.</summary>
    public double AiBubbleX { get; init; } = 1;

    public double AiBubbleY { get; init; } = 0.8;

    /// <summary>Assistente de IA (opcional, desligado de fábrica). Cada pessoa usa a própria chave.</summary>
    public AfsBench.Core.Ai.AiSettings Ai { get; init; } = new();

    /// <summary>Jogos que o usuário somou ao FPS esperado (os que faltam no catálogo).</summary>
    public IReadOnlyList<CustomEstimateGame> CustomEstimateGames { get; init; } = [];

    /// <summary>Processos que o usuário marcou como "não é jogo".</summary>
    public IReadOnlyList<string> IgnoredGames { get; init; } = [];


    /// <summary>As três teclas de atalho válidas e diferentes entre si; a que sobra repetida volta ao padrão (ou a outro livre).</summary>
    private (int Capture, int Overlay, int Reset) NormalizedKeys()
    {
        var capture = KeyNames.CanBeShortcut(CaptureKey) ? CaptureKey : DefaultCaptureKey;
        var overlay = KeyNames.CanBeShortcut(OverlayKey) && OverlayKey != capture ? OverlayKey : FirstFree(DefaultOverlayKey, capture);
        var reset = KeyNames.CanBeShortcut(ResetStatsKey) && ResetStatsKey != capture && ResetStatsKey != overlay
            ? ResetStatsKey : FirstFree(DefaultResetStatsKey, capture, overlay);
        return (capture, overlay, reset);
    }

    private static int FirstFree(int preferred, params int[] taken) =>
        new[] { preferred, DefaultCaptureKey, DefaultOverlayKey, DefaultResetStatsKey }.First(k => !taken.Contains(k));

    private static List<string> CleanPaths(IReadOnlyList<string>? paths) =>
        [.. (paths ?? []).Where(p => !string.IsNullOrWhiteSpace(p) && p.Length <= 400).Select(p => p.Trim() is var q && q.Length > 3 ? q.TrimEnd('\\', '/') : p.Trim())
            .Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(60)];

    /// <summary>Corrige valores vindos de arquivo editado à mão ou de versão antiga.</summary>
    public AppSettings Normalize() => this with
    {
        CaptureKey = NormalizedKeys().Capture,
        // Teclas iguais: uma apertada faria as duas coisas.
        OverlayKey = NormalizedKeys().Overlay,
        ResetStatsKey = NormalizedKeys().Reset,
        GameNames = Clean(GameNames, MaxNoteLength),
        GameNotes = Clean(GameNotes, MaxNoteLength),
        LibraryNames = Clean(LibraryNames, MaxNoteLength),
        LibraryHidden = (LibraryHidden ?? []).Where(k => !string.IsNullOrWhiteSpace(k) && k.Length <= 400).Distinct(StringComparer.OrdinalIgnoreCase).Take(1000).ToList(),
        Overlay = (Overlay ?? new()).Normalize(),
        RamMode = (RamMode ?? new()).Normalize(),
        ManualGames = (ManualGames ?? []).Where(g => g is not null && !string.IsNullOrWhiteSpace(g.Name) && !string.IsNullOrWhiteSpace(g.Path))
            .Select(g => new ManualGame(g.Name.Trim() is var n && n.Length > MaxNoteLength ? n[..MaxNoteLength] : n, g.Path.Trim(),
                string.IsNullOrWhiteSpace(g.Store) ? null : g.Store.Trim() is var st && st.Length > 60 ? st[..60] : g.Store.Trim()))
            .DistinctBy(g => g.Path, StringComparer.OrdinalIgnoreCase).ToList(),
        LaunchProfiles = (LaunchProfiles ?? new Dictionary<string, AfsBench.Core.Games.LaunchProfile>())
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Key) && kv.Value is not null && !kv.Value.IsDefault)
            .GroupBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last().Value.Normalize(), StringComparer.OrdinalIgnoreCase),
        CustomEstimateGames = (CustomEstimateGames ?? []).Select(g => g?.Normalized()).OfType<CustomEstimateGame>()
            // Nome que já é do catálogo não vale (a linha ficaria duplicada); repetido fica o primeiro.
            .Where(g => !AfsBench.Core.Games.FpsEstimator.Games.Any(c => c.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase)))
            .DistinctBy(g => g.Name, StringComparer.OrdinalIgnoreCase).Take(CustomEstimateGame.MaxCount).ToList(),
        GameFolders = CleanPaths(GameFolders),
        GameFoldersIgnored = CleanPaths(GameFoldersIgnored),
        // A chave protegida pelo Windows ("dpapi:...") é bem maior que a chave em texto.
        SteamGridDbKey = (SteamGridDbKey ?? "").Trim() is var sg && sg.Length > (sg.StartsWith("dpapi:", StringComparison.Ordinal) ? 2048 : 200) ? "" : (SteamGridDbKey ?? "").Trim(),
        GameExePaths = Clean(GameExePaths, 400),
        IgnoredGames = (IgnoredGames ?? []).Where(g => !string.IsNullOrWhiteSpace(g)).Select(g => g.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
        Ai = (Ai ?? new()).Normalize(),
        AiBubbleX = double.IsFinite(AiBubbleX) ? Math.Clamp(AiBubbleX, 0, 1) : 1,
        AiBubbleY = double.IsFinite(AiBubbleY) ? Math.Clamp(AiBubbleY, 0, 1) : 0.8,
        MonitoringIntervalMs = Math.Clamp(MonitoringIntervalMs, MinIntervalMs, MaxIntervalMs),
        Theme = Themes.Contains(Theme) ? Theme : "escuro",
        Ambiente = Ambientes.Contains(Ambiente) ? Ambiente : "noite",
        Skin = Skins.Contains(Skin) ? Skin : "padrao",
        CustomTheme = (CustomTheme ?? CustomTheme.Default).Normalize(),
        EstimateView = EstimateViews.Contains(EstimateView) ? EstimateView : "capas",
        ProtectedComponentIds = (ProtectedComponentIds ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToList(),
    };

    private static Dictionary<string, string> Clean(IReadOnlyDictionary<string, string>? map, int maxLength) =>
        (map ?? new Dictionary<string, string>())
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
            // "Game" e "game" são o mesmo processo no Windows: fica o último, sem derrubar a abertura do programa.
            .GroupBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last().Value.Trim() is var v && v.Length > maxLength ? v[..maxLength] : v,
                StringComparer.OrdinalIgnoreCase);

    /// <summary>Cópia para alterar mantendo a comparação sem diferenciar maiúsculas.</summary>
    public static Dictionary<string, string> Editable(IReadOnlyDictionary<string, string> map) =>
        new(map.GroupBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).Select(g => g.Last()), StringComparer.OrdinalIgnoreCase);
}
