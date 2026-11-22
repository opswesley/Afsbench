namespace AfsBench.Core.Hardware;

/// <summary>
/// Guarda o layout da máquina para as telas. Lê tudo uma vez em segundo plano e depois relê só USB e rede de tempos
/// em tempos. Nunca trava quem pergunta: <see cref="Current"/> fica nulo até a primeira leitura terminar.
/// </summary>
public sealed class MachineLayoutService(
    Func<CancellationToken, Task<MachineLayout>> readAll,
    Func<MachineLayout, CancellationToken, Task<MachineLayout>> readLive,
    TimeSpan liveEvery) : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly TaskCompletionSource firstRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private MachineLayout? current;
    private int started;

    /// <summary>O último layout lido, ou null se ainda não leu (ou se a leitura falhou).</summary>
    public MachineLayout? Current => Volatile.Read(ref current);

    /// <summary>Termina quando a primeira leitura completa acaba (dando certo ou não).</summary>
    public Task FirstRead => firstRead.Task;

    /// <summary>Avisa (numa thread do pool) quando o layout muda: na primeira leitura e quando USB ou rede mudam.</summary>
    public event Action<MachineLayout>? Changed;

    /// <summary>Erro de uma leitura (para o log). A leitura seguinte tenta de novo.</summary>
    public event Action<Exception>? Error;

    public void Start()
    {
        if (Interlocked.Exchange(ref started, 1) == 0)
            _ = Task.Run(LoopAsync);
    }

    private async Task LoopAsync()
    {
        var ct = stop.Token;
        await ReadAllAsync(ct);
        firstRead.TrySetResult();
        try
        {
            using var timer = new PeriodicTimer(liveEvery);
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (Current is not { } before)
                {
                    await ReadAllAsync(ct);
                    continue;
                }
                try
                {
                    var after = await readLive(before, ct);
                    Volatile.Write(ref current, after);
                    if (LiveChanged(before, after))
                        Changed?.Invoke(after);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Error?.Invoke(ex);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Fechando o programa.
        }
    }

    private async Task ReadAllAsync(CancellationToken ct)
    {
        try
        {
            var layout = await readAll(ct);
            Volatile.Write(ref current, layout);
            Changed?.Invoke(layout);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            Error?.Invoke(ex);
        }
        catch (OperationCanceledException)
        {
            // Fechando o programa.
        }
    }

    private static bool LiveChanged(MachineLayout a, MachineLayout b) =>
        a.Usb3InUse != b.Usb3InUse || a.Usb2InUse != b.Usb2InUse || a.UsbSpeedKnown != b.UsbSpeedKnown || a.Network != b.Network;

    public void Dispose()
    {
        stop.Cancel();
        stop.Dispose();
    }
}
