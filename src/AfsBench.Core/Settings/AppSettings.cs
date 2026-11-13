namespace AfsBench.Core.Settings;

public sealed record AppSettings
{
    public const int MinIntervalMs = 250;
    public const int MaxIntervalMs = 5000;
    private static readonly string[] Themes = ["escuro", "claro"];

    public int MonitoringIntervalMs { get; init; } = 1000;
    public string Theme { get; init; } = "escuro";
    public IReadOnlyList<string> ProtectedComponentIds { get; init; } = [];

    public const int DefaultCaptureKey = 0x2D; // Insert
    public const int MaxNoteLength = 200;

    /// <summary>Código virtual da tecla que inicia e para a captura de benchmark nos jogos.</summary>
    public int CaptureKey { get; init; } = DefaultCaptureKey;

    /// <summary>Nome do processo do jogo -> nome dado pelo usuário.</summary>
    public IReadOnlyDictionary<string, string> GameNames { get; init; } = new Dictionary<string, string>();

    /// <summary>Nome do processo do jogo -> última anotação usada numa captura.</summary>
    public IReadOnlyDictionary<string, string> GameNotes { get; init; } = new Dictionary<string, string>();

    public OverlaySettings Overlay { get; init; } = new();

    /// <summary>Corrige valores vindos de arquivo editado à mão ou de versão antiga.</summary>
    public AppSettings Normalize() => this with
    {
        CaptureKey = CaptureKey is >= 0x01 and <= 0xFE ? CaptureKey : DefaultCaptureKey,
        GameNames = Clean(GameNames, MaxNoteLength),
        GameNotes = Clean(GameNotes, MaxNoteLength),
        Overlay = (Overlay ?? new()).Normalize(),
        MonitoringIntervalMs = Math.Clamp(MonitoringIntervalMs, MinIntervalMs, MaxIntervalMs),
        Theme = Themes.Contains(Theme) ? Theme : "escuro",
        ProtectedComponentIds = (ProtectedComponentIds ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToList(),
    };

    private static Dictionary<string, string> Clean(IReadOnlyDictionary<string, string>? map, int maxLength) =>
        (map ?? new Dictionary<string, string>())
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
            .ToDictionary(kv => kv.Key, kv => kv.Value.Trim() is var v && v.Length > maxLength ? v[..maxLength] : v.Trim(),
                StringComparer.OrdinalIgnoreCase);
}
