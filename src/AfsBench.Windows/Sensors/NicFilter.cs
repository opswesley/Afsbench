using AfsBench.Core.Sensors;

namespace AfsBench.Windows.Sensors;

/// <summary>
/// Guarda quais placas de rede entram na aba Sensores. A leitura das marcas (WMI) roda em segundo plano e nunca
/// é esperada: a leitura dos sensores continua no mesmo ritmo e usa o resultado quando ele chega.
/// <list type="bullet">
/// <item>Só lê de novo quando a lista de placas do LHM muda.</item>
/// <item>Leitura que falha, ou que passa de <see cref="ReadTimeout"/>, conta como falha: tenta de novo depois de
/// <see cref="RetryAfter"/> (no boot o WMI ainda está subindo).</item>
/// <item>Nunca dispara uma leitura nova enquanto outra ainda está pendente (WMI travado não empilha leituras).</item>
/// </list>
/// </summary>
public sealed class NicFilter(Func<IReadOnlyList<NicInfo>> read, TimeProvider? time = null)
{
    public static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(30);

    private static readonly IReadOnlyDictionary<Guid, string> None = new Dictionary<Guid, string>();
    private readonly TimeProvider clock = time ?? TimeProvider.System;
    private readonly Lock sync = new();
    private IReadOnlyDictionary<Guid, string> kept = None;
    private string? okKey;
    private DateTimeOffset? failedAt;
    private Task<IReadOnlyList<NicInfo>>? pending;
    private string? pendingKey;
    private DateTimeOffset pendingStart;
    private bool pendingFailed;

    /// <summary>A leitura em andamento (para os testes esperarem por ela). Null quando não há.</summary>
    public Task? PendingRead
    {
        get { lock (sync) return pending; }
    }

    /// <summary>As placas que ficam para esta lista de placas do LHM. Nunca espera o WMI.</summary>
    public IReadOnlyDictionary<Guid, string> Update(string listKey)
    {
        lock (sync)
        {
            var now = clock.GetUtcNow();
            if (pending is { } p)
            {
                if (!p.IsCompleted)
                {
                    if (!pendingFailed && now - pendingStart >= ReadTimeout)
                    {
                        pendingFailed = true;
                        failedAt = now;
                    }
                    return kept;
                }
                pending = null;
                if (p.IsCompletedSuccessfully)
                {
                    kept = NetworkAdapters.Keep(p.Result);
                    okKey = pendingKey;
                    failedAt = null;
                }
                else if (!pendingFailed)
                {
                    failedAt = now;
                }
            }

            if (listKey == okKey)
                return kept;
            if (listKey.Length == 0)
            {
                kept = None;
                okKey = listKey;
                failedAt = null;
                return kept;
            }
            if (failedAt is { } f && now - f < RetryAfter)
                return kept;

            // A chave só vira "ok" quando a leitura der certo; numa falha, a próxima tentativa vem em 30 s.
            pendingKey = listKey;
            pendingStart = now;
            pendingFailed = false;
            pending = Task.Run(read);
            return kept;
        }
    }
}
