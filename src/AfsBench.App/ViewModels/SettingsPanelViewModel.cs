using System.Collections.ObjectModel;
using AfsBench.App.Theme;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Intervalo de leitura dos sensores que dá para escolher.</summary>
public sealed record IntervalChoice(int Ms, string Label);

/// <summary>Componente protegido (teste de estresse bloqueado nele), com o nome para mostrar.</summary>
public sealed record ProtectedRow(string Id, string Name);

/// <summary>
/// Cartão de um ambiente no painel: nome, descrição e as cores da mini prévia (fundo com 3 blocos), no modo claro
/// ou escuro que está escolhido. Os pincéis são imutáveis: dá para criar fora da tela (nos testes).
/// </summary>
public sealed partial class AmbienteCard(string id, string name, string description) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public string Description { get; } = description;

    [ObservableProperty] public partial bool IsSelected { get; set; }
    [ObservableProperty] public partial bool IsInUse { get; set; }

    [ObservableProperty] public partial IBrush? Background { get; private set; }
    [ObservableProperty] public partial IBrush? Card { get; private set; }
    [ObservableProperty] public partial IBrush? Line { get; private set; }
    [ObservableProperty] public partial IBrush? Muted { get; private set; }
    [ObservableProperty] public partial IBrush? A { get; private set; }
    [ObservableProperty] public partial IBrush? B { get; private set; }
    [ObservableProperty] public partial IBrush? C { get; private set; }

    /// <summary>Pinta a prévia com as cores do modo claro ou escuro.</summary>
    public void Paint(bool light)
    {
        var p = Ambientes.Get(Id, light);
        static IBrush Solid(string hex) => new ImmutableSolidColorBrush(Ambientes.ParseHex(hex));
        // O Vidro tem fundo em degradê (o mesmo do modelo); os outros, a cor lisa do fundo.
        Background = p.Glass
            ? new ImmutableLinearGradientBrush(
                light
                    ? [new ImmutableGradientStop(0, Color.Parse("#efe7ff")), new ImmutableGradientStop(0.5, Color.Parse("#e6f0ff")), new ImmutableGradientStop(1, Color.Parse("#dcf6f3"))]
                    : [new ImmutableGradientStop(0, Color.Parse("#251552")), new ImmutableGradientStop(0.5, Color.Parse("#0d1b3a")), new ImmutableGradientStop(1, Color.Parse("#0b3340"))],
                startPoint: new RelativePoint(0, 0, RelativeUnit.Relative), endPoint: new RelativePoint(1, 1, RelativeUnit.Relative))
            : Solid(p.Bg);
        Card = Solid(p.Card);
        Line = Solid(p.Line);
        Muted = Solid(p.Muted);
        A = Solid(p.A);
        B = Solid(p.B);
        C = Solid(p.C);
    }
}

/// <summary>
/// Painel de Configurações (gaveta do pincel no dock). Escolher ambiente ou modo mostra a prévia na hora
/// (<c>preview</c>), sem salvar; Aplicar salva tudo de uma vez (<c>save</c>), Cancelar volta ao que estava. As outras
/// abas (Geral, Teclas e Avisos) também só valem no Aplicar.
/// </summary>
public sealed partial class SettingsPanelViewModel : ObservableObject
{
    private static readonly string[] Modes = ["escuro", "claro", "sistema"];
    private static readonly string[] Tabs = ["aparencia", "geral", "teclas", "avisos"];

    private static readonly Dictionary<string, string> Descriptions = new()
    {
        ["noite"] = "Azul-marinho profundo com brilho no canto e destaque ciano.",
        ["cobre"] = "Escuro quente, cara de bancada de oficina, destaque cobre.",
        ["vidro"] = "Degradê no fundo e cartões translúcidos.",
        ["papel"] = "Sóbrio, cartões com sombra leve, azul de destaque.",
        ["blocos"] = "Cada peça com a sua cor: processador, memória e placa de vídeo.",
    };

    private readonly AppSettings current;
    private readonly Action<string, string> preview;
    private readonly Action<AppSettings> save;

    public SettingsPanelViewModel(AppSettings current, Action<string, string> preview, Action<AppSettings> save)
    {
        this.current = current.Normalize();
        this.preview = preview;
        this.save = save;
        Ambiente = this.current.Ambiente;
        Mode = this.current.Theme;

        var intervals = new List<IntervalChoice>
        {
            new(250, "0,25 s"), new(500, "0,5 s"), new(1000, "1 s"),
        };
        // Um valor salvo que não está na lista entra nela, para a escolha não sumir.
        if (intervals.All(i => i.Ms != this.current.MonitoringIntervalMs))
            intervals.Add(new(this.current.MonitoringIntervalMs, $"{this.current.MonitoringIntervalMs / 1000.0:0.##} s"));
        Intervals = [.. intervals.OrderBy(i => i.Ms)];
        Interval = Intervals.First(i => i.Ms == this.current.MonitoringIntervalMs);
        DeviceToasts = this.current.DeviceToasts;
        // Antes de LightPreview existir (init roda depois do construtor): não dispara a prévia ao abrir.
        LightMode = this.current.LightMode;

        captureKey = this.current.CaptureKey;
        overlayKey = this.current.OverlayKey;
        resetStatsKey = this.current.ResetStatsKey;
        CaptureKeyName = KeyNames.Of(captureKey);
        OverlayKeyName = KeyNames.Of(overlayKey);
        ResetStatsKeyName = KeyNames.Of(resetStatsKey);

        protectedIds = [.. this.current.ProtectedComponentIds];
    }

    /// <summary>Fechou (aplicou ou cancelou). A gaveta some.</summary>
    public event Action? Closed;

    /// <summary>Já aplicou ou cancelou: fechar a gaveta depois disso não volta a prévia.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>Se o Windows está no modo claro, para a prévia dos cartões no modo "Igual ao Windows".</summary>
    public Func<bool> SystemIsLight { get; init; } = () => false;

    // ---- Abas ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAparencia), nameof(IsGeral), nameof(IsTeclas), nameof(IsAvisos))]
    public partial string Tab { get; set; } = "aparencia";

    public bool IsAparencia => Tab == "aparencia";
    public bool IsGeral => Tab == "geral";
    public bool IsTeclas => Tab == "teclas";
    public bool IsAvisos => Tab == "avisos";

    [RelayCommand]
    private void ShowTab(string tab)
    {
        if (Tabs.Contains(tab))
            Tab = tab;
    }

    // ---- Aparência ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDark), nameof(IsLight), nameof(IsSystem), nameof(IsPreview), nameof(Note))]
    public partial string Mode { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPreview), nameof(Note))]
    public partial string Ambiente { get; private set; }

    public bool IsDark => Mode == "escuro";
    public bool IsLight => Mode == "claro";
    public bool IsSystem => Mode == "sistema";

    /// <summary>Mudou ambiente ou modo e ainda não aplicou.</summary>
    public bool IsPreview => Ambiente != current.Ambiente || Mode != current.Theme;

    private string? error;

    // Some o aviso de erro assim que o usuário muda algo ou tenta de novo.
    private void ClearError()
    {
        if (error is null)
            return;
        error = null;
        OnPropertyChanged(nameof(Note));
    }

    /// <summary>Texto embaixo dos cartões: explica a prévia ou o erro ao salvar.</summary>
    public string Note => error
        ?? (IsPreview
            ? "Você está vendo uma prévia. Aplique para manter, ou cancele para voltar ao anterior."
            : "Clique num ambiente para ver como fica.");

    /// <summary>Os 5 ambientes, com a mini prévia no modo escolhido.</summary>
    public IReadOnlyList<AmbienteCard> Cards => field ??= BuildCards();

    private List<AmbienteCard> BuildCards()
    {
        var cards = Ambientes.All.Select(a => new AmbienteCard(a.Id, a.Name, Descriptions.GetValueOrDefault(a.Id, ""))
        {
            IsSelected = a.Id == Ambiente,
            IsInUse = a.Id == current.Ambiente,
        }).ToList();
        var light = ThemeManager.IsLight(Mode, SystemIsLight());
        foreach (var c in cards)
            c.Paint(light);
        return cards;
    }

    /// <summary>Escolhe o ambiente e mostra a prévia (não salva). Ambiente desconhecido é ignorado.</summary>
    [RelayCommand]
    public void Choose(string ambiente)
    {
        if (!AppSettings.Ambientes.Contains(ambiente))
            return;
        ClearError();
        Ambiente = ambiente;
        foreach (var c in Cards)
            c.IsSelected = c.Id == ambiente;
        preview(Ambiente, Mode);
    }

    /// <summary>Escolhe o modo (escuro, claro ou igual ao Windows) e mostra a prévia. Modo desconhecido é ignorado.</summary>
    [RelayCommand]
    public void SetMode(string mode)
    {
        if (!Modes.Contains(mode))
            return;
        ClearError();
        Mode = mode;
        var light = ThemeManager.IsLight(Mode, SystemIsLight());
        foreach (var c in Cards)
            c.Paint(light);
        preview(Ambiente, Mode);
    }

    // ---- Geral ----

    public IReadOnlyList<IntervalChoice> Intervals { get; }
    [ObservableProperty] public partial IntervalChoice Interval { get; set; }
    [ObservableProperty] public partial bool DeviceToasts { get; set; }

    /// <summary>Modo leve (PC fraco). Ligar ou desligar vale na hora (<see cref="LightPreview"/>); Aplicar salva, Cancelar volta.</summary>
    [ObservableProperty] public partial bool LightMode { get; set; }

    /// <summary>Liga ou desliga o modo leve na tela, sem salvar.</summary>
    public Action<bool>? LightPreview { get; init; }

    partial void OnLightModeChanged(bool value) => LightPreview?.Invoke(value);

    // ---- Teclas (gravar benchmark e overlay) ----

    private enum KeyTarget { Capture, Overlay, ResetStats }
    private KeyTarget? waitingKey;
    private int captureKey, overlayKey, resetStatsKey;
    // Hora (em ms) em que um Esc da escuta do teclado cancelou a espera: o mesmo Esc não fecha a gaveta.
    private long escapeAt = long.MinValue;
    private const long EscapeWindowMs = 300; // curto: um segundo Esc rápido não pode ser engolido

    [ObservableProperty] public partial string CaptureKeyName { get; private set; }
    [ObservableProperty] public partial string OverlayKeyName { get; private set; }
    [ObservableProperty] public partial string ResetStatsKeyName { get; private set; }
    /// <summary>"Aperte a nova tecla..." enquanto espera a escolha; null no resto do tempo.</summary>
    [ObservableProperty] public partial string? KeyPrompt { get; private set; }

    public bool IsWaitingKey => waitingKey is not null;

    [RelayCommand]
    private void ChangeCaptureKey() => WaitForKey(KeyTarget.Capture);

    [RelayCommand]
    private void ChangeOverlayKey() => WaitForKey(KeyTarget.Overlay);

    [RelayCommand]
    private void ChangeResetStatsKey() => WaitForKey(KeyTarget.ResetStats);

    private void WaitForKey(KeyTarget target)
    {
        waitingKey = target;
        escapeAt = long.MinValue;
        OnPropertyChanged(nameof(IsWaitingKey));
        KeyPrompt = target switch
        {
            KeyTarget.Capture => "Aperte a nova tecla de gravar (Esc cancela)",
            KeyTarget.Overlay => "Aperte a nova tecla do overlay (Esc cancela)",
            _ => "Aperte a nova tecla de zerar mínima, média e máxima (Esc cancela)",
        };
    }

    private void StopWaiting()
    {
        waitingKey = null;
        KeyPrompt = null;
        OnPropertyChanged(nameof(IsWaitingKey));
    }

    /// <summary>
    /// Tecla vinda da escuta do teclado (thread da interface). Esperando a escolha: vira a nova tecla e devolve true
    /// (a tecla não vai para a tela de jogos). Sem esperar, devolve false.
    /// </summary>
    public bool OnKey(int vk)
    {
        if (waitingKey is not { } target)
            return false;
        if (vk == KeyNames.Escape)
        {
            StopWaiting();
            escapeAt = Environment.TickCount64;
            return true;
        }
        if (!KeyNames.CanBeShortcut(vk))
            return true;
        var inUse = (target != KeyTarget.Capture && vk == captureKey) || (target != KeyTarget.Overlay && vk == overlayKey)
            || (target != KeyTarget.ResetStats && vk == resetStatsKey);
        if (inUse)
        {
            KeyPrompt = $"{KeyNames.Of(vk)} já está em uso. Aperte outra tecla (Esc cancela)";
            return true;
        }
        switch (target)
        {
            case KeyTarget.Capture:
                captureKey = vk;
                CaptureKeyName = KeyNames.Of(vk);
                break;
            case KeyTarget.Overlay:
                overlayKey = vk;
                OverlayKeyName = KeyNames.Of(vk);
                break;
            default:
                resetStatsKey = vk;
                ResetStatsKeyName = KeyNames.Of(vk);
                break;
        }
        StopWaiting();
        return true;
    }

    /// <summary>
    /// Esc apertado na janela. Se está esperando tecla (ou o mesmo Esc acabou de cancelar a espera pela escuta do
    /// teclado), cancela a espera e devolve true: a gaveta não fecha.
    /// </summary>
    public bool TakeEscape()
    {
        if (IsWaitingKey)
        {
            StopWaiting();
            return true;
        }
        if (escapeAt != long.MinValue && Environment.TickCount64 - escapeAt < EscapeWindowMs)
        {
            escapeAt = long.MinValue;
            return true;
        }
        return false;
    }

    // ---- Avisos (componentes protegidos) ----

    private List<string> protectedIds;

    /// <summary>Nome do componente pelo id (a placa de vídeo do inventário, por exemplo). Sem nome, mostra o id.</summary>
    public Func<string, string?>? ComponentName
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged(nameof(Protected));
        }
    }

    public IReadOnlyList<ProtectedRow> Protected =>
        [.. protectedIds.Select(id => new ProtectedRow(id, ComponentName?.Invoke(id) ?? id))];

    public bool HasProtected => protectedIds.Count > 0;

    [RelayCommand]
    private void RemoveProtected(ProtectedRow? row)
    {
        if (row is null || !protectedIds.Remove(row.Id))
            return;
        OnPropertyChanged(nameof(Protected));
        OnPropertyChanged(nameof(HasProtected));
    }

    // ---- Aplicar e Cancelar ----

    [RelayCommand]
    private void Apply()
    {
        ClearError();
        StopWaiting();
        try
        {
            save(current with
            {
                Ambiente = Ambiente,
                Theme = Mode,
                MonitoringIntervalMs = Interval.Ms,
                DeviceToasts = DeviceToasts,
                LightMode = LightMode,
                CaptureKey = captureKey,
                OverlayKey = overlayKey,
                ResetStatsKey = resetStatsKey,
                ProtectedComponentIds = [.. protectedIds],
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = "Não foi possível salvar agora. Tente de novo.";
            OnPropertyChanged(nameof(Note));
            return;
        }
        Finish();
    }

    [RelayCommand]
    private void Cancel()
    {
        if (IsFinished)
            return;
        StopWaiting();
        preview(current.Ambiente, current.Theme);
        LightPreview?.Invoke(current.LightMode);
        Finish();
    }

    private void Finish()
    {
        IsFinished = true;
        Closed?.Invoke();
    }
}
