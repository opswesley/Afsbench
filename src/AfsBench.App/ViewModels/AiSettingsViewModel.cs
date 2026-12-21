using AfsBench.Core.Ai;
using AfsBench.Core.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Ajustes do assistente de IA (opcional, desligado de fábrica). Liga/desliga, provedor e modelo valem na hora;
/// a chave só é gravada pelo botão (protegida pelo Windows) e nunca volta para a tela.
/// </summary>
public sealed partial class AiSettingsViewModel : ObservableObject
{
    private readonly Func<AppSettings> load;
    private readonly Action<AppSettings> save;
    private readonly IKeyProtector protector;
    private readonly AiService service;
    private readonly Action<Uri> openUrl;
    private readonly bool loading = true;

    public AiSettingsViewModel(Func<AppSettings> load, Action<AppSettings> save, IKeyProtector protector, AiService service, Action<Uri> openUrl)
    {
        this.load = load;
        this.save = save;
        this.protector = protector;
        this.service = service;
        this.openUrl = openUrl;
        var ai = load().Ai;
        Enabled = ai.Enabled;
        selectedProvider = ai.Provider;
        Model = ai.Model;
        HasSavedKey = ai.ProtectedKey.Length > 0;
        DailyLimitText = ai.DailyLimit > 0 ? ai.DailyLimit.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        loading = false;
        RefreshUsage();
    }

    /// <summary>"Chamadas à IA hoje: 37 · restam 12 de 30" e o aviso de limite perto (quando o provedor informa).</summary>
    [ObservableProperty] public partial string UsageText { get; private set; } = "";
    [ObservableProperty] public partial string? UsageWarning { get; private set; }
    public bool HasUsageWarning => !string.IsNullOrEmpty(UsageWarning);

    /// <summary>Barrinha do limite do dia (0 a 1); só aparece quando o limite é conhecido.</summary>
    [ObservableProperty] public partial double UsageFraction { get; private set; }
    [ObservableProperty] public partial bool HasUsageBar { get; private set; }
    /// <summary>Últimos 10%: a barra fica vermelha.</summary>
    public bool UsageNear => HasUsageBar && UsageFraction >= 0.9;

    /// <summary>Limite por dia que a pessoa informa (opcional; vazio = não sei).</summary>
    [ObservableProperty] public partial string DailyLimitText { get; set; } = "";

    private void RefreshUsage()
    {
        UsageText = service.UsageText();
        UsageWarning = service.UsageWarning();
        var fraction = service.UsageFraction();
        HasUsageBar = fraction is not null;
        UsageFraction = fraction ?? 0;
        OnPropertyChanged(nameof(HasUsageWarning));
        OnPropertyChanged(nameof(UsageNear));
    }

    public IReadOnlyList<AiProvider> Providers => AiProviders.All;

    /// <summary>Avisa quando liga, desliga ou troca o provedor (o balão do assistente aparece ou some).</summary>
    public event Action? Changed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionText), nameof(Disconnected), nameof(Failed))]
    public partial bool TestedOk { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionText), nameof(Disconnected), nameof(Failed))]
    public partial bool Checking { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionText), nameof(Failed))]
    public partial bool CheckFailed { get; set; }

    public bool Disconnected => !TestedOk;
    public bool Failed => CheckFailed && !TestedOk && !Checking;

    /// <summary>Texto ao lado da bolinha: verde conectado, vermelha sem conexão.</summary>
    public string ConnectionText =>
        TestedOk ? "Conectado" : Checking ? "Verificando a conexão..." : CheckFailed ? "Sem conexão" : "Não conectado";

    // ---- Verificação automática: quem já tem chave não precisa clicar em "Testar conexão" ----
    private AiConnectionMemo? memo;

    private string Signature
    {
        get
        {
            var ai = load().Ai;
            return ai.ProviderId + "|" + ai.Model + "|" + ai.ProtectedKey;
        }
    }

    private bool CanCheck => Enabled && (!NeedsKey || HasSavedKey);

    /// <summary>Liga a verificação automática (o programa chama ao montar o painel; os testes só quando querem).</summary>
    public Task StartAutoCheckAsync(AiConnectionMemo connectionMemo)
    {
        memo = connectionMemo;
        return CheckConnectionAsync();
    }

    /// <summary>Confere a conexão em silêncio. Uma conexão que já deu certo nesta execução não é testada de novo (poupa a cota).</summary>
    public async Task CheckConnectionAsync()
    {
        if (memo is null || Checking || Busy || !CanCheck)
            return;
        var checking = Signature;
        if (memo.Connected == checking)
        {
            TestedOk = true;
            return;
        }

        Checking = true;
        CheckFailed = false;
        try
        {
            var reply = await service.TestAsync();
            RefreshUsage();
            if (checking != Signature || !CanCheck)
                return; // trocaram o provedor ou a chave no meio do caminho
            TestedOk = reply.Ok;
            CheckFailed = !reply.Ok;
            if (reply.Ok)
                memo.Connected = checking;
            else
                Status = reply.Error;
        }
        finally
        {
            Checking = false;
        }

        if (checking != Signature)
            await CheckConnectionAsync();
    }

    /// <summary>Como está ligado: API na nuvem ou local.</summary>
    public string ModeText =>
        NeedsKey ? "Modo: API na nuvem (" + SelectedProvider.Name.Replace(" (recomendado)", "") + ")" : "Modo: local (roda neste PC)";

    [ObservableProperty] public partial bool Enabled { get; set; }

    private AiProvider selectedProvider;

    public AiProvider SelectedProvider
    {
        get => selectedProvider;
        set
        {
            if (value is null || ReferenceEquals(value, selectedProvider))
                return;
            SetProperty(ref selectedProvider, value);
            OnPropertyChanged(nameof(NeedsKey));
            TestedOk = false;
            OnPropertyChanged(nameof(ModeText));
            OnPropertyChanged(nameof(ShowKeyBox));
            OnPropertyChanged(nameof(ShowKeyMask));
            OnPropertyChanged(nameof(ProviderNote));
            OnPropertyChanged(nameof(ModelPlaceholder));
            Status = null;
            if (!loading)
            {
                // O nome do modelo é de cada provedor: ao trocar, volta ao padrão dele.
                Model = "";
                Persist();
                CheckFailed = false;
                _ = CheckConnectionAsync();
            }
        }
    }

    [ObservableProperty] public partial string Model { get; set; } = "";
    [ObservableProperty] public partial string KeyText { get; set; } = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowKeyBox), nameof(ShowKeyMask))]
    public partial bool HasSavedKey { get; set; }

    /// <summary>Trocando a chave salva: a caixa de colar volta.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowKeyBox), nameof(ShowKeyMask))]
    public partial bool EditingKey { get; set; }

    /// <summary>Só visual: sempre os mesmos pontinhos, para não mostrar nem o tamanho da chave.</summary>
    public const string KeyMask = "••••••••••••••••••••••••";

    public bool ShowKeyBox => NeedsKey && (!HasSavedKey || EditingKey);
    public bool ShowKeyMask => NeedsKey && HasSavedKey && !EditingKey;
    [ObservableProperty] public partial string? Status { get; set; }
    [ObservableProperty] public partial bool Busy { get; set; }

    public bool NeedsKey => SelectedProvider.NeedsKey;
    public string ProviderNote => SelectedProvider.Note;
    public string ModelPlaceholder => "Padrão: " + SelectedProvider.DefaultModel;

    partial void OnEnabledChanged(bool value)
    {
        if (loading)
            return;
        Persist();
        if (value)
            _ = CheckConnectionAsync();
        else
            TestedOk = false;
    }

    partial void OnDailyLimitTextChanged(string value)
    {
        if (loading)
            return;
        var n = int.TryParse(value?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
        if (TrySave(ai => ai with { DailyLimit = Math.Clamp(n, 0, AiSettings.MaxDailyLimit) }))
            RefreshUsage();
    }

    partial void OnModelChanged(string value)
    {
        if (loading)
            return;
        // Outro modelo: o teste anterior não vale mais.
        TestedOk = false;
        Persist();
        _ = CheckConnectionAsync();
    }

    private void Persist()
    {
        TrySave(ai => ai with { Enabled = Enabled, ProviderId = SelectedProvider.Id, Model = Model ?? "" });
        RefreshUsage();
        Changed?.Invoke();
    }

    /// <summary>Grava uma mudança da IA; arquivo preso ou sem permissão vira aviso na tela, sem derrubar nada.</summary>
    private bool TrySave(Func<AiSettings, AiSettings> change)
    {
        try
        {
            var s = load();
            save(s with { Ai = change(s.Ai) });
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            Status = "Não deu para salvar agora. Tente de novo.";
            return false;
        }
    }

    [RelayCommand]
    private void SaveKey()
    {
        if (string.IsNullOrWhiteSpace(KeyText))
        {
            Status = "Cole a chave primeiro.";
            return;
        }

        var key = KeyText.Trim();
        if (!TrySave(ai => ai with { ProtectedKey = protector.Protect(key) }))
            return;
        TestedOk = false;
        KeyText = "";
        HasSavedKey = true;
        EditingKey = false;
        Status = "Chave salva neste PC, protegida pelo Windows.";
        CheckFailed = false;
        _ = CheckConnectionAsync();
    }

    [RelayCommand]
    private void ChangeKey() => EditingKey = true;

    [RelayCommand]
    private void RemoveKey()
    {
        if (!TrySave(ai => ai with { ProtectedKey = "" }))
            return;
        TestedOk = false;
        CheckFailed = false;
        if (memo is not null)
            memo.Connected = null;
        HasSavedKey = false;
        EditingKey = false;
        Status = "Chave apagada deste PC.";
    }

    [RelayCommand]
    private void OpenKeyHelp()
    {
        if (Uri.TryCreate(SelectedProvider.KeyHelpUrl, UriKind.Absolute, out var u))
            openUrl(u);
    }

    [RelayCommand]
    private async Task TestAsync()
    {
        if (Busy || Checking)
            return;
        if (!string.IsNullOrWhiteSpace(KeyText))
        {
            var auto = memo;
            memo = null; // o teste daqui já confere a chave nova
            SaveKey();
            memo = auto;
            if (!string.IsNullOrEmpty(KeyText))
                return; // não deu para salvar: o aviso já está na tela
        }
        Persist();
        Busy = true;
        CheckFailed = false;
        Status = "Testando...";
        try
        {
            var reply = await service.TestAsync();
            RefreshUsage();
            TestedOk = reply.Ok;
            CheckFailed = !reply.Ok;
            if (reply.Ok && memo is not null)
                memo.Connected = Signature;
            Status = reply.Ok ? "Funcionando. A IA respondeu: " + reply.Text : reply.Error;
        }
        finally
        {
            Busy = false;
        }
    }
}

/// <summary>Lembra, enquanto o programa está aberto, qual conexão já deu certo.</summary>
public sealed class AiConnectionMemo
{
    public string? Connected { get; set; }
}
