using System.Collections;
using System.Collections.Specialized;

namespace AfsBench.App.Presentation;

/// <summary>
/// As últimas N leituras, num anel de tamanho fixo: cada leitura nova entra no lugar da mais velha, sem criar lista
/// nova. Avisa a mudança (Reset, sempre o mesmo objeto) para a linha e o gráfico redesenharem. NaN e infinito
/// viram null (sem leitura), para cortar a linha em vez de virar 0.
/// </summary>
public sealed class RollingSeries(int capacity) : IReadOnlyList<double?>, INotifyCollectionChanged
{
    private static readonly NotifyCollectionChangedEventArgs Changed = new(NotifyCollectionChangedAction.Reset);
    private readonly double?[] items = new double?[capacity > 0 ? capacity : throw new ArgumentOutOfRangeException(nameof(capacity))];
    private int start;

    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    public int Capacity => items.Length;

    public int Count { get; private set; }

    /// <summary>Quantos estão escutando a lista agora. Existe para os testes (vazamento de assinatura).</summary>
    internal int Listeners => CollectionChanged?.GetInvocationList().Length ?? 0;

    /// <summary>0 é a leitura mais velha; Count - 1, a mais nova.</summary>
    public double? this[int index] => (uint)index < (uint)Count
        ? items[(start + index) % items.Length]
        : throw new ArgumentOutOfRangeException(nameof(index));

    /// <summary>A leitura mais nova (null se ainda não houver).</summary>
    public double? Last => Count > 0 ? this[Count - 1] : null;

    public void Push(double? value)
    {
        var v = value is { } x && double.IsFinite(x) ? value : null;
        if (Count < items.Length)
            items[(start + Count++) % items.Length] = v;
        else
        {
            items[start] = v;
            start = (start + 1) % items.Length;
        }
        CollectionChanged?.Invoke(this, Changed);
    }

    /// <summary>Esvazia a lista (outro jogo, outra linha).</summary>
    public void Clear()
    {
        start = 0;
        Count = 0;
        CollectionChanged?.Invoke(this, Changed);
    }

    public IEnumerator<double?> GetEnumerator()
    {
        for (var i = 0; i < Count; i++)
            yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
