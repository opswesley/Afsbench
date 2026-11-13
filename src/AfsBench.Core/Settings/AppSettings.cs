namespace AfsBench.Core.Settings;

public sealed record AppSettings
{
    public const int MinIntervalMs = 250;
    public const int MaxIntervalMs = 5000;
    private static readonly string[] Themes = ["escuro", "claro"];

    public int MonitoringIntervalMs { get; init; } = 1000;
    public string Theme { get; init; } = "escuro";
    public IReadOnlyList<string> ProtectedComponentIds { get; init; } = [];

    /// <summary>Corrige valores vindos de arquivo editado à mão ou de versão antiga.</summary>
    public AppSettings Normalize() => this with
    {
        MonitoringIntervalMs = Math.Clamp(MonitoringIntervalMs, MinIntervalMs, MaxIntervalMs),
        Theme = Themes.Contains(Theme) ? Theme : "escuro",
        ProtectedComponentIds = (ProtectedComponentIds ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToList(),
    };
}
