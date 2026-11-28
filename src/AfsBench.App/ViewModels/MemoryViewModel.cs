using System.Globalization;
using AfsBench.App.Presentation;
using AfsBench.Core.Formatting;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;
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

/// <summary>Um tracinho das barras de passadas e padrões: já feito (verde), o de agora (cor do quadro) ou falta.</summary>
public sealed partial class StepItem : ObservableObject
{
    [ObservableProperty] public partial bool IsDone { get; set; }
    [ObservableProperty] public partial bool IsCurrent { get; set; }
}

/// <summary>
/// Uma célula da grade padrões x passadas: falta (tracejada), conferindo (com a barra do padrão), feita (sem erro ou
/// com os erros dela) ou parou (o teste parou nela).
/// </summary>
public sealed partial class MatrixCell : ObservableObject
{
    [ObservableProperty] public partial bool IsWait { get; private set; } = true;
    [ObservableProperty] public partial bool IsRunning { get; private set; }
    [ObservableProperty] public partial bool IsDone { get; private set; }
    [ObservableProperty] public partial bool IsStopped { get; private set; }
    [ObservableProperty] public partial bool HasErrors { get; private set; }
    [ObservableProperty] public partial double Fraction { get; private set; }
    [ObservableProperty] public partial string Text { get; private set; } = "ainda vai rodar";
    [ObservableProperty] public partial string? Detail { get; private set; }
    /// <summary>A forma curta, para célula estreita (5 passadas em tela pequena): "sem erro", "40%", "·" (ainda vai rodar).</summary>
    [ObservableProperty] public partial string Short { get; private set; } = "·";
    internal long Errors { get; private set; }

    private void State(bool wait, bool running, bool done, bool stopped)
    {
        IsWait = wait;
        IsRunning = running;
        IsDone = done;
        IsStopped = stopped;
    }

    internal void Wait()
    {
        State(true, false, false, false);
        HasErrors = false;
        Errors = 0;
        Fraction = 0;
        Text = "ainda vai rodar";
        Short = "·";
        Detail = null;
    }

    internal void Run(double fraction, long errors)
    {
        State(false, true, false, false);
        Fraction = fraction;
        Errors = errors;
        HasErrors = errors > 0;
        Text = errors > 0 ? Erros(errors) : "conferindo";
        Detail = $"{(int)Math.Floor(fraction * 100)}%";
        Short = errors > 0 ? Text : Detail;
    }

    internal void Done(long errors, string tested)
    {
        State(false, false, true, false);
        Fraction = 1;
        Errors = errors;
        HasErrors = errors > 0;
        Text = errors > 0 ? Erros(errors) : "sem erro";
        Short = Text;
        Detail = tested;
    }

    /// <summary>O teste parou nesta célula; "errors" são os erros dela até a parada.</summary>
    internal void Stop(long errors)
    {
        State(false, false, false, true);
        Errors = errors;
        HasErrors = errors > 0;
        Short = HasErrors ? Erros(Errors) : $"parou {(int)Math.Floor(Fraction * 100)}%";
        Text = HasErrors ? $"{Erros(Errors)}, parou" : $"parou em {(int)Math.Floor(Fraction * 100)}%";
        Detail = null;
    }

    private static string Erros(long n) => $"{n.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"))} erro{(n == 1 ? "" : "s")}";
}

/// <summary>O começo de uma linha da grade: "3. Bits andando" e o que o padrão faz.</summary>
public sealed record PatternHeader(string Name, string Description);

/// <summary>Uma linha da grade: o padrão e uma célula por passada. Items junta os dois para a linha da tela.</summary>
public sealed class PatternRow(PatternHeader header, IReadOnlyList<MatrixCell> cells)
{
    public PatternHeader Header { get; } = header;
    public IReadOnlyList<MatrixCell> Cells { get; } = cells;
    public IReadOnlyList<object> Items { get; } = [header, .. cells];
}

/// <summary>
/// Um slot da placa na lista "Seus pentes": "B1", "Team Group, 8 GB DDR4", "aceita 3200, " e "rodando a 2400" (laranja
/// quando roda abaixo do que aceita) e o canal. Slot vazio só tem o rótulo.
/// </summary>
public sealed record MemorySlotRow(string Label, bool Used, string? Title, string? Accepts, string? Running, bool Slow, string? Channel)
{
    public bool HasChannel => Channel is not null;
}

/// <summary>
/// Testes > Memória RAM: os pentes, slot por slot, e o teste completo de erros (para conferir memória nova ou usada;
/// demora, não é para live), com o andamento em 6 quadros.
/// A medição de velocidade da RAM (latência, leitura, escrita e cópia: <see cref="MeasureCommand"/>) continua aqui,
/// mas não aparece nesta tela: a tela Benchmarks usa.
/// </summary>
public sealed partial class MemoryViewModel(
    Func<HardwareInventory?> inventory,
    Func<CancellationToken, Task<MemorySpeedResult>> measureSpeed,
    Func<int, IProgress<MemoryCheckProgress>, CancellationToken, Task<MemoryCheckResult>> runCheck,
    Action<Action> postToUi) : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private const double Gb = 1L << 30;
    private static int PatternCount => MemoryCheck.PatternNames.Count;
    private CancellationTokenSource? checkCts;
    private string? stopReason;
    private string? summaryKey;

    /// <summary>Memória livre agora (para "Livre para o teste"). Sem ela, fica "sem leitura" até o teste começar.</summary>
    public Func<long>? AvailableBytes { get; init; }

    /// <summary>Layout da máquina (número de slots e se é notebook). Pode devolver null.</summary>
    public Func<MachineLayout?>? Layout { get; set; }

    /// <summary>Último teste completo salvo e onde salvar o novo.</summary>
    public Func<MemoryCheckRecord?>? LoadLast { get; init; }
    public Action<MemoryCheckRecord>? SaveLast { get; init; }

    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>
    /// Um benchmark, uma Estabilidade (Benchmarks) ou um teste de estresse (Testes ao vivo) está rodando: o teste e a
    /// medição da memória esperam ele terminar.
    /// </summary>
    public Func<bool>? BenchmarkRunning { get; init; }

    public const string BusyMessage = "Tem um benchmark ou um teste de estresse rodando. Espere ele terminar para testar a memória.";

    public IReadOnlyList<PassOption> PassOptions { get; } = [new(1), new(3) { IsSelected = true }, new(5)];

    // Resumo dos pentes
    [ObservableProperty] public partial string TotalText { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial string ModulesText { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial string ConfiguredSpeedText { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial string BrandsText { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial IReadOnlyList<MemorySlotRow> Slots { get; private set; } = [];
    [ObservableProperty] public partial RamArtSpec RamSpec { get; private set; } = new([""], false);
    /// <summary>Algum pente roda abaixo do que aceita.</summary>
    [ObservableProperty] public partial bool HasSlowSticks { get; private set; }
    [ObservableProperty] public partial string FreeText { get; private set; } = Units.NoReading;
    [ObservableProperty] public partial bool HasLast { get; private set; }
    [ObservableProperty] public partial bool LastHasErrors { get; private set; }
    [ObservableProperty] public partial string LastTitle { get; private set; } = "Nenhum ainda";
    [ObservableProperty] public partial string LastSub { get; private set; } = "aparece aqui quando um teste terminar todas as passadas";

    // Velocidade da RAM (usada pela tela Benchmarks)
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(MeasureCommand), nameof(StartCheckCommand))]
    public partial bool IsMeasuring { get; private set; }
    [ObservableProperty] public partial string LatencyText { get; private set; } = "-";
    [ObservableProperty] public partial string ReadText { get; private set; } = "-";
    [ObservableProperty] public partial string WriteText { get; private set; } = "-";
    [ObservableProperty] public partial string CopyText { get; private set; } = "-";

    // Teste completo
    [ObservableProperty] public partial int SelectedPasses { get; set; } = 3;

    partial void OnSelectedPassesChanged(int value)
    {
        foreach (var o in PassOptions)
            o.IsSelected = o.Value == value;
        if (IsChecking)
            return;
        // Outra escolha de passadas: o resultado anterior sai junto com os quadros.
        ResetTiles(value);
        CheckVerdict = null;
        CheckResultText = null;
        CheckProgress = 0;
        CheckErrorsText = "0";
        HasErrors = false;
        Badge(IdleBadge, null);
    }

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(MeasureCommand), nameof(StartCheckCommand), nameof(StopCheckCommand))]
    public partial bool IsChecking { get; private set; }
    [ObservableProperty] public partial double CheckProgress { get; private set; }
    [ObservableProperty] public partial string CheckStatusText { get; private set; } = "Parado";
    [ObservableProperty] public partial string CheckErrorsText { get; private set; } = "0";
    [ObservableProperty] public partial bool HasErrors { get; private set; }
    [ObservableProperty] public partial string? CheckVerdict { get; private set; }
    [ObservableProperty] public partial string? CheckResultText { get; private set; }
    [ObservableProperty] public partial Zone CheckZone { get; private set; }
    [ObservableProperty] public partial string ProgressPercentText { get; private set; } = "0% do teste";
    [ObservableProperty] public partial string RemainingText { get; private set; } = "calculando quanto falta";

    // Os 6 quadros
    [ObservableProperty] public partial string ErrorsSub { get; private set; } = "nenhum valor voltou diferente do que foi gravado";
    [ObservableProperty] public partial string ErrorsBadge { get; private set; } = IdleBadge;
    private const string IdleBadge = "Aperte Iniciar para começar";
    [ObservableProperty] public partial bool BadgeOk { get; private set; }
    [ObservableProperty] public partial bool BadgeWarn { get; private set; }
    [ObservableProperty] public partial bool BadgeBad { get; private set; }
    [ObservableProperty] public partial string? CheckedValue { get; private set; } = "0";
    [ObservableProperty] public partial string CheckedSub { get; private set; } = "da memória livre";
    [ObservableProperty] public partial double PatternProgress { get; private set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RemainingShown))] [NotifyPropertyChangedFor(nameof(RemainingUnitShown))]
    public partial string? RemainingValue { get; private set; }
    /// <summary>O número do quadro Falta: "-" enquanto não há estimativa (em vez de "sem leitura", que parece erro de sensor).</summary>
    public string RemainingShown => RemainingValue ?? "-";
    /// <summary>A unidade só aparece junto de um número.</summary>
    public string RemainingUnitShown => RemainingValue is null ? "" : RemainingUnit;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RemainingUnitShown))] public partial string RemainingUnit { get; private set; } = "min";
    [ObservableProperty] public partial string RemainingSub { get; private set; } = "ainda não começou";
    [ObservableProperty] public partial string PassValue { get; private set; } = "0";
    [ObservableProperty] public partial string PassUnit { get; private set; } = "de 3";
    [ObservableProperty] public partial IReadOnlyList<StepItem> PassSteps { get; private set; } = Steps(3);
    [ObservableProperty] public partial string PatternValue { get; private set; } = "0";
    public string PatternUnit { get; } = $"de {MemoryCheck.PatternNames.Count}";
    [ObservableProperty] public partial string PatternSub { get; private set; } = "cada passada repete os 5 padrões";
    public IReadOnlyList<StepItem> PatternSteps { get; } = Steps(MemoryCheck.PatternNames.Count);
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RateShown))] [NotifyPropertyChangedFor(nameof(RateUnitShown))]
    public partial string? RateValue { get; private set; }
    /// <summary>O número do quadro Velocidade da conferência: "-" até a primeira medida.</summary>
    public string RateShown => RateValue ?? "-";
    public string RateUnitShown => RateValue is null ? "" : "GB/s";

    // Grade padrões x passadas (refeita só quando muda o número de passadas)
    [ObservableProperty] public partial IReadOnlyList<PatternRow> Matrix { get; private set; } = Grade(3);
    [ObservableProperty] public partial IReadOnlyList<string> MatrixColumns { get; private set; } = Colunas(3);
    private MatrixCell? runningCell;
    private long? endErrors;
    private long errorsBefore;

    private static PatternRow[] Grade(int passes) =>
        [.. MemoryCheck.PatternNames.Select((n, i) => new PatternRow(new($"{i + 1}. {n}", MemoryCheck.PatternDescriptions[i]),
            [.. Enumerable.Range(0, passes).Select(_ => new MatrixCell())]))];

    private static string[] Colunas(int passes) => ["Padrão", .. Enumerable.Range(1, passes).Select(p => $"Passada {p}")];

    partial void OnFreeTextChanged(string value)
    {
        if (!IsChecking)
            CheckedSub = value == Units.NoReading ? "da memória livre" : $"de {value} livres";
    }

    private static StepItem[] Steps(int n) => [.. Enumerable.Range(0, n).Select(_ => new StepItem())];

    /// <summary>Relê os pentes do inventário e do layout. Só refaz a lista quando algo mudou.</summary>
    public void RefreshSummary()
    {
        LoadLastOnce();
        var mem = inventory()?.Memory;
        if (mem is null || mem.Count == 0)
            return;
        MachineLayout? layout = null;
        try { layout = Layout?.Invoke(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { }

        var key = string.Join("|", mem.Select(m => $"{m.Slot};{m.CapacityBytes};{m.Type};{m.SpeedMts};{m.ConfiguredSpeedMts};{m.Manufacturer};{m.PartNumber}"))
            + $"|{layout?.MemorySlots}|{layout?.IsLaptop}";
        if (key == summaryKey)
            return;
        summaryKey = key;

        TotalText = Units.FormatBytes(mem.Sum(m => m.CapacityBytes));
        ModulesText = string.Join(" + ", mem.GroupBy(m => (m.CapacityBytes, m.Type))
            .Select(g => $"{g.Count()} × {Units.FormatBytes(g.Key.CapacityBytes)}{(g.Key.Type is { } t ? " " + t : "")}"));
        var configured = mem.Select(m => m.ConfiguredSpeedMts).Where(s => s is not null).Distinct().ToList();
        ConfiguredSpeedText = configured.Count == 0 ? Units.NoReading : string.Join(" / ", configured.Select(s => $"{s} MT/s"));
        var brands = mem.Select(m => m.Manufacturer ?? MemoryBrands.FromPartNumber(m.PartNumber)).Where(b => b is not null).Distinct().ToList();
        BrandsText = brands.Count == 0 ? Units.NoReading : string.Join(", ", brands);

        var slots = HomeSummary.Slots(mem, layout?.MemorySlots);
        Slots = [.. slots.Select(Row)];
        HasSlowSticks = slots.Any(s => s.Used && s.Slow);
        var labels = PartsSheet.RamLabels(inventory());
        RamSpec = new(labels.Count > 0 ? labels : [""], layout?.IsLaptop ?? false);
        if (!IsChecking)
            RefreshFree();
    }

    private static MemorySlotRow Row(SlotStick s)
    {
        var channel = s.Label is [var letter and >= 'A' and <= 'H', >= '0' and <= '9'] ? $"canal {letter}" : null;
        if (s.Module is not { } m)
            return new(s.Label, false, null, null, null, false, channel);
        var title = string.Join(", ", new[] { PartsSheet.Brand(m), $"{Units.FormatBytes(m.CapacityBytes)} {m.Type}".Trim() }.Where(x => !string.IsNullOrEmpty(x)));
        var accepts = m.SpeedMts is > 0 ? $"aceita {m.SpeedMts}, " : null;
        var running = m.ConfiguredSpeedMts is > 0 ? $"rodando a {m.ConfiguredSpeedMts}" : "velocidade sem leitura";
        return new(s.Label, true, title, accepts, running, s.Slow, channel);
    }

    private bool lastLoaded;

    private void LoadLastOnce()
    {
        if (lastLoaded)
            return;
        lastLoaded = true;
        try
        {
            if (LoadLast?.Invoke() is { } r)
                ShowLast(r);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private void ShowLast(MemoryCheckRecord r)
    {
        HasLast = true;
        LastHasErrors = r.Errors > 0;
        LastTitle = $"{r.Passes} passada{(r.Passes == 1 ? "" : "s")}, {r.Errors.ToString("N0", PtBr)} erro{(r.Errors == 1 ? "" : "s")}";
        LastSub = $"{TimeZoneInfo.ConvertTime(r.EndedAt, Time.LocalTimeZone).ToString("dd/MM/yyyy", PtBr)}, levou {Duration(r.Duration)}";
    }

    private static string Duration(TimeSpan d) =>
        d.TotalMinutes < 1 ? "menos de 1 min"
        : d.TotalHours < 1 ? $"{(int)Math.Round(d.TotalMinutes)} min"
        : $"{(int)d.TotalHours} h {d.Minutes:00} min";

    private void RefreshFree()
    {
        if (AvailableBytes is null)
            return;
        try { FreeText = Units.FormatBytes(MemoryCheck.Budget(AvailableBytes())); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    /// <summary>Chamado a cada leitura de sensores: atualiza o resumo e para o teste de memória se a CPU esquentar demais.</summary>
    public void Preview(SensorSnapshot s)
    {
        if (TotalText == Units.NoReading)
            RefreshSummary();
        if (!IsChecking || checkCts is null)
        {
            RefreshFree();
            return;
        }
        // Sem a proteção completa (só nos testes do programa): pelo menos para no limite.
        if (Guard is not null)
            return;
        var limit = ThermalLimits.CpuLimit(ThermalLimits.DetectCpuTjMax(s), null);
        if (SensorPicker.CpuTemp(s) is { } t && t >= limit)
        {
            stopReason = $"CPU chegou a {t:0} °C (limite {limit:0} °C). Teste de memória parado.";
            checkCts.Cancel();
        }
    }

    /// <summary>
    /// Proteção de temperatura do teste (recebe as leituras direto dos sensores): confere antes de começar, para no
    /// limite, sem leitura da CPU ou quando as leituras param.
    /// </summary>
    public MemoryGuard? Guard { get; init; }

    private bool CanMeasure() => !IsMeasuring && !IsChecking;

    /// <summary>Velocidade da RAM: latência, leitura, escrita e cópia. Leva uns 10 segundos.</summary>
    [RelayCommand(CanExecute = nameof(CanMeasure))]
    private async Task MeasureAsync()
    {
        // Recusa sem apagar a medição anterior.
        if (BenchmarkRunning?.Invoke() == true)
            return;
        IsMeasuring = true;
        LatencyText = ReadText = WriteText = CopyText = "medindo…";
        using var cts = new CancellationTokenSource();
        measureCts = cts;
        try
        {
            var r = await measureSpeed(cts.Token);
            LatencyText = Units.Format(r.LatencyNs, "ns", 1);
            ReadText = Units.Format(r.ReadGBs, "GB/s", 1);
            WriteText = Units.Format(r.WriteGBs, "GB/s", 1);
            CopyText = Units.Format(r.CopyGBs, "GB/s", 1);
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("pouca RAM", StringComparison.Ordinal))
        {
            LatencyText = ReadText = WriteText = CopyText = "pouca RAM livre";
        }
        catch (Exception)
        {
            LatencyText = ReadText = WriteText = CopyText = "falhou";
        }
        finally
        {
            measureCts = null;
            IsMeasuring = false;
        }
    }

    // A medição de velocidade em andamento: o fechamento do programa a interrompe.
    private CancellationTokenSource? measureCts;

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
        if (BenchmarkRunning?.Invoke() == true)
        {
            CheckVerdict = null;
            CheckResultText = BusyMessage;
            return;
        }
        var own = new CancellationTokenSource();
        var token = own.Token;
        if (Guard is { } guard && guard.Begin(own.Token, out token) is { } refusal)
        {
            own.Dispose();
            CheckVerdict = null;
            CheckResultText = refusal;
            return;
        }
        IsChecking = true;
        stopReason = null;
        CheckVerdict = null;
        CheckResultText = null;
        CheckProgress = 0;
        CheckErrorsText = "0";
        HasErrors = false;
        CheckStatusText = "Reservando memória…";
        ResetTiles(SelectedPasses);
        Badge("Tudo certo até aqui", Zone.Ok);
        checkCts = own;
        var progress = new Progress(p => postToUi(() => ShowProgress(p)));
        try
        {
            MemoryCheckResult r;
            try
            {
                r = await runCheck(SelectedPasses, progress, token);
            }
            finally
            {
                Guard?.End();
            }
            if (Guard?.StopReason is { } why)
                stopReason = why;
            ShowResult(r);
        }
        catch (Exception)
        {
            CheckVerdict = "Erro";
            CheckZone = Zone.Perigo;
            CheckResultText = "Não foi possível concluir o teste de memória.";
            Badge("O teste não terminou", Zone.Alerta);
        }
        finally
        {
            // Nada fica como "agora" depois do fim (terminou, parou ou deu erro).
            foreach (var s in PassSteps.Concat(PatternSteps))
                s.IsCurrent = false;
            runningCell?.Stop(endErrors is { } e ? e - errorsBefore : runningCell.Errors);
            endErrors = null;
            runningCell = null;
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
    public void StopNow()
    {
        checkCts?.Cancel();
        try { measureCts?.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    // Quadros zerados para um teste de "passes" passadas (parado ou começando).
    private void ResetTiles(int passes)
    {
        if (PassSteps.Count != passes)
            PassSteps = Steps(passes);
        if (Matrix[0].Cells.Count != passes)
        {
            Matrix = Grade(passes);
            MatrixColumns = Colunas(passes);
        }
        foreach (var row in Matrix)
            foreach (var c in row.Cells)
                c.Wait();
        runningCell = null;
        errorsBefore = 0;
        foreach (var s in PassSteps.Concat(PatternSteps))
            s.IsDone = s.IsCurrent = false;
        PassValue = "0";
        PassUnit = $"de {passes}";
        PatternValue = "0";
        PatternSub = $"cada passada repete os {PatternCount} padrões";
        CheckedValue = "0";
        OnFreeTextChanged(FreeText);
        PatternProgress = 0;
        RemainingValue = null;
        RemainingSub = "0% do teste completo";
        ProgressPercentText = "0% do teste";
        RemainingText = "calculando quanto falta";
        RateValue = null;
        ErrorsSub = "nenhum valor voltou diferente do que foi gravado";
    }

    private void ShowProgress(MemoryCheckProgress p)
    {
        if (!IsChecking)
            return;
        var pattern = Math.Clamp(p.Pattern, 1, PatternCount);
        var name = MemoryCheck.PatternNames[pattern - 1];
        CheckProgress = p.Fraction;
        CheckErrorsText = p.Errors.ToString("N0", PtBr);
        HasErrors = p.Errors > 0;
        CheckStatusText = $"passada {p.Pass} de {p.TotalPasses}, padrão {pattern} de {PatternCount}: {name}";
        var percent = $"{(int)Math.Floor(p.Fraction * 100)}%";
        ProgressPercentText = $"{percent} do teste";
        RemainingSub = $"{percent} do teste completo";

        // Livre e conferido neste padrão
        FreeText = Units.FormatBytes(p.TestedBytes);
        CheckedValue = (p.TestedBytes * p.PatternFraction / Gb).ToString("0.0", PtBr);
        CheckedSub = $"de {FreeText} livres";
        PatternProgress = p.PatternFraction;

        // Passada e padrão, com os tracinhos
        PassValue = p.Pass.ToString(PtBr);
        PassUnit = $"de {p.TotalPasses}";
        for (var i = 0; i < PassSteps.Count; i++)
        {
            PassSteps[i].IsDone = i < p.Pass - 1;
            PassSteps[i].IsCurrent = i == p.Pass - 1;
        }
        PatternValue = pattern.ToString(PtBr);
        PatternSub = $"{name}: {MemoryCheck.PatternDescriptions[pattern - 1]}";
        for (var i = 0; i < PatternSteps.Count; i++)
        {
            PatternSteps[i].IsDone = i < pattern - 1 || (i == pattern - 1 && p.PatternFraction >= 1);
            PatternSteps[i].IsCurrent = i == pattern - 1 && p.PatternFraction < 1;
        }

        // Velocidade e tempo que falta (pela velocidade até aqui)
        var secs = p.Elapsed.TotalSeconds;
        var rate = secs >= 1 && p.CheckedBytes > 0 ? p.CheckedBytes / Gb / secs : (double?)null;
        RateValue = rate?.ToString(rate < 1 ? "0.00" : "0.0", PtBr);
        if (secs >= 5 && p.Fraction is >= 0.005 and < 1)
        {
            var left = TimeSpan.FromSeconds(secs * (1 - p.Fraction) / p.Fraction);
            var min = (int)Math.Ceiling(left.TotalMinutes);
            if (min < 60)
            {
                RemainingValue = min.ToString(PtBr);
                RemainingUnit = "min";
            }
            else
            {
                RemainingValue = $"{min / 60}:{min % 60:00}";
                RemainingUnit = "h";
            }
            RemainingText = min <= 1 ? "falta menos de 1 min" : $"faltam cerca de {(min < 60 ? $"{min} min" : $"{min / 60} h {min % 60:00} min")}";
        }
        else if (p.Fraction >= 1)
        {
            RemainingValue = "0";
            RemainingUnit = "min";
            RemainingText = "terminando";
        }

        // Grade: as células antes da de agora ficam feitas; a de agora mostra a barra e os erros dela.
        var index = (p.Pass - 1) * PatternCount + pattern - 1;
        var passes = Matrix[0].Cells.Count;
        for (var i = 0; i < index && i < passes * PatternCount; i++)
        {
            var c = Matrix[i % PatternCount].Cells[i / PatternCount];
            if (!c.IsDone)
                c.Done(0, FreeText);
        }
        if (p.Pass - 1 < passes)
        {
            var cell = Matrix[pattern - 1].Cells[p.Pass - 1];
            if (p.PatternFraction >= 1)
            {
                cell.Done(p.Errors - errorsBefore, FreeText);
                errorsBefore = p.Errors;
                runningCell = null;
            }
            else
            {
                cell.Run(p.PatternFraction, p.Errors - errorsBefore);
                runningCell = cell;
            }
        }

        if (p.Errors > 0)
        {
            ErrorsSub = "valores que voltaram diferentes do que foi gravado";
            Badge("Achou erro: a memória tem defeito ou está instável", Zone.Perigo);
        }
    }

    private void Badge(string text, Zone? zone)
    {
        ErrorsBadge = text;
        BadgeOk = zone == Zone.Ok;
        BadgeWarn = zone == Zone.Alerta;
        BadgeBad = zone == Zone.Perigo;
    }

    private void ShowResult(MemoryCheckResult r)
    {
        endErrors = r.Errors;
        var tested = Units.FormatBytes(r.TestedBytes);
        CheckErrorsText = r.Errors.ToString("N0", PtBr);
        HasErrors = r.Errors > 0;
        CheckProgress = r.Cancelled ? CheckProgress : 1;
        RemainingValue = r.Cancelled ? null : "0";
        RemainingUnit = "min";
        RemainingSub = r.Cancelled ? $"parou em {(int)Math.Floor(CheckProgress * 100)}% do teste" : "100% do teste completo";
        if (r.Errors > 0)
        {
            CheckVerdict = "Com erros";
            CheckZone = Zone.Perigo;
            var first = r.FirstErrors.FirstOrDefault();
            CheckResultText = $"{r.Errors:N0} erros em {tested}. A memória tem defeito ou está instável (tente sem XMP/overclock e um pente por vez)."
                + (first is null ? "" : $" Primeiro erro: padrão {first.Pattern}, posição {first.Offset:N0}.");
            ErrorsSub = "valores que voltaram diferentes do que foi gravado";
            Badge("Achou erro: a memória tem defeito ou está instável", Zone.Perigo);
        }
        else if (r.Cancelled)
        {
            CheckVerdict = "Interrompido";
            CheckZone = Zone.Alerta;
            CheckResultText = stopReason ?? "Teste de memória parado.";
            Badge("Parou antes do fim: sem erro até ali", Zone.Alerta);
        }
        else
        {
            CheckVerdict = "Aprovada";
            CheckZone = Zone.Ok;
            CheckResultText = $"Nenhum erro em {r.PassesDone} passada{(r.PassesDone > 1 ? "s" : "")} sobre {tested}.";
            Badge("Aprovada: memória boa para usar", Zone.Ok);
        }
        if (!r.Cancelled)
        {
            var record = new MemoryCheckRecord(Time.GetUtcNow(), r.PassesDone, r.Errors, r.TestedBytes, r.Duration);
            ShowLast(record);
            try { SaveLast?.Invoke(record); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private sealed class Progress(Action<MemoryCheckProgress> report) : IProgress<MemoryCheckProgress>
    {
        public void Report(MemoryCheckProgress value) => report(value);
    }
}
