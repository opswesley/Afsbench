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

/// <summary>Benchmarks: rodar um teste, a fila de testes, parar e o fechamento do programa.</summary>
public sealed partial class BenchmarksViewModel
{
    /// <summary>
    /// Rodar de uma linha: a Estabilidade começa, um teste de nota roda; a linha que está rodando para (por isso o
    /// comando aceita ser chamado enquanto roda).
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RunAsync(BenchmarkRow row)
    {
        if (IsRunning)
        {
            if (row.IsRunningNow)
                Stop();
            return Task.CompletedTask;
        }
        return row.IsStability ? StartStabilityAsync(row) : RunSequenceAsync([row]);
    }

    /// <summary>Os testes de nota da peça escolhida, um depois do outro (sem a Estabilidade).</summary>
    [RelayCommand]
    private Task RunPartAsync() => RunSequenceAsync(SelectedPart.Tests);

    /// <summary>Todos os testes de nota de todas as peças (sem as Estabilidades).</summary>
    [RelayCommand]
    private Task RunAllAsync() => RunSequenceAsync(Rows);

    private async Task RunSequenceAsync(IReadOnlyList<BenchmarkRow> list)
    {
        if (IsRunning || list.Count == 0)
            return;
        if (list.Count == 1)
            Select(list[0]);
        if (busyElsewhere())
        {
            Message = BusyMessage;
            return;
        }
        var runnable = list.Where(r => !(r.Test.UsesGpu && gpuProtected())).ToList();
        if (runnable.Count == 0)
        {
            Message = GpuProtectedMessage;
            return;
        }
        Message = null;
        IsRunning = true;
        cts = new CancellationTokenSource();
        BenchmarkResult? last = null;
        var done = 0;
        try
        {
            for (var i = 0; i < runnable.Count && !cts.IsCancellationRequested; i++)
            {
                var row = runnable[i];
                // Mostra a peça e a linha que está rodando.
                if (SelectedPart.Part != row.Test.Part && Parts.FirstOrDefault(p => p.Part == row.Test.Part) is { } part)
                    SelectPart(part);
                Select(row);
                QueueText = runnable.Count > 1 ? $"teste {i + 1} de {runnable.Count}" : null;
                last = await RunOneAsync(row, cts.Token);
                if (last.Score is not null)
                    done++;
                // Parado por você ou pela guarda: o resto não roda.
                if (last.Outcome is nameof(TestOutcome.Interrompido) or nameof(TestOutcome.Abortado))
                    break;
            }
            if (Message is null && last is not null)
                Message = runnable.Count == 1 ? Summary(last)
                    : last.Score is null && last.Outcome != nameof(TestOutcome.Erro) ? $"{Summary(last)} Rodaram {done} de {runnable.Count} testes."
                    : $"Rodaram {done} de {runnable.Count} testes. Veja as notas nas linhas e anote o que mudou no histórico.";
            if (runnable.Count < list.Count && Message is not null)
                Message += " Os testes de GPU não rodaram: a placa está protegida.";
        }
        finally
        {
            IsRunning = false;
            RunningName = null;
            QueueText = null;
            cts.Dispose();
            cts = null;
        }
    }

    private async Task<BenchmarkResult> RunOneAsync(BenchmarkRow row, CancellationToken ct)
    {
        RunningName = row.Name;
        StageText = "Preparando";
        ProgressFraction = 0;
        TempText = "";
        WarningText = null;
        row.IsRunningNow = true;
        row.CanPress = true;
        try
        {
            // Disco e carregamento: a unidade entra na configuração (a comparação só junta a mesma unidade).
            var drive = row.Test.UsesDrive ? SelectedDrive ?? Drives.FirstOrDefault() : null;
            var config = row.Test == BenchmarkCatalog.Disk ? DiskConfig(DiskSize) : row.Test.Config;
            var test = drive is null ? row.Test with { Config = config } : row.Test with { Config = $"{config} · unidade {drive.Label}" };
            var result = await runner.RunAsync(test, engineFor(row.Test, drive?.Root, DiskSize.Mb), limits(), parts(), ct);
            SaveResult(result, once: false);
            Reload();
            return result;
        }
        finally
        {
            row.IsRunningNow = false;
            row.CanPress = !IsRunning;
        }
    }

    [RelayCommand]
    private void Stop() => cts?.Cancel();

    private void OnProgress(BenchmarkProgress p)
    {
        StageText = p.Stage switch
        {
            BenchmarkStage.Aquecendo => "Aquecendo (não conta na nota)",
            BenchmarkStage.Medindo => $"Passada {p.Pass} de {p.Passes}",
            BenchmarkStage.Finalizado => "Terminando",
            _ => "Preparando",
        };
        ProgressFraction = p.Fraction;
        TempText = p.Test.Part switch
        {
            BenchmarkPart.Cpu => $"CPU {Units.Format(p.CpuTempC, "°C")} (limite {p.Limits.CpuC:0} °C)",
            BenchmarkPart.Gpu => $"GPU {Units.Format(p.GpuTempC, "°C")} (limite {p.Limits.GpuC:0} °C)",
            _ => "",
        };
        WarningText = p.Warning;
    }

    /// <summary>Para o que estiver rodando (fechamento do programa), sem esperar.</summary>
    public void StopNow() => cts?.Cancel();

    /// <summary>
    /// Fechamento do programa: para o que estiver rodando e, se for a Estabilidade, espera ela terminar (até
    /// <paramref name="wait"/>) e grava o tempo que rodou. O resto do programa fecha logo depois, então a gravação
    /// não pode ficar para depois.
    /// </summary>
    public void StopAndSave(TimeSpan wait)
    {
        cts?.Cancel();
        if (stabilityTask is not { } task || stabilityRow is not { } row)
            return;
        stabilityClosed = true;
        try
        {
            if (task.Wait(wait))
            {
                SaveResult(task.Result);
                return;
            }
        }
        catch (AggregateException ex)
        {
            Log?.Invoke("A estabilidade parou com erro ao fechar o AfsBench", ex.InnerException ?? ex);
        }
        // Não parou a tempo (a placa e o processador levam alguns segundos para desligar): grava o tempo até ali,
        // sem nota de sucesso, para a Estabilidade não sumir do histórico.
        var partial = ClosedEarly(row);
        Log?.Invoke($"A estabilidade não parou em {wait.TotalSeconds:0} s ao fechar o AfsBench: gravado o tempo até ali "
            + $"({partial.Details![StabilityRunner.MinutesKey].ToString("0.#", PtBr)} min)", null);
        SaveResult(partial);
    }

    /// <summary>Andamento que vai direto para a tela (sem depender do contexto de quem criou).</summary>
    private sealed class PostProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
