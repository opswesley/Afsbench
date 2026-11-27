using AfsBench.Core.Sensors;

namespace AfsBench.Core.Testing;

/// <summary>
/// Proteção do teste de memória (Testes > Memória RAM e a Estabilidade da memória), que roda fora do
/// <see cref="TestRunner"/>. Usa as mesmas regras dos outros testes para a CPU (o controlador de memória fica nela):
/// confere a temperatura antes de começar, para no limite, para se a leitura da CPU sumir e para se as leituras
/// dos sensores pararem de chegar.
/// </summary>
public sealed class MemoryGuard(Func<SensorSnapshot?> latest, TimeProvider time)
{
    public const string SensorsStoppedMessage = "As leituras dos sensores pararam. Teste de memória parado por segurança.";

    private static readonly TestLoads Loads = new(Cpu: false, Ram: true, Gpu: false);

    private readonly object gate = new();
    private SafetyGuard? guard;
    private CancellationTokenSource? cts;
    private ITimer? watchdog;
    private long lastFeedTicks;
    private string? stopReason;

    /// <summary>Por que a proteção parou o último teste (null = não parou).</summary>
    public string? StopReason
    {
        get { lock (gate) return stopReason; }
    }

    public bool IsActive
    {
        get { lock (gate) return guard is not null; }
    }

    /// <summary>
    /// Confere se dá para começar. Devolve o motivo da recusa, ou null e em <paramref name="token"/> o sinal que o
    /// teste deve usar (cancela quando <paramref name="outer"/> cancelar ou quando a proteção parar).
    /// </summary>
    public string? Begin(CancellationToken outer, out CancellationToken token)
    {
        token = outer;
        lock (gate)
        {
            if (guard is not null)
                return "Já existe um teste de memória rodando.";
            stopReason = null;
            if (latest() is not { } snap || time.GetUtcNow() - snap.At > TestRunner.SensorTimeout)
                return "Sem leitura dos sensores ainda. Espere alguns segundos e tente de novo.";

            var limits = new GuardLimits(ThermalLimits.CpuLimit(ThermalLimits.DetectCpuTjMax(snap), null), ThermalLimits.GpuLimit(null));
            if (TestRunner.Preflight(Loads, new RunOptions(), snap, limits) is { } refusal)
                return refusal;

            guard = new SafetyGuard(Loads, limits);
            cts = CancellationTokenSource.CreateLinkedTokenSource(outer);
            token = cts.Token;
            lastFeedTicks = time.GetTimestamp();
            watchdog = time.CreateTimer(_ => CheckStale(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
            return null;
        }
    }

    /// <summary>Cada leitura de sensores (de qualquer thread).</summary>
    public void Feed(SensorSnapshot snapshot)
    {
        lock (gate)
        {
            if (guard is null)
                return;
            lastFeedTicks = time.GetTimestamp();
            var decision = guard.Evaluate(new GuardReadings(SensorPicker.CpuTemp(snapshot), null, 0, 0, false));
            if (decision.Level == GuardLevel.Stop)
                StopLocked(decision.Message ?? "Parado por segurança.");
        }
    }

    /// <summary>Fim do teste (terminou, parou ou deu erro). O <see cref="StopReason"/> continua valendo.</summary>
    public void End()
    {
        lock (gate)
        {
            watchdog?.Dispose();
            watchdog = null;
            guard = null;
            cts?.Dispose();
            cts = null;
        }
    }

    private void CheckStale()
    {
        lock (gate)
        {
            if (guard is not null && time.GetElapsedTime(lastFeedTicks) > TestRunner.SensorTimeout)
                StopLocked(SensorsStoppedMessage);
        }
    }

    private void StopLocked(string reason)
    {
        stopReason ??= reason;
        // CancelAsync: quem está parando o teste (a thread dos sensores) não fica esperando o teste reagir.
        if (cts is { IsCancellationRequested: false } c)
            _ = c.CancelAsync();
    }
}
