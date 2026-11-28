using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Benchmarks;

public enum BenchmarkStage { Preparando, Aquecendo, Medindo, Finalizado }

public sealed record BenchmarkProgress(
    BenchmarkDefinition Test, BenchmarkStage Stage, int Pass, int Passes, double Fraction, double? LastScore,
    double? CpuTempC, double? GpuTempC, GuardLimits Limits, string? Warning);

/// <summary>Resultado salvo (um JSON por benchmark). <see cref="Outcome"/> usa os nomes de <see cref="TestOutcome"/>.</summary>
public sealed record BenchmarkResult(
    string Id, string TestId, string Name, string Config, DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    string Outcome, string? Reason, IReadOnlyList<double> Passes, double? Score, double? VariationPct,
    double? CpuMaxC, double? GpuMaxC, IReadOnlyDictionary<string, double>? Details, string? Cpu, string? Gpu,
    string? Note = null)
{
    /// <summary>3 passadas ou mais e diferença entre a melhor e a pior abaixo de 3% da mediana.</summary>
    public bool Reliable => Score is not null && Passes.Count >= 3 && VariationPct < BenchmarkRunner.ReliableVariationPct;
}

/// <summary>
/// Roda um benchmark: aquecimento (não conta), 3 passadas, nota pela mediana e a variação entre passadas.
/// As leituras dos sensores chegam por <see cref="Feed"/> (uma por segundo) e passam pelo <see cref="SafetyGuard"/>,
/// com os mesmos limites do estresse: passou do limite, ou ficou 4 s sem leitura, o motor é cancelado e o
/// resultado sai como "Abortado", sem nota.
/// </summary>
/// <param name="latest">Última leitura dos sensores, para conferir a temperatura antes de começar (como no estresse).</param>
/// <param name="gpuName">Placa testada: a temperatura vigiada é a dela, não a da outra placa do notebook.</param>
public sealed class BenchmarkRunner(TimeProvider time, Func<SensorSnapshot?>? latest = null, Func<string?>? gpuName = null)
{
    public static readonly TimeSpan SensorTimeout = TimeSpan.FromSeconds(4);
    public const double ReliableVariationPct = 3;

    private readonly object gate = new();
    private SafetyGuard? guard;
    private SessionStats? stats;
    private CancellationTokenSource? safety;
    private string? stopReason;
    private string? warning;
    private long lastFeedTicks;
    private double? cpuTemp, gpuTemp;
    private string? adapter;

    public event Action<BenchmarkProgress>? Progress;

    public bool IsRunning { get; private set; }

    public void Feed(SensorSnapshot snapshot)
    {
        lock (gate)
        {
            if (guard is null || safety is null)
                return;
            lastFeedTicks = time.GetTimestamp();
            stats!.Add(snapshot);
            cpuTemp = SensorPicker.CpuTemp(snapshot);
            gpuTemp = SensorPicker.GpuTemp(snapshot, adapter);
            var decision = guard.Evaluate(new GuardReadings(cpuTemp, gpuTemp, 0, 0, false));
            warning = decision.Level == GuardLevel.Warning ? decision.Message : null;
            if (decision.Level == GuardLevel.Stop)
                StopForSafety(decision.Message ?? "Parado por segurança.");
        }
    }

    private void StopForSafety(string reason)
    {
        stopReason ??= reason;
        // CancelAsync: a thread dos sensores não fica parada esperando o teste de GPU fechar (até 3 s).
        if (safety is { IsCancellationRequested: false } s)
            _ = s.CancelAsync();
    }

    public async Task<BenchmarkResult> RunAsync(BenchmarkDefinition def, IBenchmarkEngine engine, GuardLimits limits,
        (string? Cpu, string? Gpu) parts, CancellationToken ct)
    {
        if (def.Open)
            throw new ArgumentException("Teste sem limite de tempo roda pelo StabilityRunner.", nameof(def));
        if (IsRunning)
            throw new InvalidOperationException("Já tem um benchmark rodando.");
        var started = time.GetUtcNow();
        var loads = new TestLoads(def.HeatsCpu, false, def.UsesGpu);
        var gpu = gpuName?.Invoke();
        // Antes de começar, a mesma conferência do estresse: peça já quente ou sem leitura de temperatura não começa.
        if (def.NeedsSensors && latest is not null)
        {
            var refusal = latest() is { } snap
                ? TestRunner.Preflight(loads, new RunOptions(GpuAdapterName: gpu), snap, limits)
                : "Sem leitura dos sensores. Espere alguns segundos e tente de novo.";
            if (refusal is not null)
                return new BenchmarkResult($"{started.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture)}_{def.Id}", def.Id, def.Name, def.Config,
                    started, started, nameof(TestOutcome.Abortado), refusal, [], null, null, null, null, null, parts.Cpu, parts.Gpu);
        }
        IsRunning = true;
        var startTicks = time.GetTimestamp();
        var passes = new List<BenchmarkPass>();
        var stage = BenchmarkStage.Preparando;
        var passIndex = 0;
        lock (gate)
        {
            adapter = gpu;
            guard = new SafetyGuard(loads, limits);
            stats = new SessionStats();
            safety = new CancellationTokenSource();
            stopReason = null;
            warning = null;
            cpuTemp = gpuTemp = null;
            lastFeedTicks = startTicks;
        }
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, safety.Token);

        void Report()
        {
            BenchmarkProgress p;
            lock (gate)
            {
                var elapsed = time.GetElapsedTime(startTicks);
                var fraction = def.Estimated > TimeSpan.Zero ? Math.Clamp(elapsed / def.Estimated, 0, 0.99) : 0;
                p = new BenchmarkProgress(def, stage, passIndex, def.Passes, fraction, passes.LastOrDefault()?.Score,
                    cpuTemp, gpuTemp, limits, warning);
            }
            Progress?.Invoke(p);
        }

        // Relógio de 1 s: progresso na tela e vigia dos sensores (teste que esquenta peça precisa de leitura).
        using var watchdog = time.CreateTimer(_ =>
        {
            if (def.NeedsSensors && time.GetElapsedTime(Volatile.Read(ref lastFeedTicks)) > SensorTimeout)
                lock (gate)
                    StopForSafety("Sem leitura dos sensores. Teste parado por segurança.");
            Report();
        }, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));

        string outcome;
        string? reason = null;
        try
        {
            await Task.Factory.StartNew(() =>
            {
                if (engine.Prepare(linked.Token) is { } why)
                    throw new BenchmarkUnavailableException(why);
                if (def.Warmup > TimeSpan.Zero)
                {
                    stage = BenchmarkStage.Aquecendo;
                    Report();
                    engine.RunPass(def.Warmup, linked.Token);
                    linked.Token.ThrowIfCancellationRequested();
                }
                stage = BenchmarkStage.Medindo;
                for (passIndex = 1; passIndex <= def.Passes; passIndex++)
                {
                    Report();
                    var pass = engine.RunPass(def.Pass, linked.Token);
                    // Passada cortada no meio não vale: a nota ficaria menor por causa do tempo, não da peça.
                    linked.Token.ThrowIfCancellationRequested();
                    lock (gate)
                        passes.Add(pass);
                }
                passIndex = def.Passes;
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            // A guarda pode ter parado bem no fim da última passada: o limite foi passado, então não sai como "Concluído".
            lock (gate)
                (outcome, reason) = stopReason is { } r ? (nameof(TestOutcome.Abortado), r) : (nameof(TestOutcome.Concluido), null);
        }
        catch (OperationCanceledException)
        {
            lock (gate)
                (outcome, reason) = stopReason is { } r ? (nameof(TestOutcome.Abortado), r) : (nameof(TestOutcome.Interrompido), "Parado por você.");
        }
        catch (BenchmarkUnavailableException ex)
        {
            (outcome, reason) = (nameof(TestOutcome.Erro), ex.Message);
        }
        catch (Exception ex)
        {
            (outcome, reason) = (nameof(TestOutcome.Erro), "O teste falhou: " + ex.Message);
        }
        finally
        {
            try { engine.Dispose(); }
            catch (Exception) { /* janela ou arquivo já fechados */ }
        }

        stage = BenchmarkStage.Finalizado;
        SessionStats finalStats;
        lock (gate)
        {
            finalStats = stats!;
            guard = null;
            safety.Dispose();
            safety = null;
        }
        IsRunning = false;

        var done = outcome == nameof(TestOutcome.Concluido) && passes.Count == def.Passes;
        var scores = passes.Select(p => p.Score).ToList();
        var median = done ? Median(scores) : (double?)null;
        var medianPass = done ? passes.OrderBy(p => p.Score).ElementAt(passes.Count / 2) : null;
        return new BenchmarkResult(
            $"{started.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture)}_{def.Id}", def.Id, def.Name, def.Config, started, time.GetUtcNow(),
            outcome, reason, scores, median, done && median > 0 ? (scores.Max() - scores.Min()) / median * 100 : null,
            finalStats[Metric.CpuTemp].Max, finalStats[Metric.GpuTemp].Max, medianPass?.Details, parts.Cpu, engine.Adapter ?? parts.Gpu);
    }

    public static double Median(IReadOnlyList<double> values)
    {
        var sorted = values.Order().ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }
}

/// <summary>O motor não dá para rodar neste PC (sem ray tracing, sem DirectX 12...). Vira resultado "Erro" com o motivo.</summary>
public sealed class BenchmarkUnavailableException(string message) : Exception(message);
