using System.Collections.ObjectModel;
using AfsBench.Core.Formatting;
using AfsBench.Core.Optimization;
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
    public string Detail => $"{App.Detail} · {Units.FormatBytes(App.MemoryBytes)} de RAM";
    public bool Suggested => App.Suggested;
    [ObservableProperty] public partial bool IsChecked { get; set; } = app.Suggested;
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

    public OptimizationViewModel(OptimizationSession session, string? startupMessage = null, Action<string, OptimizationReport>? log = null,
        Func<(long FreedBytes, string? Error)>? purgeMemory = null)
    {
        this.session = session;
        this.log = log;
        this.purgeMemory = purgeMemory;
        Tweaks = [.. session.Tweaks.Select(t => new TweakRow(t))];
        IsOn = session.IsOn;
        Message = startupMessage;
        _ = RefreshAppsAsync();
    }

    public IReadOnlyList<TweakRow> Tweaks { get; }
    public ObservableCollection<AppRow> Apps { get; } = [];

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(StateText))] public partial bool IsOn { get; private set; }
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }

    public string StateText => IsOn
        ? "Modo jogo LIGADO. Tudo volta ao normal quando você desligar aqui ou fechar o AfsBench."
        : "Modo jogo desligado. O Windows está do jeito que você deixou.";

    [RelayCommand]
    private async Task RefreshAppsAsync()
    {
        IsBusy = true;
        try
        {
            var list = await Task.Run(session.Apps.List);
            Apps.Clear();
            foreach (var a in list)
                Apps.Add(new AppRow(a));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Message = "Não foi possível listar os programas abertos: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task TurnOnAsync()
    {
        if (IsOn || IsBusy)
            return;
        IsBusy = true;
        Message = "Ligando o modo jogo...";
        var tweaks = Tweaks.Where(t => t.IsChecked).Select(t => t.Tweak.Id).ToList();
        var apps = Apps.Where(a => a.IsChecked).Select(a => a.App).ToList();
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
            IsBusy = false;
        }
        await RefreshAppsAsync();
    }

    [RelayCommand]
    private async Task TurnOffAsync()
    {
        if (!IsOn || IsBusy)
            return;
        IsBusy = true;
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
            IsBusy = false;
        }
        await RefreshAppsAsync();
    }

    public bool CanPurgeMemory => purgeMemory is not null;

    [RelayCommand]
    private async Task PurgeMemoryAsync()
    {
        if (purgeMemory is null || IsBusy)
            return;
        IsBusy = true;
        try
        {
            var (freed, error) = await Task.Run(purgeMemory);
            Message = error is null
                ? $"Memória em espera liberada: {Units.FormatBytes(freed)} a mais livres agora. O Windows volta a usar aos poucos, isso é normal."
                : "Não deu para liberar a memória: " + error + ".";
        }
        finally
        {
            IsBusy = false;
        }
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
