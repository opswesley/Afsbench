using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.RamMode;
using AfsBench.Core.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Jogos > Modo RAM: liga e desliga o modo exclusivo (fecha tudo que dá, para o Explorer e serviços pesados) e mostra a
/// prévia do que ele faria. A sessão faz o trabalho (em segundo plano, nada de bloquear a tela); aqui é só a tela.
/// Separado do modo jogo: outra sessão, outro registro, nenhum estado em comum.
/// </summary>
public sealed partial class RamModeViewModel : ObservableObject
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private readonly RamModeSession session;
    private readonly SettingsStore settings;
    private readonly IRamMemory memory;
    private readonly Action<Action> post;
    private readonly Action<string, RamModeReport>? log;

    public RamModeViewModel(RamModeSession session, SettingsStore settings, IRamMemory memory, Action<Action> post,
        string? startupMessage = null, Action<string, RamModeReport>? log = null)
    {
        this.session = session;
        this.settings = settings;
        this.memory = memory;
        this.post = post;
        this.log = log;
        var s = settings.Load().RamMode;
        foreach (var e in s.Exceptions)
            Exceptions.Add(e);
        IsOn = session.IsOn;
        Message = startupMessage;
        session.Changed += () => post(RefreshStatus);
        RefreshStatus();
    }

    public ObservableCollection<string> Exceptions { get; } = [];

    // ---- Análise da IA da prévia (só com a IA ligada nos Ajustes; sem ela nada disto roda nem aparece) ----

    /// <summary>A IA (opcional). Montado no App; null = sem IA.</summary>
    public AfsBench.Core.Ai.AiService? Ai { get; init; }

    public bool AiVisible => Ai?.Enabled == true;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasAiAdvice))] public partial string? AiAdvice { get; private set; }
    [ObservableProperty] public partial bool AiAdviceBusy { get; private set; }
    public bool HasAiAdvice => AiAdvice is not null;

    /// <summary>Programas que a IA recomenda deixar abertos (só os que estão na lista do Modo RAM). Nada muda até a pessoa clicar.</summary>
    public ObservableCollection<string> AiKeep { get; } = [];
    public bool HasAiKeep => AiKeep.Count > 0;
    public string AiKeepText => "Deixar abertos os que a IA sugeriu: " + string.Join(", ", AiKeep);

    private void SetAiKeep(IEnumerable<string> names)
    {
        AiKeep.Clear();
        foreach (var n in names.Where(n => !Exceptions.Any(e => e.Equals(n, StringComparison.OrdinalIgnoreCase))))
            AiKeep.Add(n);
        OnPropertyChanged(nameof(HasAiKeep));
        OnPropertyChanged(nameof(AiKeepText));
    }

    /// <summary>Põe os programas sugeridos pela IA em "Deixar aberto" e atualiza a prévia (o "Vai fechar" encolhe). Só roda quando a pessoa clica.</summary>
    [RelayCommand]
    private async Task ApplyAiKeepAsync()
    {
        if (AiKeep.Count == 0)
            return;
        var names = AiKeep.ToList();
        foreach (var n in names.Where(n => !Exceptions.Any(e => e.Equals(n, StringComparison.OrdinalIgnoreCase))))
            Exceptions.Add(n);
        if (!SaveExceptions())
            return; // o erro já está na tela
        SetAiKeep([]);
        var updated = false;
        await ScreenOperation.RunAsync(async () =>
        {
            var plan = await Task.Run(session.Preview);
            RefreshStatus();
            ApplyPlan(plan);
            updated = true;
        }, ShowError, "atualizar a prévia", busy => PreviewBusy = busy);
        if (updated)
            AiAdvice = (AiAdvice is null ? "" : AiAdvice + "\n\n") + $"Pronto: {string.Join(", ", names)} {(names.Count == 1 ? "fica" : "ficam")} aberto(s). A prévia foi atualizada.";
    }

    private RamPlan? lastPlan;

    /// <summary>A IA revisa o que o Modo RAM vai fechar: o que é seguro, o que pode fazer falta, o que pôr em "Deixar aberto".</summary>
    [RelayCommand]
    private async Task AnalyzeWithAiAsync()
    {
        if (Ai is not { Enabled: true } ai || lastPlan is not { } plan || AiAdviceBusy)
            return;
        AiAdviceBusy = true;
        AiAdvice = "A IA está analisando a prévia... pode levar alguns segundos.";
        try
        {
            SetAiKeep([]);
            var reply = await ai.AdviseMemoryAsync(AfsBench.Core.Ai.AiMemoryAdvice.PromptForPlan(plan, [.. Exceptions], null));
            if (!ai.Enabled)
                AiAdvice = null; // desligada enquanto pensava
            else if (reply.Ok)
            {
                var (text, keep) = AfsBench.Core.Ai.AiMemoryAdvice.ParseKeep(reply.Text, plan.Close.Select(c => c.Name));
                SetAiKeep(keep);
                AiAdvice = text + "\n\n" + "Análise de IA: ela só recomenda. Quem fecha é o Modo RAM, pelas regras dele, e só quando você liga. Pode errar: confira antes.";
            }
            else
                AiAdvice = reply.Error;
        }
        catch (Exception)
        {
            AiAdvice = "Não consegui analisar a prévia agora. Tente de novo.";
        }
        finally
        {
            AiAdviceBusy = false;
        }
    }

    /// <summary>Programas que a prévia fecharia: de onde se escolhe o que deixar aberto.</summary>
    public ObservableCollection<string> RunningNames { get; } = [];

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ToggleText), nameof(Title), nameof(Subtitle))]
    public partial bool IsOn { get; private set; }

    [ObservableProperty] public partial bool IsBusy { get; private set; }

    /// <summary>O que o modo está fazendo agora (aparece com a barra de carregando ao ligar ou desligar).</summary>
    [ObservableProperty] public partial string? ProgressText { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }
    [ObservableProperty] public partial string? Warnings { get; private set; }

    /// <summary>Serviços que o AfsBench não conseguiu religar ao desligar: só voltam reiniciando o PC (aparece em vermelho).</summary>
    [ObservableProperty] public partial string? RebootWarning { get; private set; }

    /// <summary>A prévia item por item: o que fecha (com a memória de cada um), o que para e o que fica.</summary>
    public ObservableCollection<RamDetailRow> CloseRows { get; } = [];
    public ObservableCollection<RamDetailRow> StopRows { get; } = [];
    public ObservableCollection<RamDetailRow> KeepRows { get; } = [];
    [ObservableProperty] public partial string FreeNowText { get; private set; } = "-";
    [ObservableProperty] public partial string ReleasedText { get; private set; } = "-";
    [ObservableProperty] public partial string ClosedText { get; private set; } = "-";
    [ObservableProperty] public partial string ServicesText { get; private set; } = "-";
    [ObservableProperty] public partial string CleanupsText { get; private set; } = "-";
    [ObservableProperty] public partial string CloseLine { get; private set; } = "Toque em Atualizar prévia para ver o que seria fechado.";
    [ObservableProperty] public partial string StopLine { get; private set; } = "";
    [ObservableProperty] public partial string KeepLine { get; private set; } = "";
    [ObservableProperty] public partial bool PreviewBusy { get; private set; }
    [ObservableProperty] public partial string? NewException { get; set; }
    [ObservableProperty] public partial string? SelectedRunning { get; set; }

    public string ToggleText => IsOn ? "Desligar Modo RAM" : "Ligar Modo RAM";
    public string Title => IsOn ? "Modo RAM ligado" : "Modo RAM desligado";

    public string Subtitle => IsOn
        ? "Só o jogo e a sua live ficam abertos. Tudo volta ao normal quando você desligar aqui ou fechar o AfsBench."
        : "Fecha os programas, o Explorer e serviços pesados do Windows para o PC rodar só o jogo. Volta tudo ao desligar.";

    private bool SaveSettings(Func<RamModeSettings, RamModeSettings> change)
    {
        try
        {
            var all = settings.Load();
            settings.Save(all with { RamMode = change(all.RamMode).Normalize() });
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = $"Não deu para salvar a escolha: {ex.Message}";
            return false;
        }
    }

    /// <summary>Relê a memória e os números do modo (chamada ao abrir a aba e a cada ciclo do modo ligado).</summary>
    public void RefreshStatus()
    {
        IsOn = session.IsOn;
        OnPropertyChanged(nameof(AiVisible));
        if (!AiVisible)
        {
            AiAdvice = null;
            SetAiKeep([]);
        }
        var usage = memory.Usage();
        FreeNowText = usage is { } u ? Gb(u.Available) : "-";
        if (!IsOn)
        {
            ReleasedText = ClosedText = ServicesText = CleanupsText = "-";
            return;
        }
        var st = session.Stats;
        ReleasedText = usage is { } now && st.BaselineAvailableBytes > 0 ? Gb(Math.Max(0, now.Available - st.BaselineAvailableBytes)) : "-";
        ClosedText = st.ClosedApps.ToString(Br);
        ServicesText = st.StoppedServices.ToString(Br);
        CleanupsText = st.Cleanups == 0 ? "0" : $"{st.Cleanups} ({Gb(st.CleanedBytes)})";
    }

    private static string Gb(long bytes) => (bytes / 1024.0 / 1024 / 1024).ToString("0.0", Br) + " GB";

    [RelayCommand]
    private Task ToggleAsync() => ScreenOperation.RunAsync(async () =>
    {
        var wasOn = session.IsOn;
        ProgressText = wasOn ? "Desligando o Modo RAM..." : "Ligando o Modo RAM...";
        session.Progress = text => post(() => ProgressText = text); // o mesmo caminho que as outras telas usam para chegar na thread da tela
        RamModeReport report;
        try { report = await Task.Run(() => wasOn ? session.TurnOff() : session.TurnOn()); }
        finally
        {
            session.Progress = null;
            ProgressText = null;
        }
        log?.Invoke(wasOn ? "Modo RAM desligado" : "Modo RAM ligado", report);
        Show(report, wasOn ? "Modo RAM desligado. " : "Modo RAM ligado. ");
        RefreshStatus();
        if (!wasOn)
            await RefreshPreviewCoreAsync();
    }, ShowError, "mudar o Modo RAM", busy => IsBusy = busy);

    [RelayCommand]
    private Task RefreshPreviewAsync() => ScreenOperation.RunAsync(RefreshPreviewCoreAsync, ShowError, "montar a prévia", busy => PreviewBusy = busy);

    private async Task RefreshPreviewCoreAsync()
    {
        var plan = await Task.Run(session.Preview);
        RefreshStatus();
        ApplyPlan(plan);
        // Com a IA ligada, cada "Atualizar prévia" já vem com a análise dela (sem IA, nada disto roda).
        if (AiVisible)
            _ = AnalyzeWithAiAsync();
    }

    internal void ApplyPlan(RamPlan plan)
    {
        lastPlan = plan;
        OnPropertyChanged(nameof(AiVisible));
        if (!AiVisible)
            AiAdvice = null;
        var close = plan.Close.Select(c => c.Name).ToList();
        CloseLine = close.Count == 0 ? "Vai fechar: nada (já está tudo limpo)."
            : $"Vai fechar: {Compact(close, 14)} ({close.Count} {(close.Count == 1 ? "programa" : "programas")}, uns {Gb(plan.CloseBytes)} de RAM) e o Explorer (barra de tarefas e área de trabalho).";
        var stop = plan.Stop.Select(s => s.Display).ToList();
        StopLine = stop.Count == 0 ? "Vai parar: nenhum serviço." : $"Vai parar: {Compact(stop, 14)}.";
        var keep = plan.Kept.Where(k => k.Kind != RamKeepKind.System).Select(k => k.Name).ToList();
        KeepLine = keep.Count == 0 ? "Fica aberto: só o Windows." : $"Fica aberto: {Compact(keep, 18)}, e o Windows.";
        previewNames = close;
        RebuildRunningNames();
        FillRows(plan);
    }

    private List<string> previewNames = [];

    private void FillRows(RamPlan plan)
    {
        CloseRows.Clear();
        foreach (var c in plan.Close)
            CloseRows.Add(new RamDetailRow(c.Name, $"{Mb(c.MemoryBytes)}" + (c.ProcessCount > 1 ? $" em {c.ProcessCount} processos" : "") + (c.HasWindow ? " · janela aberta (fecha como se você clicasse no X)" : " · em segundo plano")));
        StopRows.Clear();
        foreach (var s in plan.Stop)
            StopRows.Add(new RamDetailRow(s.Display, s.Reason + " Volta sozinho ao desligar o modo."));
        KeepRows.Clear();
        foreach (var k in plan.Kept.Where(k => k.Kind != RamKeepKind.System))
            KeepRows.Add(new RamDetailRow(k.Name, k.Reason));
        OnPropertyChanged(nameof(DetailTotalText));
    }

    private static string Mb(long bytes) => bytes >= 1L << 30 ? Gb(bytes) : (bytes / 1024.0 / 1024).ToString("0", Br) + " MB";

    /// <summary>"Vai liberar uns 2,4 GB: 9 programas e 6 serviços" (a conta do que a análise acha).</summary>
    public string DetailTotalText => CloseRows.Count == 0 && StopRows.Count == 0
        ? ""
        : $"A análise acha que dá para liberar uns {Gb(lastPlan?.CloseBytes ?? 0)}: {CloseRows.Count} {(CloseRows.Count == 1 ? "programa" : "programas")} e {StopRows.Count} {(StopRows.Count == 1 ? "serviço" : "serviços")}. Os programas fechados não reabrem sozinhos ao desligar; os serviços voltam.";

    /// <summary>A caixa "Escolher da prévia" só mostra o que ainda não está em "Deixar aberto" (e volta a mostrar se a pessoa tirar de lá).</summary>
    private void RebuildRunningNames()
    {
        var free = previewNames.Where(n => !Exceptions.Any(e => e.Equals(n, StringComparison.OrdinalIgnoreCase)))
            .Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        RunningNames.Clear();
        foreach (var name in free)
            RunningNames.Add(name);
    }

    /// <summary>"A, B, C e mais 5": a lista inteira não cabe na tela.</summary>
    internal static string Compact(IReadOnlyList<string> names, int max) =>
        names.Count <= max ? string.Join(", ", names) : string.Join(", ", names.Take(max)) + $" e mais {names.Count - max}";

    [RelayCommand]
    private void AddException()
    {
        var raw = !string.IsNullOrWhiteSpace(NewException) ? NewException : SelectedRunning;
        if (string.IsNullOrWhiteSpace(raw))
            return;
        var name = RamModeRules.Normalize(raw);
        NewException = null;
        SelectedRunning = null;
        if (name.Length == 0 || name.Length > 80 || Exceptions.Any(e => e.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return;
        Exceptions.Add(name);
        SaveExceptions();
        RebuildRunningNames();
    }

    [RelayCommand]
    private void RemoveException(string? name)
    {
        if (name is null || !Exceptions.Remove(name))
            return;
        SaveExceptions();
        RebuildRunningNames();
    }

    private bool SaveExceptions()
    {
        var list = Exceptions.ToList();
        return SaveSettings(s => s with { Exceptions = list });
    }

    [RelayCommand]
    private Task ReloadExplorerAsync() => ScreenOperation.RunAsync(async () =>
    {
        var report = await Task.Run(session.ReloadExplorer);
        log?.Invoke("Explorer recarregado", report);
        Show(report, "");
    }, ShowError, "recarregar o Explorer", busy => IsBusy = busy);

    /// <summary>Abre a pasta Documentos, mesmo com o Explorer fechado.</summary>
    [RelayCommand]
    private Task OpenDocumentsAsync() => ScreenOperation.RunAsync(async () =>
    {
        var report = await Task.Run(session.OpenDocuments);
        log?.Invoke("Documentos", report);
        Show(report, "");
    }, ShowError, "abrir a pasta Documentos", busy => IsBusy = busy);

    /// <summary>Abre o navegador padrão como usuário comum; com o modo ligado, ele não é fechado de novo.</summary>
    [RelayCommand]
    private Task OpenBrowserAsync() => ScreenOperation.RunAsync(async () =>
    {
        var report = await Task.Run(session.OpenBrowser);
        log?.Invoke("Navegador", report);
        Show(report, "");
    }, ShowError, "abrir o navegador", busy => IsBusy = busy);

    private void Show(RamModeReport report, string prefix)
    {
        Message = prefix + string.Join(". ", report.Done) + (report.Done.Count > 0 ? "." : "");
        Warnings = report.Warnings.Count == 0 ? null : string.Join(" ", report.Warnings);
        RebootWarning = report.NeedsReboot is { Count: > 0 } notBack
            ? "Atenção: estes serviços não voltaram sozinhos e só funcionam de novo depois de reiniciar o PC: " + string.Join(", ", notBack) + "."
            : null;
    }

    private void ShowError(string text)
    {
        Message = text;
        Warnings = null;
        RebootWarning = null;
    }
}

/// <summary>Uma linha da prévia item por item.</summary>
public sealed record RamDetailRow(string Name, string Detail);
