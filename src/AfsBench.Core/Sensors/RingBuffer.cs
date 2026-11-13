namespace AfsBench.Core.Sensors;

/// <summary>Buffer de tamanho fixo: ao encher, o item mais antigo é sobrescrito. Seguro entre threads.</summary>
public sealed class RingBuffer<T>(int capacity)
{
    private readonly T[] items = new T[capacity];
    private readonly Lock gate = new();
    private int next;
    private int count;

    public int Count { get { lock (gate) return count; } }

    public void Add(T item)
    {
        lock (gate)
        {
            items[next] = item;
            next = (next + 1) % items.Length;
            count = Math.Min(count + 1, items.Length);
        }
    }

    /// <summary>Cópia em ordem cronológica (mais antigo primeiro).</summary>
    public IReadOnlyList<T> ToList()
    {
        lock (gate)
        {
            var result = new T[count];
            var start = (next - count + items.Length) % items.Length;
            for (var i = 0; i < count; i++)
                result[i] = items[(start + i) % items.Length];
            return result;
        }
    }
}
