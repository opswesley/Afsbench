using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Benchmarks;

/// <summary>Andamento da Estabilidade sem limite: tempo rodando, o marco alcançado e as temperaturas.</summary>
public sealed record StabilityProgress(
    BenchmarkDefinition Test, TimeSpan Elapsed, int Reached, string Label, double? CpuTempC, double? GpuTempC,
    GuardLimits Limits, string? Warning, double? Fps);

/// <summary>
/// Estabilidade em Benchmarks.
/// Processador e placa: o mesmo <see cref="TestRunner"/> dos testes de estresse (a mesma carga dos perfis
/// "Extremo" e o mesmo <see cref="SafetyGuard"/>), só que sem limite de tempo: roda até Parar, ou até a guarda
/// parar por temperatura, erro ou falta de leitura. Memória: o teste completo de Testes > Memória RAM.
/// O resultado vira um <see cref="BenchmarkResult"/> para o histórico de benchmarks (mesmo formato de sempre: os
/// minutos e os erros vão em <see cref="BenchmarkResult.Details"/>).
/// </summary>
public sealed class StabilityRunner(TestRunner runner, TimeProvider? time = null)
{
    /// <summary>Passadas do teste de memória (o padrão de Testes > Memória RAM; uns 12 min).</summary>
    public const int MemoryPasses = 3;

    public const string MinutesKey = "Minutos";
    public const string ErrorsKey = "Erros";
    public const string CpuErrorsKey = "Erros de cálculo";
    public const string MemoryErrorsKey = "Erros de memória";
    public const string HardwareErrorsKey = "Erros de hardware";
    public const string PassesKey = "Passadas";
    public const string TestedGbKey = "Memória testada (GB)";

    private readonly TimeProvider clock = time ?? TimeProvider.System;

    public event Action<StabilityProgress>? Progress;

    public bool IsRunning { get; private set; }

    /// <summary>O perfil de estresse sem limite: a carga do perfil "Extremo" da peça.</summary>
    public static TestProfile ProfileFor(BenchmarkDefinition def)
    {
        var baseId = def.Id == BenchmarkCatalog.CpuStability.Id ? "extremo-cpu"
            : def.Id == BenchmarkCatalog.GpuStability.Id ? "extremo-gpu"
            : throw new ArgumentException($"{def.Name} não é uma Estabilidade sem limite.", nameof(def));
        return TestProfiles.Get(baseId) with
        {
            Id = def.Id, Name = def.Name, Description = def.Description,
            Warmup = TimeSpan.Zero, Run = TimeSpan.Zero, Cooldown = TimeSpan.Zero, Open = true,
        };
    }

    /// <summary>Roda a Estabilidade do processador ou da placa até <paramref name="ct"/> ser cancelado (Parar) ou a guarda parar.</summary>
    public async Task<BenchmarkResult> RunAsync(BenchmarkDefinition def, RunOptions options, (string? Cpu, string? Gpu) parts, CancellationToken ct)
    {
        var profile = ProfileFor(def);
        if (IsRunning || runner.IsRunning)
            throw new InvalidOperationException("Já existe um teste rodando.");
        IsRunning = true;
        DateTimeOffset? first = null;

        void OnProgress(TestProgress p)
        {
            first ??= p.Snapshot.At;
            var elapsed = p.Snapshot.At - first.Value;
            if (elapsed < TimeSpan.Zero)
                elapsed = TimeSpan.Zero;
            var (reached, label) = StabilityMilestones.Level(elapsed);
            Progress?.Invoke(new StabilityProgress(def, elapsed, reached, label, SensorPicker.CpuTemp(p.Snapshot),
                SensorPicker.GpuTemp(p.Snapshot), p.Limits, p.Guard.Level == GuardLevel.Warning ? p.Guard.Message : null, p.Fps));
        }

        runner.Progress += OnProgress;
        try
        {
            var result = await runner.RunAsync(profile, options, ct).ConfigureAwait(false);
            return FromTest(def, result, parts);
        }
        finally
        {
            runner.Progress -= OnProgress;
            IsRunning = false;
        }
    }

    /// <summary>
    /// Resultado do estresse para o histórico. Parado por você sem nenhum erro = "N min sem problema" (nota = minutos).
    /// Parado pela guarda ou com erro = sem nota, com o motivo e os minutos até ali.
    /// </summary>
    public static BenchmarkResult FromTest(BenchmarkDefinition def, TestResult t, (string? Cpu, string? Gpu) parts)
    {
        var minutes = Math.Round(Math.Max(0, t.LoadTime.TotalMinutes), 1);
        var errors = t.CpuErrors + t.MemoryErrors + t.HardwareErrors;
        // Fechar a janela do teste de GPU (ou Esc nela) é o mesmo que apertar Parar: sem erro, conta o tempo rodado.
        var outcomeIn = t.Outcome == TestOutcome.Abortado && t.Reason == SafetyGuard.GpuWindowClosedMessage ? TestOutcome.Interrompido : t.Outcome;
        var (outcome, reason) = outcomeIn switch
        {
            // Parado ainda na preparação (a carga nem ligou): não é "0 min sem problema".
            TestOutcome.Interrompido when errors == 0 && t.LoadTime <= TimeSpan.Zero => (TestOutcome.Interrompido, "Parado por você antes de começar."),
            (TestOutcome.Interrompido or TestOutcome.Concluido) when errors == 0 => (TestOutcome.Concluido, (string?)null),
            TestOutcome.Interrompido or TestOutcome.Concluido => (TestOutcome.Abortado, ErrorsText(t)),
            _ => (outcomeIn, t.Reason),
        };
        var details = new Dictionary<string, double>
        {
            [MinutesKey] = minutes,
            [ErrorsKey] = errors,
            [CpuErrorsKey] = t.CpuErrors,
            [MemoryErrorsKey] = t.MemoryErrors,
            [HardwareErrorsKey] = t.HardwareErrors,
        };
        return new BenchmarkResult(
            $"{t.StartedAt.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture)}_{def.Id}", def.Id, def.Name, def.Config, t.StartedAt, t.EndedAt,
            outcome.ToString(), reason, [], outcome == TestOutcome.Concluido ? minutes : null, null,
            t.Stats[Metric.CpuTemp].Max, t.Stats[Metric.GpuTemp].Max, details, parts.Cpu, parts.Gpu);
    }

    /// <summary>
    /// Estabilidade da memória: chama o teste completo de Testes > Memória RAM (<paramref name="check"/>, o mesmo que
    /// a tela de memória usa) com <see cref="MemoryPasses"/> passadas. Teste que terminou também vai para
    /// <paramref name="saveLast"/> (o "último teste" da tela de memória).
    /// </summary>
    public async Task<BenchmarkResult> RunMemoryAsync(
        Func<int, IProgress<MemoryCheckProgress>, CancellationToken, Task<MemoryCheckResult>> check,
        IProgress<MemoryCheckProgress>? progress, (string? Cpu, string? Gpu) parts, CancellationToken ct,
        Action<MemoryCheckRecord>? saveLast = null)
    {
        if (IsRunning || runner.IsRunning)
            throw new InvalidOperationException("Já existe um teste rodando.");
        IsRunning = true;
        var started = clock.GetUtcNow();
        try
        {
            var token = ct;
            // Mesma proteção de temperatura do teste da tela Memória RAM (a CPU esquenta: o controlador de memória fica nela).
            if (MemoryGuard is { } mg && mg.Begin(ct, out token) is { } refusal)
                return FromMemory(new MemoryCheckResult(0, 0, MemoryPasses, 0, [], true, TimeSpan.Zero), started, clock.GetUtcNow(), parts, refusal);
            MemoryCheckResult r;
            try
            {
                r = await check(MemoryPasses, progress ?? NoProgress.Instance, token).ConfigureAwait(false);
            }
            finally
            {
                MemoryGuard?.End();
            }
            var ended = clock.GetUtcNow();
            if (!r.Cancelled && r.TestedBytes > 0)
                saveLast?.Invoke(new MemoryCheckRecord(ended, r.PassesDone, r.Errors, r.TestedBytes, r.Duration));
            return FromMemory(r, started, ended, parts, MemoryGuard?.StopReason);
        }
        finally
        {
            IsRunning = false;
        }
    }

    /// <summary>Proteção de temperatura da Estabilidade da memória (null = sem proteção, só nos testes do programa).</summary>
    public MemoryGuard? MemoryGuard { get; init; }

    /// <summary>
    /// Resultado do teste de memória para o histórico: sem erro até o fim = nota em minutos.
    /// <paramref name="guardStop"/>: a proteção parou ou não deixou começar (temperatura ou falta de leitura).
    /// </summary>
    public static BenchmarkResult FromMemory(MemoryCheckResult r, DateTimeOffset started, DateTimeOffset ended, (string? Cpu, string? Gpu) parts,
        string? guardStop = null)
    {
        var def = BenchmarkCatalog.RamStability;
        var minutes = Math.Round(Math.Max(0, r.Duration.TotalMinutes), 1);
        var (outcome, reason) =
            r.Errors > 0 ? (TestOutcome.Abortado, $"{r.Errors} erro{(r.Errors == 1 ? "" : "s")} de memória: a memória tem defeito ou está instável.")
            : guardStop is not null ? (TestOutcome.Abortado, guardStop)
            : r.Cancelled ? (TestOutcome.Interrompido, "Parado por você.")
            : r.TestedBytes <= 0 || r.PassesDone <= 0 ? (TestOutcome.Erro, "Pouca memória livre para o teste.")
            : (TestOutcome.Concluido, (string?)null);
        var details = new Dictionary<string, double>
        {
            [MinutesKey] = minutes,
            [ErrorsKey] = Math.Max(0, r.Errors),
            [PassesKey] = Math.Max(0, r.PassesDone),
            [TestedGbKey] = Math.Round(Math.Max(0, r.TestedBytes) / (double)(1L << 30), 1),
        };
        return new BenchmarkResult(
            $"{started.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture)}_{def.Id}", def.Id, def.Name, def.Config, started, ended,
            outcome.ToString(), reason, [], outcome == TestOutcome.Concluido ? minutes : null, null,
            null, null, details, parts.Cpu, parts.Gpu);
    }

    private static string ErrorsText(TestResult t)
    {
        var parts = new List<string>();
        if (t.CpuErrors > 0)
            parts.Add($"{t.CpuErrors} erro{(t.CpuErrors > 1 ? "s" : "")} de cálculo na CPU");
        if (t.MemoryErrors > 0)
            parts.Add($"{t.MemoryErrors} erro{(t.MemoryErrors > 1 ? "s" : "")} de memória");
        if (t.HardwareErrors > 0)
            parts.Add($"{t.HardwareErrors} erro{(t.HardwareErrors > 1 ? "s" : "")} de hardware no Windows");
        return "Achou " + string.Join(" e ", parts) + ".";
    }

    private sealed class NoProgress : IProgress<MemoryCheckProgress>
    {
        public static readonly NoProgress Instance = new();
        public void Report(MemoryCheckProgress value) { }
    }
}
