using System.Globalization;
using AfsBench.Core.Formatting;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed partial class PassOption(int value) : ObservableObject
{
    public int Value { get; } = value;
    [ObservableProperty] public partial bool IsSelected { get; set; }
}

/// <summary>
/// Tela "Memória RAM": resumo dos pentes e velocidade (para mostrar na live) e o teste completo de erros
/// (para conferir memória nova ou usada; demora, não é para live).
/// </summary>
public sealed partial class MemoryViewModel(
    Func<HardwareInventory?> inventory,
    Func<CancellationToken, Task<MemorySpeedResult>> measureSpeed,
    Func<int, IProgress<MemoryCheckProgress>, CancellationToken, Task<MemoryCheckResult>> runCheck,
    Action<Action> postToUi) : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private CancellationTokenSource? checkCts;
    private string? stopReason;

    public IReadOnlyList<PassOption> PassOptions { get; } = [new(1), new(3) { IsSelected = true }, new(5)];

    [ObservableProperty] public partial string TotalText { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial string ModulesText { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial string ConfiguredSpeedText { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial string BrandsText { get; private set; } = Units.NoReading;

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(MeasureCommand), nameof(StartCheckCommand))]
    public partial bool IsMeasuring { get; private set; }
    [ObservableProperty] public partial string LatencyText { get; private set; } = "-";
    [ObservableProperty] public partial string ReadText { get; private set; } = "-";
    [ObservableProperty] public partial string WriteText { get; private set; } = "-";
    [ObservableProperty] public partial string CopyText { get; private set; } = "-";

    [ObservableProperty] public partial int SelectedPasses { get; set; } = 3;

    partial void OnSelectedPassesChanged(int value)
    {
        foreach (var o in PassOptions)
            o.IsSelected = o.Value == value;
    }
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(MeasureCommand), nameof(StartCheckCommand), nameof(StopCheckCommand))]
    public partial bool IsChecking { get; private set; }
    [ObservableProperty] public partial double CheckProgress { get; private set; }
    [ObservableProperty] public partial string CheckStatusText { get; private set; } = "Parado";
    [ObservableProperty] public partial string CheckErrorsText { get; private set; } = "0";
    [ObservableProperty] public partial string? CheckVerdict { get; private set; }
    [ObservableProperty] public partial string? CheckResultText { get; private set; }
    [ObservableProperty] public partial Zone CheckZone { get; private set; }

    public void RefreshSummary()
    {
        var mem = inventory()?.Memory;
        if (mem is null || mem.Count == 0)
            return;
        TotalText = Units.FormatBytes(mem.Sum(m => m.CapacityBytes));
        ModulesText = string.Join(" + ", mem.GroupBy(m => (m.CapacityBytes, m.Type))
            .Select(g => $"{g.Count()} × {Units.FormatBytes(g.Key.CapacityBytes)}{(g.Key.Type is { } t ? " " + t : "")}"));
        var configured = mem.Select(m => m.ConfiguredSpeedMts).Where(s => s is not null).Distinct().ToList();
        ConfiguredSpeedText = configured.Count == 0 ? Units.NoReading : string.Join(" / ", configured.Select(s => $"{s} MT/s"));
        var brands = mem.Select(m => m.Manufacturer ?? MemoryBrands.FromPartNumber(m.PartNumber)).Where(b => b is not null).Distinct().ToList();
        BrandsText = brands.Count == 0 ? Units.NoReading : string.Join(", ", brands);
    }

    /// <summary>Chamado a cada leitura de sensores: atualiza o resumo e para o teste de memória se a CPU esquentar demais.</summary>
    public void Preview(SensorSnapshot s)
    {
        if (TotalText == Units.NoReading)
            RefreshSummary();
        if (!IsChecking || checkCts is null)
            return;
        var limit = ThermalLimits.CpuLimit(ThermalLimits.DetectCpuTjMax(s), null);
        if (SensorPicker.CpuTemp(s) is { } t && t >= limit)
        {
            stopReason = $"CPU chegou a {t:0} °C (limite {limit:0} °C). Teste de memória parado.";
            checkCts.Cancel();
        }
    }

    private bool CanMeasure() => !IsMeasuring && !IsChecking;

    [RelayCommand(CanExecute = nameof(CanMeasure))]
    private async Task MeasureAsync()
    {
        IsMeasuring = true;
        LatencyText = ReadText = WriteText = CopyText = "medindo…";
        try
        {
            var r = await measureSpeed(CancellationToken.None);
            LatencyText = Units.Format(r.LatencyNs, "ns", 1);
            ReadText = Units.Format(r.ReadGBs, "GB/s", 1);
            WriteText = Units.Format(r.WriteGBs, "GB/s", 1);
            CopyText = Units.Format(r.CopyGBs, "GB/s", 1);
        }
        catch (Exception)
        {
            LatencyText = ReadText = WriteText = CopyText = "falhou";
        }
        finally
        {
            IsMeasuring = false;
        }
    }

    [RelayCommand]
    private void SelectPasses(PassOption option)
    {
        if (!IsChecking)
            SelectedPasses = option.Value;
    }

    private bool CanStartCheck() => !IsChecking && !IsMeasuring;
    private bool CanStopCheck() => IsChecking;

    [RelayCommand(CanExecute = nameof(CanStartCheck))]
    private async Task StartCheckAsync()
    {
        IsChecking = true;
        stopReason = null;
        CheckVerdict = null;
        CheckResultText = null;
        CheckProgress = 0;
        CheckErrorsText = "0";
        CheckStatusText = "Reservando memória…";
        checkCts = new CancellationTokenSource();
        var progress = new Progress(p => postToUi(() =>
        {
            CheckProgress = p.Fraction;
            CheckErrorsText = p.Errors.ToString("N0", PtBr);
            CheckStatusText = $"Passada {p.Pass} de {p.TotalPasses} · {p.PatternName} · {Units.FormatBytes(p.TestedBytes)} testados";
        }));
        try
        {
            var r = await runCheck(SelectedPasses, progress, checkCts.Token);
            ShowResult(r);
        }
        catch (Exception)
        {
            CheckVerdict = "ERRO";
            CheckZone = Zone.Perigo;
            CheckResultText = "Não foi possível concluir o teste de memória.";
        }
        finally
        {
            IsChecking = false;
            CheckStatusText = "Parado";
            checkCts.Dispose();
            checkCts = null;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStopCheck))]
    private void StopCheck()
    {
        stopReason = "Teste de memória parado pelo usuário.";
        checkCts?.Cancel();
    }

    /// <summary>Fechamento do programa.</summary>
    public void StopNow() => checkCts?.Cancel();

    private void ShowResult(MemoryCheckResult r)
    {
        var tested = Units.FormatBytes(r.TestedBytes);
        CheckErrorsText = r.Errors.ToString("N0", PtBr);
        CheckProgress = r.Cancelled ? CheckProgress : 1;
        if (r.Errors > 0)
        {
            CheckVerdict = "COM ERROS";
            CheckZone = Zone.Perigo;
            var first = r.FirstErrors.FirstOrDefault();
            CheckResultText = $"{r.Errors:N0} erros em {tested}. A memória tem defeito ou está instável (tente sem XMP/overclock e um pente por vez)."
                + (first is null ? "" : $" Primeiro erro: padrão {first.Pattern}, posição {first.Offset:N0}.");
        }
        else if (r.Cancelled)
        {
            CheckVerdict = "INTERROMPIDO";
            CheckZone = Zone.Alerta;
            CheckResultText = stopReason ?? "Teste de memória parado.";
        }
        else
        {
            CheckVerdict = "APROVADA";
            CheckZone = Zone.Ok;
            CheckResultText = $"Nenhum erro em {r.PassesDone} passada{(r.PassesDone > 1 ? "s" : "")} sobre {tested}.";
        }
    }

    private sealed class Progress(Action<MemoryCheckProgress> report) : IProgress<MemoryCheckProgress>
    {
        public void Report(MemoryCheckProgress value) => report(value);
    }
}
