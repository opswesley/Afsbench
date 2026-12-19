using System.Collections.ObjectModel;
using AfsBench.Core.Formatting;
using AfsBench.Core.Optimization;
using AfsBench.Windows.Optimization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed partial class TweakRow(ITweak tweak) : ObservableObject
{
    public ITweak Tweak { get; } = tweak;
    public string Name => Tweak.Name;
    public string Description => Tweak.Description;
    [ObservableProperty] public partial bool IsChecked { get; set; } = tweak.DefaultOn;
}

public sealed partial class AppRow(RunningApp app) : ObservableObject
{
    public RunningApp App { get; } = app;
    public string Title => App.Title;
    /// <summary>O que o programa é, sem a memória (o quadro mostra a memória à parte).</summary>
    public string What => App.Detail;
    public string Memory => Units.FormatBytes(App.MemoryBytes);
    public bool Suggested => App.Suggested;
    [ObservableProperty] public partial bool IsChecked { get; set; } = app.Suggested;
}

/// <summary>Programa que o modo jogo nunca fecha: o nome e o motivo curto no quadro, o motivo inteiro na dica.</summary>
public sealed class KeptRow(KeptApp app)
{
    public string Title => app.Title;
    public string Reason => app.Reason;
    /// <summary>O começo do motivo, até os dois pontos ("Sua live e o áudio dela").</summary>
    public string Short => app.Reason.IndexOf(':') is var i and > 0 ? app.Reason[..i] : app.Reason;
    public string Chip => $"{Title}: {Short}";
}

/// <summary>Programa da inicialização: o interruptor liga e desliga na hora (vale na próxima vez que o PC ligar).</summary>
public sealed partial class StartupRow : ObservableObject
{
    private readonly Func<StartupProgram, bool, string?> change;
    private bool loading = true;

    public StartupRow(StartupProgram program, Func<StartupProgram, bool, string?> change)
    {
        Program = program;
        this.change = change;
        Enabled = program.Enabled;
        loading = false;
    }

    public StartupProgram Program { get; }
    public string Name => Program.Name;
    public string Detail => string.Join(" · ", new[] { Program.Detail, Program.Source,
        Program.FileMissing ? "o programa não existe mais" : null, Program.Locked ? "do Windows, fica como está" : null }
        .Where(s => !string.IsNullOrEmpty(s)));
    public bool CanChange => !Program.Locked;

    [ObservableProperty] public partial bool Enabled { get; set; }

    partial void OnEnabledChanged(bool value)
    {
        if (loading)
            return;
        // Não deu (sem permissão, item travado): o interruptor volta para onde estava.
        if (change(Program, value) is not null)
        {
            loading = true;
            Enabled = !value;
            loading = false;
        }
    }
}

/// <summary>
/// Aba Otimização: escolhe os ajustes e os programas, liga o modo jogo e desliga voltando tudo ao normal.
/// A sessão faz o trabalho; aqui é só a tela. Fechar programas pode levar alguns segundos (espera cada um fechar).
/// </summary>
public sealed partial class OptimizationViewModel : ObservableObject
{
    private readonly OptimizationSession session;
    private readonly Action<string, OptimizationReport>? log;
    private readonly Func<(long FreedBytes, string? Error)>? purgeMemory;
    private readonly StartupPrograms? startup;

    public OptimizationViewModel(OptimizationSession session, string? startupMessage = null, Action<string, OptimizationReport>? log = null,
        Func<(long FreedBytes, string? Error)>? purgeMemory = null, StartupPrograms? startup = null)
    {
        this.session = session;
        this.log = log;
        this.purgeMemory = purgeMemory;
        this.startup = startup;
        RefreshStartup();
        Tweaks = [.. session.Tweaks.Select(t => new TweakRow(t))];
        IsOn = session.IsOn;
        Message = startupMessage;
        _ = RefreshAppsAsync();
    }

    public IReadOnlyList<TweakRow> Tweaks { get; }
    public ObservableCollection<AppRow> Apps { get; } = [];

    /// <summary>Abertos que não é recomendado fechar, com o motivo (para a lista não parecer incompleta).</summary>
    public ObservableCollection<KeptRow> Kept { get; } = [];

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(BigTitle))]
    [NotifyPropertyChangedFor(nameof(BigText))] public partial bool IsOn { get; private set; }
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }

    /// <summary>Título do quadro grande do modo jogo.</summary>
    public string BigTitle => IsOn ? "Modo jogo ligado" : "Modo jogo desligado";

    /// <summary>Frase do quadro grande: o que o modo faz, ou o que já fez quando está ligado (com a hora de ligar).</summary>
    public string BigText
    {
        get
        {
            if (!IsOn)
                return "Deixa o Windows mais leve para jogar e fazer live. Volta tudo ao que era quando você desliga ou fecha o AfsBench. " +
                       "Não mexe em antivírus, Windows Update nem em nada que peça reiniciar.";
            var journal = session.Current;
            var tail = "Tudo volta ao normal quando você desligar aqui ou fechar o AfsBench.";
            if (journal is null)
                return tail;
            var n = journal.Tweaks.Count;
            var c = journal.ClosedApps.Count;
            var since = journal.AppliedAt.ToLocalTime().ToString("HH:mm", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
            return $"Ligado às {since}: {n} {(n == 1 ? "ajuste aplicado" : "ajustes aplicados")} e {c} {(c == 1 ? "programa fechado" : "programas fechados")}. {tail}";
        }
    }

    /// <summary>O botão redondo do quadro grande: liga se está desligado, desliga se está ligado.</summary>
    [RelayCommand]
    private Task ToggleGameModeAsync() => IsOn ? TurnOffAsync() : TurnOnAsync();

    [RelayCommand]
    private async Task RefreshAppsAsync()
    {
        // Ligando ou desligando o modo jogo: "Atualizar" espera (senão o fim dele liberava os outros botões no meio).
        if (IsBusy)
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var (list, kept) = await Task.Run(() => (session.Apps.List(), session.Apps.ProtectedOpen()));
                Apps.Clear();
                foreach (var a in list)
                    Apps.Add(new AppRow(a));
                Kept.Clear();
                foreach (var k in kept)
                    Kept.Add(new KeptRow(k));
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                Message = "Não foi possível listar os programas abertos: " + ex.Message;
            }
        }, m => Message = m, "listar os programas abertos", b => IsBusy = b);
    }

    [RelayCommand]
    private async Task TurnOnAsync()
    {
        if (IsOn || IsBusy)
            return;
        Message = "Ligando o modo jogo...";
        var tweaks = Tweaks.Where(t => t.IsChecked).Select(t => t.Tweak.Id).ToList();
        var apps = Apps.Where(a => a.IsChecked).Select(a => a.App).ToList();
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var report = await Task.Run(() => session.Apply(tweaks, apps));
                log?.Invoke("Modo jogo ligado", report);
                Message = Text("Modo jogo ligado.", report) + " Rode um benchmark agora e compare com o de antes para ver se ajudou.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Message = "Não foi possível ligar o modo jogo: " + ex.Message;
            }
            finally
            {
                IsOn = session.IsOn;
            }
        }, m => Message = m, "ligar o modo jogo", b => IsBusy = b);
        await RefreshAppsAsync();
    }

    [RelayCommand]
    private async Task TurnOffAsync()
    {
        if (!IsOn || IsBusy)
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var report = await Task.Run(session.Restore);
                log?.Invoke("Modo jogo desligado", report);
                Message = Text("Tudo voltou ao normal.", report);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Message = "Não foi possível desfazer agora: " + ex.Message + ". Tente de novo; o AfsBench também tenta ao fechar.";
            }
            finally
            {
                IsOn = session.IsOn;
            }
        }, m => Message = m, "desligar o modo jogo", b => IsBusy = b);
        await RefreshAppsAsync();
    }

    public bool CanPurgeMemory => purgeMemory is not null;
    public bool HasStartup => startup is not null;
    public ObservableCollection<StartupRow> Startup { get; } = [];

    /// <summary>"4 de 6 abrem sozinhos", para o alto do quadro.</summary>
    public string StartupSummary
    {
        get
        {
            var on = Startup.Count(r => r.Enabled);
            return $"{on} de {Startup.Count} {(on == 1 ? "abre sozinho" : "abrem sozinhos")}";
        }
    }

    [RelayCommand]
    private void RefreshStartup()
    {
        if (startup is null)
            return;
        Startup.Clear();
        try
        {
            foreach (var p in startup.List())
            {
                var row = new StartupRow(p, ChangeStartup);
                row.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(StartupRow.Enabled))
                        OnPropertyChanged(nameof(StartupSummary));
                };
                Startup.Add(row);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            Message = "Não foi possível ler os programas da inicialização: " + ex.Message;
        }
        OnPropertyChanged(nameof(StartupSummary));
    }

    private string? ChangeStartup(StartupProgram p, bool enabled)
    {
        try
        {
            startup!.SetEnabled(p, enabled);
            Message = enabled
                ? $"{p.Name} volta a abrir com o Windows (a partir da próxima vez que o PC ligar)."
                : $"{p.Name} não abre mais com o Windows (a partir da próxima vez que o PC ligar). Para voltar, é só religar aqui.";
            return null;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or InvalidOperationException or System.Security.SecurityException)
        {
            Message = $"Não deu para mudar {p.Name}: {ex.Message}";
            return ex.Message;
        }
    }

    // ---- Análise da IA da memória (só com a IA ligada nos Ajustes) ----

    /// <summary>A IA (opcional). Montado no App; null = sem IA.</summary>
    public AfsBench.Core.Ai.AiService? Ai { get; init; }

    /// <summary>Quais programas mais usam a memória agora (montado no App).</summary>
    public Func<IReadOnlyList<AfsBench.Core.Games.ProcessMemory>>? ReadMemoryHogs { get; init; }

    /// <summary>Programas que o usuário marcou como "deixar aberto" no Modo RAM.</summary>
    public Func<IReadOnlyList<string>>? KeepOpenPrograms { get; init; }

    public bool AiVisible => Ai?.Enabled == true && ReadMemoryHogs is not null;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasAiMemory))] public partial string? AiMemory { get; private set; }
    [ObservableProperty] public partial bool AiMemoryBusy { get; private set; }
    public bool HasAiMemory => AiMemory is not null;

    /// <summary>A IA olha o que está ocupando a RAM e diz o que vale fechar (sem fechar nada).</summary>
    [RelayCommand]
    private async Task AnalyzeMemoryWithAiAsync()
    {
        if (Ai is not { Enabled: true } ai || ReadMemoryHogs is null || AiMemoryBusy)
            return;
        AiMemoryBusy = true;
        AiMemory = "A IA está analisando a memória... pode levar alguns segundos.";
        try
        {
            var hogs = await Task.Run(ReadMemoryHogs);
            var keep = KeepOpenPrograms?.Invoke() ?? [];
            var reply = await ai.AdviseMemoryAsync(AfsBench.Core.Ai.AiMemoryAdvice.PromptForNow(hogs, keep, HasMemoryBar ? MemInUsePct : null, HasMemoryBar ? MemStandbyText : null));
            AiMemory = reply.Ok ? reply.Text + "\n\nAnálise de IA: ela só recomenda e não fecha nada. Pode errar: confira antes de fechar." : reply.Error;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            AiMemory = "Não consegui ler os programas abertos agora.";
        }
        finally
        {
            AiMemoryBusy = false;
        }
    }

    [RelayCommand]
    private async Task PurgeMemoryAsync()
    {
        if (purgeMemory is null || IsBusy)
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            var (freed, error, before, after) = await Task.Run(() =>
            {
                var b = StandbyBytes?.Invoke();
                var (f, e) = purgeMemory();
                return (f, e, b, StandbyBytes?.Invoke());
            });
            PurgeText = PurgeSummary(freed, error, before, after);
        }, m => PurgeText = m, "liberar a memória", b => IsBusy = b);
        RefreshMemory();
        // Com a IA ligada, depois de liberar ela olha o que ainda pesa na memória (sem IA, nada disto roda).
        if (AiVisible)
            _ = AnalyzeMemoryWithAiAsync();
    }

    // ---- Barra da memória: em uso, em espera e livre (só leitura) ----

    /// <summary>Memória física de agora: total e disponível (a em espera já conta como disponível). Só leitura.</summary>
    public Func<(long TotalBytes, long AvailableBytes)?>? MemoryUsage { get; init; }

    [ObservableProperty] public partial bool HasMemoryBar { get; private set; }
    /// <summary>De 0 a 100: onde termina a parte em uso.</summary>
    [ObservableProperty] public partial double MemInUsePct { get; private set; }
    /// <summary>De 0 a 100: onde termina a parte em espera (em uso mais em espera).</summary>
    [ObservableProperty] public partial double MemStandbyEndPct { get; private set; }
    [ObservableProperty] public partial string MemInUseText { get; private set; } = "";
    [ObservableProperty] public partial string MemStandbyText { get; private set; } = "";
    [ObservableProperty] public partial string MemFreeText { get; private set; } = "";

    /// <summary>Lê de novo a memória; a tela chama ao abrir e de tempos em tempos, e o botão Liberar chama ao terminar.</summary>
    public void RefreshMemory()
    {
        if (MemoryUsage?.Invoke() is not { } m || m.TotalBytes <= 0)
        {
            HasMemoryBar = false;
            return;
        }
        var raw = StandbyBytes?.Invoke();
        var standby = Math.Clamp(raw ?? 0, 0, m.AvailableBytes);
        var inUse = Math.Max(0, m.TotalBytes - m.AvailableBytes);
        var free = Math.Max(0, m.AvailableBytes - standby);
        MemInUsePct = 100.0 * inUse / m.TotalBytes;
        MemStandbyEndPct = 100.0 * (inUse + standby) / m.TotalBytes;
        MemInUseText = $"{Units.FormatBytes(inUse)} em uso";
        MemStandbyText = raw is null ? "espera sem leitura" : $"{Units.FormatBytes(standby)} em espera";
        MemFreeText = $"{Units.FormatBytes(free)} livres";
        HasMemoryBar = true;
    }

    // ---- HAGS (agendamento de GPU por hardware): fora do modo jogo, porque só vale depois de reiniciar ----
    private AfsBench.Windows.Optimization.HagsSetting? hags;

    /// <summary>Montado no App; null esconde o cartão.</summary>
    public AfsBench.Windows.Optimization.HagsSetting? Hags
    {
        get => hags;
        init
        {
            hags = value;
            RefreshHags();
        }
    }

    public bool HasHags => hags is not null;
    [ObservableProperty] public partial string HagsState { get; private set; } = "";
    /// <summary>Ligado no registro agora (a etiqueta fica verde).</summary>
    [ObservableProperty] public partial bool HagsIsOn { get; private set; }
    [ObservableProperty] public partial bool HagsCanRestore { get; private set; }
    [ObservableProperty] public partial string? HagsMessage { get; private set; }

    private void RefreshHags()
    {
        if (hags is null)
            return;
        try
        {
            var state = hags.State;
            HagsIsOn = state == true;
            HagsState = state switch { true => "Ligado no registro", false => "Desligado no registro", null => "Padrão do Windows (o registro não define)" };
            HagsCanRestore = hags.HasBackup;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            HagsState = "Não deu para ler: " + ex.Message;
        }
    }

    [RelayCommand]
    private void HagsOn() => ChangeHags(() => hags!.Set(true), "HAGS ligado. Reinicie o PC para valer.");

    [RelayCommand]
    private void HagsOff() => ChangeHags(() => hags!.Set(false), "HAGS desligado. Reinicie o PC para valer.");

    [RelayCommand]
    private void HagsRestore() => ChangeHags(() => hags!.RestoreOriginal(), "HAGS voltou a ser como era antes. Reinicie o PC para valer.");

    private void ChangeHags(Action change, string done)
    {
        if (hags is null)
            return;
        try
        {
            change();
            HagsMessage = done;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            HagsMessage = "Não deu para mudar: " + ex.Message;
        }
        RefreshHags();
    }

    /// <summary>Quanto está na memória em espera agora (para mostrar antes e depois de liberar).</summary>
    public Func<long?>? StandbyBytes { get; init; }

    [ObservableProperty] public partial string? PurgeText { get; private set; }

    public static string PurgeSummary(long freed, string? error, long? before, long? after)
    {
        if (error is not null)
            return "Não deu para liberar a memória: " + error + ".";
        if (before is { } b && b < (512L << 20))
            return $"Quase não havia memória em espera ({Units.FormatBytes(b)}), então não tinha o que liberar. Isso é normal com pouca coisa aberta. " +
                   "Liberar ajuda quando o \"Em cache\" do Gerenciador de Tarefas está alto (vários GB) e o jogo começa a engasgar.";
        var stand = before is { } x && after is { } y ? $"Em espera: {Units.FormatBytes(x)} antes, {Units.FormatBytes(y)} agora. " : "";
        return $"{stand}Ficou {Units.FormatBytes(freed)} a mais livre. O Windows volta a usar aos poucos, isso é normal.";
    }

    private static string Text(string title, OptimizationReport r)
    {
        var parts = new List<string> { title };
        if (r.Done.Count > 0)
            parts.Add(string.Join(". ", r.Done) + ".");
        if (r.Warnings.Count > 0)
            parts.Add("Atenção: " + string.Join(" ", r.Warnings));
        return string.Join(" ", parts);
    }
}
