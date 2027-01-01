using System.Collections.ObjectModel;
using AfsBench.App.Theme;
using AfsBench.Core.Settings;
using AfsBench.Core.Updates;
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
/// Cartão de uma skin no painel: nome (no peso de título da skin), descrição e os valores da mini prévia (cantos, contorno, sombra),
/// tirados da própria skin; as cores da prévia seguem o ambiente em uso (recursos Afs.* na tela).
/// </summary>
public sealed partial class SkinCard(SkinSpec spec) : ObservableObject
{
    public string Id { get; } = spec.Id;
    public string Name { get; } = spec.Name;
    public string Description { get; } = spec.Description;
    public FontWeight TitleWeight { get; } = spec.TitleWeight;

    /// <summary>Cantos da mini prévia: os do cartão da skin em escala pequena.</summary>
    public CornerRadius PreviewRadius { get; } = new(Math.Round(spec.Card * 0.4, 1));
    public CornerRadius PreviewInnerRadius { get; } = new(Math.Round(spec.Control * 0.3, 1));
    /// <summary>Contorno da mini prévia (só nas skins com linha: Reto e Contorno).</summary>
    public Thickness PreviewBorder { get; } = new(spec.BorderIsLine ? Math.Max(1, spec.BorderWidth * 0.75) : 0);
    public bool PreviewFilled { get; } = spec.CardFilled;
    public BoxShadows PreviewShadow { get; } = spec.ShadowCard == Skins.None ? default : BoxShadows.Parse("0 3 8 0 #55000000");

    [ObservableProperty] public partial bool IsSelected { get; set; }
    [ObservableProperty] public partial bool IsInUse { get; set; }
}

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

/// <summary>Uma cor do ambiente Personalizado no painel: nome, texto "#rrggbb" que se edita e a amostra. Só vale quando o texto é uma cor.</summary>
public sealed partial class CustomColorRow : ObservableObject
{
    private readonly Action<string, string> changed;

    public CustomColorRow(string key, string label, string hex, Action<string, string> changed)
    {
        Key = key;
        Label = label;
        this.changed = changed;
        Set(hex);
    }

    /// <summary>Campo do <see cref="CustomTheme"/> que esta linha edita: Bg, Text, A, B ou C.</summary>
    public string Key { get; }
    public string Label { get; }

    [ObservableProperty] public partial string Hex { get; set; } = "";
    [ObservableProperty] public partial IBrush? Swatch { get; private set; }
    /// <summary>Falso enquanto o texto digitado ainda não é uma cor (a amostra fica com a última cor boa).</summary>
    [ObservableProperty] public partial bool IsValid { get; private set; } = true;

    partial void OnHexChanged(string value)
    {
        IsValid = CustomThemeMath.IsHex(value);
        if (!IsValid)
            return;
        var clean = CustomThemeMath.CleanHex(value, "#000000");
        Swatch = new ImmutableSolidColorBrush(Ambientes.ParseHex(clean));
        if (clean != value)
        {
            Hex = clean;
            return;
        }
        if (!quiet)
            changed(Key, clean);
    }

    /// <summary>Põe a cor sem avisar o painel (usado ao restaurar e ao trocar a base).</summary>
    public void Set(string hex)
    {
        quiet = true;
        try { Hex = hex; }
        finally { quiet = false; }
    }

    private bool quiet;

    /// <summary>A linha que recebe a cor ao clicar numa amostra pronta.</summary>
    [ObservableProperty] public partial bool IsTarget { get; set; }
}

/// <summary>Amostra de cor pronta para clicar na escolha das cores do Personalizado.</summary>
public sealed record CustomSwatch(string Hex, IBrush Brush);

/// <summary>
/// Painel de Configurações (gaveta do pincel no dock). Escolher ambiente ou modo mostra a prévia na hora
/// (<c>preview</c>), sem salvar; Aplicar salva tudo de uma vez (<c>save</c>), Cancelar volta ao que estava. As outras
/// abas (IA, Testes, Teclas e Geral) também só valem no Aplicar.
/// </summary>
public sealed partial class SettingsPanelViewModel : ObservableObject
{
    private static readonly string[] Modes = ["escuro", "claro", "sistema"];
    private static readonly string[] Tabs = ["aparencia", "ia", "testes", "teclas", "geral"];

    private static readonly Dictionary<string, string> Descriptions = new()
    {
        ["noite"] = "Azul-marinho profundo com brilho no canto e destaque ciano.",
        ["cobre"] = "Escuro quente, cara de bancada de oficina, destaque cobre.",
        ["vidro"] = "Degradê no fundo e cartões translúcidos.",
        ["papel"] = "Sóbrio, cartões com sombra leve, azul de destaque.",
        ["blocos"] = "Cada peça com a sua cor: processador, memória e placa de vídeo.",
        ["areia"] = "Areia e oliva com terracota: quente e seco.",
        ["floresta"] = "Verde musgo profundo com dourado de folha seca: calmo e natural.",
        ["rosaneon"] = "Magenta elétrico com ciano e amarelo sobre roxo escuro: festa de arcade.",
        ["oceano"] = "Azul-petróleo escuro com turquesa e um toque de coral.",
        ["vinhoeouro"] = "Bordô fechado com dourado quente: elegante e sofisticado.",
        ["pretopuro"] = "Preto de verdade para tela OLED, com verde-limão elétrico.",
        ["ultravioleta"] = "Índigo vibrante com verde ácido e rosa: luz negra.",
        ["personalizado"] = "As cores são suas: escolha o fundo, o texto e os destaques.",
    };

    private readonly AppSettings current;
    private readonly Action<string, string> preview;
    private string skin;
    private readonly Action<AppSettings> save;

    public SettingsPanelViewModel(AppSettings current, Action<string, string> preview, Action<AppSettings> save)
    {
        this.current = current.Normalize();
        this.preview = preview;
        this.save = save;
        Ambiente = this.current.Ambiente;
        Mode = this.current.Theme;
        skin = this.current.Skin;
        custom = this.current.CustomTheme;
        CustomRows =
        [
            new("Bg", "Fundo", custom.Bg, OnCustomEdited),
            new("Text", "Texto", custom.Text, OnCustomEdited),
            new("A", "Destaque principal", custom.A, OnCustomEdited),
            new("B", "Destaque 2", custom.B, OnCustomEdited),
            new("C", "Destaque 3", custom.C, OnCustomEdited),
        ];
        CustomRows[0].IsTarget = true;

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
        AutoUpdate = this.current.AutoUpdate;
        // Antes de LightPreview existir (init roda depois do construtor): não dispara a prévia ao abrir.
        LightMode = this.current.LightMode;
        ThermalProtection = this.current.ThermalProtection;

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
    [NotifyPropertyChangedFor(nameof(IsAparencia), nameof(IsIa), nameof(IsTestes), nameof(IsTeclas), nameof(IsGeral))]
    public partial string Tab { get; set; } = "aparencia";

    public bool IsAparencia => Tab == "aparencia";
    public bool IsIa => Tab == "ia";
    public bool IsTestes => Tab == "testes";
    public bool IsGeral => Tab == "geral";
    public bool IsTeclas => Tab == "teclas";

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
    [NotifyPropertyChangedFor(nameof(IsPreview), nameof(Note), nameof(IsCustom))]
    public partial string Ambiente { get; private set; }

    public bool IsDark => Mode == "escuro";
    public bool IsLight => Mode == "claro";
    public bool IsSystem => Mode == "sistema";

    /// <summary>Mudou ambiente ou modo e ainda não aplicou.</summary>
    public bool IsPreview => Ambiente != current.Ambiente || Mode != current.Theme || custom != current.CustomTheme || skin != current.Skin;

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

    // ---- Cores do ambiente Personalizado ----

    private CustomTheme custom;

    /// <summary>O ambiente escolhido é o Personalizado: mostra o cartão de cores.</summary>
    public bool IsCustom => Ambientes.IsCustom(Ambiente);

    /// <summary>Fundo, texto e os três destaques, com a amostra e o texto "#rrggbb" de cada um.</summary>
    public IReadOnlyList<CustomColorRow> CustomRows { get; }

    /// <summary>Amostras prontas para clicar (valem para qualquer uma das cinco cores).</summary>
    public IReadOnlyList<CustomSwatch> CustomSwatches { get; } =
    [
        .. new[] { "#10131a", "#000000", "#ffffff", "#eceef3", "#4da3ff", "#3ed6ff", "#5ee7a0", "#ffe45c", "#ff9a52", "#ff4fd8", "#8b5cff", "#ff5a5f" }
            .Select(h => new CustomSwatch(h, new ImmutableSolidColorBrush(Ambientes.ParseHex(h)))),
    ];

    /// <summary>Base clara (ligado) ou escura (desligado) do Personalizado. Trocar de base volta as cores para as padrão dela.</summary>
    public bool CustomLight
    {
        get => custom.Light;
        set
        {
            if (value == custom.Light)
                return;
            ApplyCustom(CustomTheme.DefaultFor(value), refreshRows: true);
            OnPropertyChanged();
        }
    }

    /// <summary>Escolhe qual das cinco cores recebe a próxima amostra pronta.</summary>
    [RelayCommand]
    private void TargetRow(CustomColorRow row)
    {
        foreach (var r in CustomRows)
            r.IsTarget = ReferenceEquals(r, row);
    }

    /// <summary>Clicou numa amostra pronta: vai para a cor marcada.</summary>
    [RelayCommand]
    private void PickSwatch(string hex)
    {
        var alvo = CustomRows.FirstOrDefault(r => r.IsTarget) ?? CustomRows[0];
        alvo.Hex = hex;
    }

    private void OnCustomEdited(string key, string hex)
    {
        var next = key switch
        {
            "Bg" => custom with { Bg = hex },
            "Text" => custom with { Text = hex },
            "A" => custom with { A = hex },
            "B" => custom with { B = hex },
            _ => custom with { C = hex },
        };
        ApplyCustom(next, refreshRows: false);
    }

    /// <summary>Restaurar cores: volta as cinco cores ao padrão da base atual.</summary>
    [RelayCommand]
    public void ResetCustom() => ApplyCustom(CustomTheme.DefaultFor(custom.Light), refreshRows: true);

    private void ApplyCustom(CustomTheme next, bool refreshRows)
    {
        ClearError();
        custom = next;
        Ambientes.Custom = next;
        if (refreshRows)
        {
            CustomRows[0].Set(next.Bg);
            CustomRows[1].Set(next.Text);
            CustomRows[2].Set(next.A);
            CustomRows[3].Set(next.B);
            CustomRows[4].Set(next.C);
        }
        foreach (var c in Cards.Where(c => Ambientes.IsCustom(c.Id)))
            c.Paint(next.Light);
        OnPropertyChanged(nameof(IsPreview));
        OnPropertyChanged(nameof(Note));
        if (IsCustom)
            preview(Ambiente, Mode);
    }

    // ---- Skins (forma do visual, independente da cor) ----

    /// <summary>Mostra a skin na hora (o app põe <see cref="SkinManager.Apply"/>); sem isso a escolha só vale no Aplicar.</summary>
    public Action<string> SkinPreview { get; init; } = _ => { };

    /// <summary>A skin escolhida (ainda não salva se for diferente da que estava em uso).</summary>
    public string Skin => skin;

    /// <summary>As skins disponíveis, com a escolhida marcada.</summary>
    public IReadOnlyList<SkinCard> SkinCards => field ??= [.. Skins.All.Select(s => new SkinCard(s)
    {
        IsSelected = s.Id == skin,
        IsInUse = s.Id == current.Skin,
    })];

    /// <summary>Escolhe a skin e mostra na hora (não salva). Skin desconhecida é ignorada.</summary>
    [RelayCommand]
    public void ChooseSkin(string id)
    {
        if (!AppSettings.Skins.Contains(id))
            return;
        ClearError();
        skin = id;
        foreach (var c in SkinCards)
            c.IsSelected = c.Id == id;
        OnPropertyChanged(nameof(Skin));
        OnPropertyChanged(nameof(IsPreview));
        OnPropertyChanged(nameof(Note));
        SkinPreview(id);
    }

    /// <summary>Os ambientes (cinco do modelo, sete novos e o Personalizado), com a mini prévia no modo escolhido.</summary>
    public IReadOnlyList<AmbienteCard> Cards => field ??= BuildCards();

    private List<AmbienteCard> BuildCards()
    {
        var cards = Ambientes.All.Select(a => new AmbienteCard(a.Id, a.Name, Descriptions.GetValueOrDefault(a.Id, ""))
        {
            IsSelected = a.Id == Ambiente,
            IsInUse = a.Id == current.Ambiente,
        }).ToList();
        foreach (var c in cards)
            c.Paint(LightFor(c.Id));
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
        Ambientes.Custom = custom;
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
        foreach (var c in Cards)
            c.Paint(LightFor(c.Id));
        preview(Ambiente, Mode);
    }

    /// <summary>Claro ou escuro da mini prévia de um ambiente: o Personalizado tem a base própria.</summary>
    private bool LightFor(string id) => ThemeManager.IsLight(id, Mode, SystemIsLight());

    // ---- Geral ----

    public IReadOnlyList<IntervalChoice> Intervals { get; }
    [ObservableProperty] public partial IntervalChoice Interval { get; set; }
    [ObservableProperty] public partial bool DeviceToasts { get; set; }
    /// <summary>Atualizar sozinho ao abrir o programa (com ele parado).</summary>
    [ObservableProperty] public partial bool AutoUpdate { get; set; }

    /// <summary>Modo leve (PC fraco). Ligar ou desligar vale na hora (<see cref="LightPreview"/>); Aplicar salva, Cancelar volta.</summary>
    [ObservableProperty] public partial bool LightMode { get; set; }

    /// <summary>Ajustes do assistente de IA (valem na hora, sem passar pelo Aplicar). Null nos testes.</summary>
    public AiSettingsViewModel? Ai { get; init; }

    // ---- Atualizações: o botão só consulta o GitHub; nada é baixado nem instalado sozinho ----
    /// <summary>Lê uma página da internet (null = sem resposta). Null nos testes que não usam rede: o botão some.</summary>
    public Func<string, CancellationToken, Task<string?>>? GetText { get; init; }
    public Action<string>? OpenUrl { get; init; }
    public Version CurrentVersion { get; init; } = new(0, 0, 5);
    public bool CanCheckUpdate => GetText is not null;
    public string CurrentVersionText => "Versão instalada: " + UpdateChecker.Format(CurrentVersion) + " (beta)";
    [ObservableProperty] public partial string UpdateText { get; private set; } = "";
    [ObservableProperty] public partial bool UpdateBusy { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasUpdate))] public partial string? UpdateUrl { get; private set; }
    public bool HasUpdate => UpdateUrl is not null;
    /// <summary>"O que muda" na versão nova, vindo das notas da release no GitHub.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasUpdateNotes))] public partial string? UpdateNotes { get; private set; }
    public bool HasUpdateNotes => !string.IsNullOrWhiteSpace(UpdateNotes);

    // ---- Atualizar por dentro: baixa o .zip da release, troca a pasta do programa e abre de novo ----
    /// <summary>Baixa o arquivo (endereço, destino, progresso). Null nos testes: o botão some.</summary>
    public Func<string, string, IProgress<double>?, CancellationToken, Task>? DownloadFile { get; init; }
    /// <summary>Roda o script de troca e fecha o programa (quem faz isso é o App).</summary>
    public Func<string, bool>? ApplyUpdate { get; init; }
    public string? AppFolder { get; init; }
    public Func<string> WorkFolder { get; init; } = Path.GetTempPath;
    /// <summary>A mesma trava da atualização automática (uma atualização por vez no programa).</summary>
    public UpdateGate Gate { get; init; } = new();
    public int ProcessId { get; init; } = Environment.ProcessId;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanInstallUpdate))] public partial string? UpdateAssetUrl { get; private set; }
    public bool CanInstallUpdate => HasUpdate && UpdateAssetUrl is not null && DownloadFile is not null && ApplyUpdate is not null && AppFolder is not null;

    [RelayCommand]
    private async Task InstallUpdateAsync()
    {
        if (!CanInstallUpdate || UpdateBusy || updateApplying) return;
        if (!Gate.TryEnter())
        {
            UpdateText = "Já tem uma atualização em andamento. Espere ela terminar.";
            return;
        }
        UpdateBusy = true;
        UpdateText = "Baixando a atualização... 0%";
        try
        {
            var progresso = new Progress<double>(p => UpdateText = $"Baixando a atualização... {(int)(p * 100)}%");
            var script = await UpdateInstaller.PrepareAsync(UpdateAssetUrl!, AppFolder!, WorkFolder(), ProcessId, DownloadFile!, progresso);
            UpdateText = "Pronto. O AfsBench vai fechar e abrir de novo já atualizado...";
            // Trava: depois de entregar o script, o botão não volta a funcionar (um segundo clique apagaria a pasta de trabalho
            // enquanto o script da troca já está rodando).
            updateApplying = true;
            if (ApplyUpdate!(script))
                return;
            updateApplying = false;
            UpdateText = "Não consegui iniciar a troca dos arquivos (o Windows ou o antivírus bloqueou). O AfsBench continua como estava.";
        }
        catch (UpdateException ex) { UpdateText = ex.Message; }
        catch (OperationCanceledException) { UpdateText = "Atualização cancelada."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            UpdateText = "Não consegui preparar a pasta da atualização.";
        }
        Gate.Release();
        UpdateBusy = false;
    }

    private bool updateApplying;
    private DateTime lastUpdateCheck = DateTime.MinValue;
    /// <summary>Relógio (trocável nos testes). Serve para o intervalo mínimo entre duas consultas ao GitHub.</summary>
    public Func<DateTime> UtcNow { get; init; } = () => DateTime.UtcNow;
    /// <summary>Intervalo mínimo entre duas verificações: o GitHub limita consultas sem conta, e cliques repetidos não ajudam.</summary>
    public static readonly TimeSpan UpdateCheckGap = TimeSpan.FromSeconds(30);

    [RelayCommand]
    private async Task CheckUpdateAsync()
    {
        if (GetText is null || UpdateBusy || updateApplying) return;
        var agora = UtcNow();
        if (agora - lastUpdateCheck < UpdateCheckGap)
        {
            if (!HasUpdate) UpdateText = "Você acabou de verificar. Espere uns segundos para tentar de novo.";
            return;
        }
        lastUpdateCheck = agora;
        UpdateBusy = true;
        UpdateUrl = null;
        UpdateNotes = null;
        UpdateAssetUrl = null;
        UpdateText = "Verificando...";
        try
        {
            var r = await UpdateChecker.CheckAsync(GetText, CurrentVersion);
            UpdateText = r.Message;
            UpdateUrl = r.State == UpdateState.Available ? r.Url : null;
            UpdateNotes = r.State == UpdateState.Available ? r.Notes : null;
            UpdateAssetUrl = r.State == UpdateState.Available ? r.AssetUrl : null;
            OnPropertyChanged(nameof(CanInstallUpdate));
        }
        finally { UpdateBusy = false; }
    }

    [RelayCommand]
    private void OpenUpdate()
    {
        if (UpdateUrl is { } u && UpdateChecker.IsAllowedUrl(u))
            OpenUrl?.Invoke(u);
    }

    /// <summary>Proteção de temperatura dos testes (ligada de fábrica). Desligada, o teste só avisa e vai até o fim.</summary>
    [ObservableProperty] public partial bool ThermalProtection { get; set; } = true;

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
                Skin = skin,
                CustomTheme = custom,
                Theme = Mode,
                MonitoringIntervalMs = Interval.Ms,
                DeviceToasts = DeviceToasts,
                AutoUpdate = AutoUpdate,
                LightMode = LightMode,
                ThermalProtection = ThermalProtection,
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
        Ambientes.Custom = current.CustomTheme;
        preview(current.Ambiente, current.Theme);
        SkinPreview(current.Skin);
        LightPreview?.Invoke(current.LightMode);
        Finish();
    }

    private void Finish()
    {
        IsFinished = true;
        Closed?.Invoke();
    }
}
