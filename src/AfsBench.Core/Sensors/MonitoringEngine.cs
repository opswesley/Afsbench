using Microsoft.Extensions.Logging;

namespace AfsBench.Core.Sensors;

/// <summary>
/// Lê os sensores num intervalo fixo, fora da thread da interface. Uma leitura que falha
/// (driver reiniciando, peça desconectada) é registrada e pulada; o laço continua.
/// </summary>
public sealed class MonitoringEngine(ISensorProvider provider, ILogger<MonitoringEngine> log, TimeProvider time)
    : IAsyncDisposable
{
    public const int HistoryCapacity = 600;

    private CancellationTokenSource? cts;
    private PeriodicTimer? pollTimer;
    private Task? loop;
    private int consecutiveFailures;

    public event Action<SensorSnapshot>? SnapshotReady;

    /// <summary>Uma leitura falhou; o argumento é quantas falharam seguidas.</summary>
    public event Action<int>? PollFailed;

    public SensorSnapshot? Latest { get; private set; }
    public RingBuffer<SensorSnapshot> History { get; } = new(HistoryCapacity);
    public int ConsecutiveFailures => Volatile.Read(ref consecutiveFailures);

    public void Start(TimeSpan interval)
    {
        if (loop is not null)
            throw new InvalidOperationException("O monitoramento já está rodando.");

        cts = new CancellationTokenSource();
        var timer = new PeriodicTimer(interval, time);
        pollTimer = timer;
        Interval = interval;
        loop = Task.Run(() => RunAsync(timer, cts.Token));
    }

    /// <summary>Intervalo de leitura em uso agora (muda com <see cref="SetInterval"/>).</summary>
    public TimeSpan Interval { get => TimeSpan.FromTicks(Volatile.Read(ref intervalTicks)); private set => Volatile.Write(ref intervalTicks, value.Ticks); }
    private long intervalTicks;

    /// <summary>Troca o intervalo com o monitor rodando (vale a partir da próxima espera). Sem efeito se não começou.</summary>
    public void SetInterval(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero || pollTimer is not { } timer)
            return;
        try { timer.Period = interval; Interval = interval; }
        catch (ObjectDisposedException) { }
    }

    public async Task StopAsync()
    {
        if (cts is null || loop is null)
            return;

        // ConfigureAwait(false): quem chama pode ser a thread da interface esperando de forma bloqueante.
        await cts.CancelAsync().ConfigureAwait(false);
        try { await loop.ConfigureAwait(false); }
        catch (OperationCanceledException) { }
        cts.Dispose();
        cts = null;
        loop = null;
        pollTimer = null;
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    private async Task RunAsync(PeriodicTimer timer, CancellationToken ct)
    {
        using (timer)
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
                Tick();
        }
    }

    /// <summary>Leitura mais lenta que isso vai para o log (ajuda a achar travadas durante os testes).</summary>
    public static readonly TimeSpan SlowPoll = TimeSpan.FromSeconds(1.5);

    private DateTimeOffset? lastTick;

    private void Tick()
    {
        var started = time.GetUtcNow();
        // Com o intervalo mais lento (janela minimizada) a folga acompanha, para não avisar atraso à toa.
        var allowed = TimeSpan.FromTicks(Math.Max((SlowPoll + SlowPoll).Ticks, (Interval + SlowPoll).Ticks));
        if (lastTick is { } last && started - last > allowed)
            log.LogWarning("Leitura de sensores atrasou: {Gap:0.0} s desde a anterior", (started - last).TotalSeconds);
        lastTick = started;

        IReadOnlyList<SensorReading> readings;
        try
        {
            readings = provider.Poll();
            var took = time.GetUtcNow() - started;
            if (took > SlowPoll)
                log.LogWarning("Leitura de sensores lenta: {Took:0.0} s", took.TotalSeconds);
        }
        catch (Exception ex)
        {
            var failures = Interlocked.Increment(ref consecutiveFailures);
            log.LogWarning(ex, "Falha ao ler sensores ({Failures} seguidas)", failures);
            PollFailed?.Invoke(failures);
            return;
        }

        Volatile.Write(ref consecutiveFailures, 0);
        var snapshot = new SensorSnapshot(time.GetUtcNow(), readings);
        Latest = snapshot;
        History.Add(snapshot);
        // Cada tela recebe a leitura à parte: um erro numa delas não pode matar o laço dos sensores.
        if (SnapshotReady is not { } handlers)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try { ((Action<SensorSnapshot>)handler)(snapshot); }
            catch (Exception ex) { log.LogError(ex, "Erro ao entregar a leitura de sensores"); }
        }
    }
}
