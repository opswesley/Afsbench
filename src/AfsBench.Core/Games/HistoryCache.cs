namespace AfsBench.Core.Games;

/// <summary>
/// Guarda a lista lida do disco e só lê de novo quando alguém invalida ou a "marca" da pasta muda (arquivo novo,
/// apagado ou importado por fora). Vários lugares pedem o histórico de jogos na abertura; sem isto cada um relia tudo.
/// </summary>
public sealed class HistoryCache<T>
{
    private readonly object gate = new();
    private IReadOnlyList<T>? items;
    private string? stamp;

    /// <summary>Quantas vezes o disco foi lido (usado nos testes).</summary>
    public int Loads { get; private set; }

    public IReadOnlyList<T> Get(Func<string?> currentStamp, Func<IReadOnlyList<T>> load)
    {
        lock (gate)
        {
            var now = currentStamp();
            if (items is not null && now == stamp)
                return items;
            // A marca é tirada antes da leitura: se algo mudar durante ela, a próxima chamada lê de novo.
            items = load();
            stamp = now;
            Loads++;
            return items;
        }
    }

    /// <summary>Partida ou gravação salva, importada ou apagada: a próxima leitura vem do disco.</summary>
    public void Invalidate()
    {
        lock (gate)
        {
            items = null;
            stamp = null;
        }
    }
}
