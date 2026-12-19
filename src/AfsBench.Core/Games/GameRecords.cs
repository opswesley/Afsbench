using AfsBench.Core.Testing;

namespace AfsBench.Core.Games;

/// <param name="ExeName">Nome do processo sem ".exe"; é a chave dos nomes e anotações lembrados.</param>
/// <param name="RefreshHz">Hz em que o jogo está rodando.</param>
/// <param name="MaxRefreshHz">Maior Hz que o monitor aceita na resolução da área de trabalho.</param>
/// <param name="DesktopRefreshHz">Hz escolhido no Windows (o jogo em tela cheia exclusiva pode ter trocado).</param>
public sealed record GameInfo(string ExeName, string Name, int? Width, int? Height, int? RefreshHz, int? MaxRefreshHz = null,
    int? DesktopRefreshHz = null);

/// <summary>Resumo de uma partida inteira, gravado sozinho em segundo plano.</summary>
public sealed record GameSessionRecord(
    string Id, GameInfo Game, string? Gpu, string? Cpu, DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    FpsSummary Fps, IReadOnlyList<MetricRecord> Metrics, IReadOnlyList<string>? Bottlenecks = null)
{
    /// <summary>Os programas que mais ocupavam memória no momento em que a RAM estava mais cheia (null = a RAM não passou de 85% ou não foi medido).</summary>
    public IReadOnlyList<ProcessMemory>? RamHogs { get; init; }
}

/// <summary>Um programa e quanta memória ele usava (vários processos do mesmo programa, como o Chrome, vêm somados).</summary>
public sealed record ProcessMemory(string Name, int Mb, int Count);

/// <summary>Captura de benchmark feita pela tecla (Insert).</summary>
public sealed record CaptureRecord(
    string Id, GameInfo Game, string? Note, string? Gpu, string? Cpu, DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    FpsSummary Fps);
