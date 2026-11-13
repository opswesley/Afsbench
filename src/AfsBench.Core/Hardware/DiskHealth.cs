namespace AfsBench.Core.Hardware;

public sealed record DiskHealthResult(string? Status, string? Reason);

/// <summary>
/// Situação do disco combinando o que o Windows informa com a vida restante do SSD.
/// Vale o pior dos dois. É um indicativo, não uma previsão de falha.
/// </summary>
public static class DiskHealth
{
    public const int AttentionLifePercent = 20;
    public const int CriticalLifePercent = 5;

    private static readonly string[] Order = ["Saudável", "Atenção", "Crítico"];

    public static DiskHealthResult Evaluate(DiskInfo disk)
    {
        var status = disk.HealthStatus;
        string? reason = null;

        if (disk.LifePercent is { } life)
        {
            var byLife = life <= CriticalLifePercent ? "Crítico" : life <= AttentionLifePercent ? "Atenção" : "Saudável";
            if (byLife != "Saudável")
                reason = $"vida restante baixa ({life}%)";
            status = Worst(status, byLife);
        }

        return new DiskHealthResult(status, reason);
    }

    private static string Worst(string? a, string b) =>
        a is null || Array.IndexOf(Order, b) > Array.IndexOf(Order, a) ? b : a;
}
