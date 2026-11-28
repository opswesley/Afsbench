using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.App.Presentation;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;
using AfsBench.Core.Testing;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Benchmarks: a Estabilidade (teste longo, sem nota) e o fechamento antes de terminar.</summary>
public sealed partial class BenchmarksViewModel
{
    // ---- Estabilidade ----

    private async Task StartStabilityAsync(BenchmarkRow row)
    {
        Select(row);
        if (stability is null || (row.IsMemoryStability && MemoryCheck is null))
        {
            Message = "A estabilidade não está disponível agora.";
            return;
        }
        if (busyElsewhere())
        {
            Message = BusyMessage;
            return;
        }
        if (row.Test.UsesGpu && gpuProtected())
        {
            Message = GpuProtectedMessage;
            return;
        }
        Message = null;
        IsRunning = true;
        IsStabilityRunning = true;
        stabilityRow = row;
        row.IsRunningNow = true;
        row.CanPress = true;
        RunningName = row.Name;
        StageText = "Preparando";
        ProgressFraction = 0;
        TempText = "";
        WarningText = null;
        row.Minutes = 0;
        row.BadgeText = row.IsOpen ? "0 min sem problema" : "testando";
        row.BadgeOk = true;
        row.BadgeBad = false;
        row.StabilitySub = "começando";
        stabilityStartedAt = Time.GetUtcNow();
        stabilityClosed = false;
        cts = new CancellationTokenSource();
        try
        {
            stabilityTask = row.IsMemoryStability
                ? stability.RunMemoryAsync(MemoryCheck!, new PostProgress<MemoryCheckProgress>(p => post(() => OnMemoryProgress(p))), parts(),
                    cts.Token, SaveMemoryCheck)
                : stability.RunAsync(row.Test, StabilityOptions?.Invoke() ?? new RunOptions(GpuProtected: gpuProtected()), parts(), cts.Token);
            var result = await stabilityTask;
            if (!stabilityClosed)
                SaveResult(result);
            Message ??= StabilityMilestones.Summary(result) + ".";
        }
        catch (InvalidOperationException) when (busyElsewhere())
        {
            // Outro teste começou no mesmo instante (o motor recusa dois).
            Message = BusyMessage;
        }
        catch (Exception ex)
        {
            Log?.Invoke("A estabilidade parou com um erro", ex);
            Message = "A estabilidade parou com um erro: " + ex.Message;
        }
        finally
        {
            stabilityTask = null;
            stabilityRow = null;
            row.IsRunningNow = false;
            IsStabilityRunning = false;
            IsRunning = false;
            RunningName = null;
            cts.Dispose();
            cts = null;
            Reload();
        }
    }

    private void OnStabilityProgress(StabilityProgress p)
    {
        if (stabilityRow is not { } row || row.Test.Id != p.Test.Id)
            return;
        var whole = (int)Math.Floor(p.Elapsed.TotalMinutes);
        row.Minutes = p.Elapsed.TotalMinutes;
        row.BadgeText = $"{whole} min sem problema";
        row.BadgeOk = true;
        var (temp, limit, part) = p.Test.Part == BenchmarkPart.Gpu ? (p.GpuTempC, p.Limits.GpuC, "placa") : (p.CpuTempC, p.Limits.CpuC, "processador");
        TempText = $"{(part == "placa" ? "GPU" : "CPU")} {Units.Format(temp, "°C")} (limite {limit:0} °C)";
        row.StabilitySub = $"rodando agora: {p.Label}, {part} a {Units.Format(temp, "°C")}";
        StageText = $"{whole} min, {p.Label}";
        ProgressFraction = Math.Clamp(p.Elapsed.TotalMinutes / StabilityMilestones.Marks[^1], 0, 1);
        WarningText = p.Warning;
    }

    private void OnMemoryProgress(MemoryCheckProgress p)
    {
        if (stabilityRow is not { IsMemoryStability: true } row)
            return;
        var pct = Math.Clamp(p.Fraction, 0, 1);
        row.BadgeText = p.Errors > 0 ? "Achou erro" : "testando";
        row.BadgeOk = p.Errors == 0;
        row.BadgeBad = p.Errors > 0;
        row.StabilityDetail = $"{p.Errors.ToString("N0", PtBr)} erro{(p.Errors == 1 ? "" : "s")} até agora";
        row.StabilitySub = $"passada {p.Pass} de {p.TotalPasses}, {pct.ToString("0%", PtBr)}";
        StageText = row.StabilitySub;
        ProgressFraction = pct;
    }

    /// <summary>O selo e a linha de baixo da Estabilidade pelo último resultado.</summary>
    private void FillStability(BenchmarkRow row)
    {
        var mine = history.Where(h => h.TestId == row.Test.Id).OrderBy(h => h.StartedAt).ToList();
        var last = mine.LastOrDefault();
        row.BadgeOk = last?.Outcome == nameof(TestOutcome.Concluido);
        row.BadgeBad = last?.Outcome == nameof(TestOutcome.Abortado);
        row.CountText = mine.Count == 0 ? "" : mine.Count == 1 ? "1 vez" : $"{mine.Count} vezes";
        double Detail(BenchmarkResult r, string key) => r.Details is { } d && d.TryGetValue(key, out var v) && double.IsFinite(v) ? v : 0;
        if (last is null)
        {
            row.BadgeText = "ainda não rodou";
            row.Minutes = 0;
            row.StabilitySub = row.IsOpen ? "aperte Iniciar e deixe rodar até um dos marcos" : "leva uns 12 minutos, o PC fica lento enquanto roda";
            row.StabilityDetail = "";
            return;
        }
        var minutes = Detail(last, StabilityRunner.MinutesKey);
        var errors = (long)Detail(last, StabilityRunner.ErrorsKey);
        row.Minutes = minutes;
        if (row.IsMemoryStability)
        {
            var totalErrors = (long)mine.Sum(r => Detail(r, StabilityRunner.ErrorsKey));
            row.BadgeText = row.BadgeOk ? "Aguentou" : row.BadgeBad ? "Achou erro" : "Não terminou";
            row.StabilityDetail = $"{totalErrors.ToString("N0", PtBr)} erro{(totalErrors == 1 ? "" : "s")} em {row.CountText}";
            row.StabilitySub = StabilityMilestones.Summary(last);
            return;
        }
        var max = row.Test.Part == BenchmarkPart.Gpu ? last.GpuMaxC : last.CpuMaxC;
        var maxText = max is { } m ? $", máxima {m.ToString("0", PtBr)} °C" : "";
        var whole = (int)Math.Floor(minutes);
        row.BadgeText = row.BadgeOk ? $"{whole} min sem problema"
            : row.BadgeBad ? (whole >= 1 ? $"Parou aos {whole} min" : "Parou")
            : "Não terminou";
        row.StabilitySub = row.BadgeBad ? $"última vez: {last.Reason}"
            : last.Reason == ClosedEarlyReason ? $"última vez: fechado antes de terminar, aos {whole} min"
            : $"última vez: {StabilityMilestones.Level(TimeSpan.FromMinutes(minutes)).Label}{maxText}, {errors.ToString("N0", PtBr)} erro{(errors == 1 ? "" : "s")}";
    }

    /// <summary>A Estabilidade que estava rodando, fechada antes de terminar: os minutos do último andamento.</summary>
    private BenchmarkResult ClosedEarly(BenchmarkRow row)
    {
        var now = Time.GetUtcNow();
        var minutes = row.IsOpen ? row.Minutes : (now - stabilityStartedAt).TotalMinutes;
        minutes = Math.Round(Math.Max(0, double.IsFinite(minutes) ? minutes : 0), 1);
        (string? Cpu, string? Gpu) names;
        try { names = parts(); }
        catch (Exception) { names = (null, null); }
        return new BenchmarkResult($"{stabilityStartedAt.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture)}_{row.Test.Id}", row.Test.Id, row.Test.Name,
            row.Test.Config, stabilityStartedAt, now, nameof(TestOutcome.Interrompido), ClosedEarlyReason, [], null, null, null, null,
            new Dictionary<string, double> { [StabilityRunner.MinutesKey] = minutes }, names.Cpu, names.Gpu);
    }
}
