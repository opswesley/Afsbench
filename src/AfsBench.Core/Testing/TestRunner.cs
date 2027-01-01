using System.Threading.Channels;
using AfsBench.Core.Sensors;

namespace AfsBench.Core.Testing;

public enum TestStage { Preparando, Aquecendo, Testando, Resfriando, Finalizado }

public enum TestOutcome { Concluido, Interrompido, Abortado, Erro }

/// <param name="GpuProtected">A placa de vídeo foi marcada como protegida: teste de GPU bloqueado.</param>
/// <param name="UserCpuLimitC">Limite escolhido pelo usuário (só pode ser menor que o calculado).</param>
public sealed record RunOptions(bool GpuProtected = false, double? UserCpuLimitC = null, double? UserGpuLimitC = null, string? GpuAdapterName = null, bool ThermalProtection = true);

public sealed record TestProgress(
    TestStage Stage, TimeSpan StageRemaining, TimeSpan TotalRemaining, GuardDecision Guard,
    SensorSnapshot Snapshot, double? Fps, GuardLimits Limits)
{
    /// <summary>Tempo entre a leitura dos sensores e o teste processá-la (deveria ser quase zero).</summary>
    public TimeSpan Lag { get; init; }
}

public sealed record TestResult(
    TestProfile Profile, TestOutcome Outcome, string? Reason, DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    SessionStats Stats, long MemoryErrors, int HardwareErrors, double? CpuTjMax, GuardLimits Limits, long CpuErrors = 0)
{
    /// <summary>O sensor de consumo da CPU marcou um valor impossível (ver <see cref="CpuPowerCheck"/>).</summary>
    public bool CpuPowerUnreliable { get; init; }

    /// <summary>Tempo com a carga ligada, pela hora das leituras: da primeira até a última processada.</summary>
    public TimeSpan LoadTime { get; init; }
}

/// <summary>
/// Executa um perfil de teste: Preparação → Aquecimento → Teste → Resfriamento. Cada leitura de sensores
/// (uma por segundo, entregue por <see cref="Feed"/>) avança o teste e passa pelo <see cref="SafetyGuard"/>.
/// As cargas são sempre desligadas no fim, aconteça o que acontecer.
/// </summary>
public sealed class TestRunner(ICpuRamLoad cpuRam, IGpuLoad gpu, IHardwareErrorSource hardwareErrors, TimeProvider time)
{
    public const string NoMemoryTested =
        "A memória não foi testada: não sobrou RAM livre (o Windows precisa de uns 3 GB livres). Feche alguns programas e rode de novo.";

    /// <summary>Sem nenhuma leitura de sensores por este tempo, o teste para.</summary>
    public static readonly TimeSpan SensorTimeout = TimeSpan.FromSeconds(4);

    /// <summary>Para começar, a peça precisa estar pelo menos esta folga abaixo do limite.</summary>
    public const double StartHeadroomC = 10;

    private const int HardwareErrorCheckEvery = 5;

    /// <summary>Ao Parar, quanto espera a última consulta de erros de hardware (para não perder um erro dos últimos segundos).</summary>
    public static readonly TimeSpan StopHardwareWait = TimeSpan.FromSeconds(2);

    private readonly Channel<SensorSnapshot> snapshots = Channel.CreateUnbounded<SensorSnapshot>(new() { SingleReader = true });
    private int pending;

    public event Action<TestProgress>? Progress;

    private volatile bool running; // lido pela thread dos sensores
    public bool IsRunning { get => running; private set => running = value; }

    /// <summary>Leituras entregues e ainda não processadas.</summary>
    public int Pending => Volatile.Read(ref pending);

    public void Feed(SensorSnapshot snapshot)
    {
        if (!IsRunning)
            return;
        Interlocked.Increment(ref pending);
        snapshots.Writer.TryWrite(snapshot);
    }

    public async Task<TestResult> RunAsync(TestProfile profile, RunOptions options, CancellationToken ct)
    {
        if (IsRunning)
            throw new InvalidOperationException("Já existe um teste rodando.");
        while (snapshots.Reader.TryRead(out _)) { }
        Interlocked.Exchange(ref pending, 0);
        IsRunning = true;

        var loads = profile.Loads;
        var stats = new SessionStats();
        var startedAt = time.GetUtcNow();
        var limits = new GuardLimits(ThermalLimits.CpuLimit(null, options.UserCpuLimitC), ThermalLimits.GpuLimit(options.UserGpuLimitC), options.ThermalProtection);
        double? tjMax = null;
        var hwErrors = 0;
        DateTimeOffset? loadStart = null;
        SafetyGuard? guard = null;
        var loadsOn = false;
        var tick = 0;
        Task<int>? hwCheck = null;
        Task<int>? finalCheck = null; // consulta feita depois de desligar a carga
        DateTimeOffset? lastAt = null;

        TestResult Finish(TestOutcome outcome, string? reason)
        {
            if (finalCheck is { IsCompletedSuccessfully: true })
                hwErrors = Math.Max(hwErrors, finalCheck.Result);
            return new(profile, outcome, reason, startedAt, time.GetUtcNow(), stats, cpuRam.MemoryErrors, hwErrors, tjMax, limits, cpuRam.CpuErrors)
            {
                LoadTime = loadStart is { } s && lastAt is { } e && e > s ? e - s : TimeSpan.Zero,
            };
        }

        // Fim normal da carga: desliga e já pergunta de novo, senão um erro dos últimos segundos se perdia. No
        // resfriamento a resposta é colhida no fim, sem parar as leituras.
        void EndLoads()
        {
            StopLoads();
            loadsOn = false;
            finalCheck = Task.Run(() => hardwareErrors.CountSince(startedAt), CancellationToken.None);
        }

        async Task Harvest(Task<int> check)
        {
            try { hwErrors = Math.Max(hwErrors, await check.WaitAsync(StopHardwareWait, time, CancellationToken.None).ConfigureAwait(false)); }
            catch (Exception) { /* sem resposta a tempo: fica o que já tinha */ }
        }

        // Parado pelo usuário (no Parar ou fechando a janela da GPU): desliga a carga e confere os erros de hardware uma
        // última vez (a consulta que já estava rodando, ou uma nova), esperando no máximo StopHardwareWait.
        async Task<TestResult> Stopped(TestOutcome outcome = TestOutcome.Interrompido, string? reason = "Teste parado pelo usuário.")
        {
            if (loadStart is not null)
            {
                StopLoads();
                loadsOn = false;
                await Harvest(finalCheck ?? hwCheck ?? Task.Run(() => hardwareErrors.CountSince(startedAt), CancellationToken.None)).ConfigureAwait(false);
            }
            return Finish(outcome, reason);
        }

        try
        {
            while (true)
            {
                SensorSnapshot snap;
                try
                {
                    snap = await NextSnapshotAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    return await Stopped().ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return Finish(TestOutcome.Abortado, "As leituras dos sensores pararam. Teste parado por segurança.");
                }

                try
                {
                    if (ct.IsCancellationRequested)
                        return await Stopped().ConfigureAwait(false);
                    lastAt = snap.At;

                    // ---- Preparação (primeira leitura) ----
                    if (loadStart is null)
                    {
                        tjMax = ThermalLimits.DetectCpuTjMax(snap);
                        limits = new GuardLimits(ThermalLimits.CpuLimit(tjMax, options.UserCpuLimitC), ThermalLimits.GpuLimit(options.UserGpuLimitC), options.ThermalProtection);
                        Report(TestStage.Preparando, profile.Total, profile.Total, GuardDecision.Ok, snap, null, limits);

                        if (Preflight(loads, options, snap, limits) is { } refusal)
                            return Finish(TestOutcome.Abortado, refusal);

                        guard = new SafetyGuard(loads, limits);
                        if (loads.Cpu || loads.Ram)
                            cpuRam.Start(loads.Cpu, loads.Ram, profile.CpuMode);
                        if (loads.Gpu)
                            gpu.Start(profile.Intensity, options.GpuAdapterName);
                        loadsOn = true;
                        loadStart = snap.At;
                        continue;
                    }

                    var elapsed = snap.At - loadStart.Value;
                    // Sem limite de tempo: só para no Parar ou na guarda.
                    var stage = profile.Open ? TestStage.Testando
                        : elapsed < profile.Warmup ? TestStage.Aquecendo
                        : elapsed < profile.Warmup + profile.Run ? TestStage.Testando
                        : elapsed < profile.Total ? TestStage.Resfriando
                        : TestStage.Finalizado;

                    if (stage == TestStage.Finalizado)
                    {
                        Report(stage, TimeSpan.Zero, TimeSpan.Zero, GuardDecision.Ok, snap, null, limits);
                        if (loadsOn)
                        {
                            // Perfil sem resfriamento: a consulta que já tinha voltado também conta.
                            if (hwCheck is { IsCompletedSuccessfully: true })
                                hwErrors = Math.Max(hwErrors, hwCheck.Result);
                            EndLoads();
                        }
                        if (finalCheck is not null)
                            await Harvest(finalCheck).ConfigureAwait(false);
                        if (hwErrors > 0
                            && guard!.Evaluate(new GuardReadings(null, null, 0, hwErrors, false)) is { Level: GuardLevel.Stop, Message: var hwMessage })
                            return Finish(TestOutcome.Abortado, hwMessage);
                        // Sem RAM livre o teste de memória não reserva nada: "0 erros" seria mentira.
                        return loads.Ram && cpuRam.MemoryAllocatedBytes == 0
                            ? Finish(TestOutcome.Erro, NoMemoryTested)
                            : Finish(TestOutcome.Concluido, null);
                    }

                    var decision = GuardDecision.Ok;
                    double? fps = null;
                    if (loadsOn)
                    {
                        if (loads.Gpu && gpu.Error is { } gpuError)
                            return Finish(TestOutcome.Erro, $"Erro no teste de GPU: {gpuError}");

                        // O registro de eventos do Windows pode levar segundos para responder: a consulta roda
                        // à parte para nunca segurar a conferência de temperatura (antes travava ~5 s a cada 5 leituras).
                        if (hwCheck is { IsCompleted: true })
                        {
                            if (hwCheck.IsCompletedSuccessfully)
                                hwErrors = Math.Max(hwErrors, hwCheck.Result);
                            hwCheck = null;
                        }
                        if (++tick % HardwareErrorCheckEvery == 0 && hwCheck is null)
                            hwCheck = Task.Run(() => hardwareErrors.CountSince(startedAt), CancellationToken.None);

                        decision = guard!.Evaluate(new GuardReadings(
                            SensorPicker.CpuTemp(snap), SensorPicker.GpuTemp(snap, options.GpuAdapterName), cpuRam.MemoryErrors, hwErrors, gpu.ClosedByUser, cpuRam.CpuErrors));
                        if (decision.Level == GuardLevel.Stop)
                            return decision.Message == SafetyGuard.GpuWindowClosedMessage
                                ? await Stopped(TestOutcome.Abortado, decision.Message).ConfigureAwait(false)
                                : Finish(TestOutcome.Abortado, decision.Message);

                        if (loads.Gpu)
                        {
                            fps = gpu.Fps;
                            var frames = gpu.DrainFrameTimes();
                            if (stage == TestStage.Testando)
                            {
                                stats.AddFps(gpu.Fps);
                                stats.AddFrameTimes(frames);
                            }
                        }
                    }

                    if (stage == TestStage.Testando)
                        stats.Add(snap);

                    if (stage == TestStage.Resfriando && loadsOn)
                        EndLoads();

                    var stageEnd = stage switch
                    {
                        TestStage.Aquecendo => profile.Warmup,
                        TestStage.Testando => profile.Warmup + profile.Run,
                        _ => profile.Total,
                    };
                    Report(stage, stageEnd - elapsed, profile.Total - elapsed, decision, snap, fps, limits);
                }
                finally
                {
                    Interlocked.Decrement(ref pending);
                }
            }
        }
        finally
        {
            StopLoads();
            IsRunning = false;
        }
    }

    /// <summary>Confere antes de ligar a carga: placa protegida, leitura de temperatura e folga até o limite. null = pode começar.</summary>
    public static string? Preflight(TestLoads loads, RunOptions options, SensorSnapshot snap, GuardLimits limits)
    {
        if (loads.Gpu && options.GpuProtected)
            return "A placa de vídeo está marcada como protegida. Teste de GPU bloqueado.";

        // Proteção de temperatura desligada: sem recusa por falta de leitura ou peça já quente.
        if (!limits.Enforce)
            return null;

        var cpuTemp = SensorPicker.CpuTemp(snap);
        if (loads.HeatsCpu && cpuTemp is null)
            return "Sem leitura de temperatura da CPU. Abra o AfsBench como administrador e confira o driver PawnIO.";
        var gpuTemp = SensorPicker.GpuTemp(snap, options.GpuAdapterName);
        if (loads.Gpu && gpuTemp is null)
            return "Sem leitura de temperatura da GPU. Teste de GPU bloqueado.";

        if (loads.HeatsCpu && cpuTemp >= limits.CpuC - StartHeadroomC)
            return $"A CPU já está quente ({cpuTemp:0} °C). Espere esfriar abaixo de {limits.CpuC - StartHeadroomC:0} °C.";
        if (loads.Gpu && gpuTemp >= limits.GpuC - StartHeadroomC)
            return $"A GPU já está quente ({gpuTemp:0} °C). Espere esfriar abaixo de {limits.GpuC - StartHeadroomC:0} °C.";
        return null;
    }

    private async Task<SensorSnapshot> NextSnapshotAsync(CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(SensorTimeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        return await snapshots.Reader.ReadAsync(linked.Token).ConfigureAwait(false);
    }

    private void StopLoads()
    {
        // As duas cargas param ao mesmo tempo: a placa não espera os núcleos da CPU terminarem (e vice-versa).
        var gpuStop = Task.Run(() =>
        {
            try { gpu.Stop(); } catch (Exception) { /* parar tudo é mais importante que relatar */ }
        });
        try { cpuRam.Stop(); } catch (Exception) { }
        gpuStop.Wait();
    }

    private void Report(TestStage stage, TimeSpan stageRemaining, TimeSpan totalRemaining, GuardDecision guard,
        SensorSnapshot snap, double? fps, GuardLimits limits) =>
        Progress?.Invoke(new TestProgress(stage, Clamp(stageRemaining), Clamp(totalRemaining), guard, snap, fps, limits)
        {
            Lag = time.GetUtcNow() - snap.At,
        });

    private static TimeSpan Clamp(TimeSpan t) => t < TimeSpan.Zero ? TimeSpan.Zero : t;
}
