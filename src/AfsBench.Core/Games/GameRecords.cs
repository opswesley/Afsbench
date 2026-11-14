using AfsBench.Core.Testing;

namespace AfsBench.Core.Games;

/// <param name="ExeName">Nome do processo sem ".exe"; é a chave dos nomes e anotações lembrados.</param>
public sealed record GameInfo(string ExeName, string Name, int? Width, int? Height, int? RefreshHz, int? MaxRefreshHz = null);

/// <summary>Resumo de uma partida inteira, gravado sozinho em segundo plano.</summary>
public sealed record GameSessionRecord(
    string Id, GameInfo Game, string? Gpu, string? Cpu, DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    FpsSummary Fps, IReadOnlyList<MetricRecord> Metrics, IReadOnlyList<string>? Bottlenecks = null);

/// <summary>Captura de benchmark feita pela tecla (Insert).</summary>
public sealed record CaptureRecord(
    string Id, GameInfo Game, string? Note, string? Gpu, string? Cpu, DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    FpsSummary Fps);
