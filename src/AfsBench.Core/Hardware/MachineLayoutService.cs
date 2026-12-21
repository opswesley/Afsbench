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
    private int disposed;
    private string lastFailed = "";
    private readonly SemaphoreSlim wake = new(0);
    private volatile bool liveActive = true;

    /// <summary>
    /// USB e rede só são relidos com isso ligado (o App liga com o Início na tela). Ao ligar, relê na hora; desligado,
    /// o laço só espera e não consulta o Windows.
    /// </summary>
    public bool LiveActive
    {
        get => liveActive;
        set
        {
            var was = liveActive;
            liveActive = value;
            if (value && !was && started == 1 && disposed == 0)
                wake.Release();
        }
    }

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
        {
            var ct = stop.Token; // pego aqui: o Dispose pode vir antes de a tarefa começar.
            _ = Task.Run(() => LoopAsync(ct));
        }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        await ReadAllAsync(ct);
        firstRead.TrySetResult();
        try
        {
            while (true)
            {
                // Acorda no prazo ou quando o LiveActive volta a ligar; desligado, só espera.
                await wake.WaitAsync(liveEvery, ct);
                if (!liveActive)
                    continue;
                if (Current is not { } before)
                {
                    await ReadAllAsync(ct);
                    continue;
                }
                try
                {
                    var after = await readLive(before, ct);
                    if (ct.IsCancellationRequested)
                        return;
                    Volatile.Write(ref current, after);
                    ReportFailed(after);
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
            if (ct.IsCancellationRequested)
                return;
            Volatile.Write(ref current, layout);
            ReportFailed(layout);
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

    // Avisa as partes que falharam ou não responderam, uma vez para cada conjunto diferente.
    private void ReportFailed(MachineLayout layout)
    {
        var failed = string.Join(", ", layout.FailedParts);
        if (failed == lastFailed)
            return;
        lastFailed = failed;
        if (failed.Length > 0)
            Error?.Invoke(new TimeoutException("Partes do layout sem resposta ou com erro: " + failed));
    }

    private static bool LiveChanged(MachineLayout a, MachineLayout b) =>
        !a.UsbDevices.SequenceEqual(b.UsbDevices) || a.Usb3InUse != b.Usb3InUse || a.Usb2InUse != b.Usb2InUse || a.Usb2CapableOf3 != b.Usb2CapableOf3 || a.UsbSpeedKnown != b.UsbSpeedKnown || a.Network != b.Network;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 1)
            return;
        stop.Cancel();
        stop.Dispose();
    }
}
