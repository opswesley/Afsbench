namespace AfsBench.Core.Hardware;

public enum TimedPartStatus { Ok, Failed, TimedOut, Skipped }

public readonly record struct TimedPartResult<T>(TimedPartStatus Status, T? Value)
{
    public bool Ok => Status == TimedPartStatus.Ok;
}

/// <summary>
/// Uma parte de leitura que pode travar (WMI, drivers). Roda numa thread do pool com tempo máximo. Se a leitura
/// anterior ainda não voltou, não começa outra: devolve <see cref="TimedPartStatus.Skipped"/>. Assim um WMI travado
/// de vez prende uma thread só, e não uma nova a cada releitura.
/// </summary>
public sealed class TimedPart<T>(string name, Func<T?> read)
{
    private readonly Lock gate = new();
    private Task<T?>? running;

    public string Name => name;

    public async Task<TimedPartResult<T>> RunAsync(TimeSpan timeout, CancellationToken ct)
    {
        Task<T?> task;
        lock (gate)
        {
            if (running is { IsCompleted: false })
                return new(TimedPartStatus.Skipped, default);
            task = running = Task.Run(read, CancellationToken.None);
        }
        try
        {
            return new(TimedPartStatus.Ok, await task.WaitAsync(timeout, ct));
        }
        catch (TimeoutException)
        {
            return new(TimedPartStatus.TimedOut, default);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new(TimedPartStatus.Failed, default);
        }
    }
}
