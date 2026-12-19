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
        loading = false;
    }

    public IReadOnlyList<AiProvider> Providers => AiProviders.All;

    /// <summary>Avisa quando liga, desliga ou troca o provedor (o balão do assistente aparece ou some).</summary>
    public event Action? Changed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModeText))]
    public partial bool TestedOk { get; set; }

    /// <summary>Como está ligado: API na nuvem ou local, e se a conexão já foi testada.</summary>
    public string ModeText =>
        (NeedsKey ? "Modo: API na nuvem (" + SelectedProvider.Name.Replace(" (recomendado)", "") + ")" : "Modo: local (roda neste PC)")
        + (TestedOk ? " · conexão testada" : " · ainda não testado");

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
        if (!loading)
            Persist();
    }

    partial void OnModelChanged(string value)
    {
        if (loading)
            return;
        // Outro modelo: o teste anterior não vale mais.
        TestedOk = false;
        Persist();
    }

    private void Persist()
    {
        TrySave(ai => ai with { Enabled = Enabled, ProviderId = SelectedProvider.Id, Model = Model ?? "" });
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
    }

    [RelayCommand]
    private void ChangeKey() => EditingKey = true;

    [RelayCommand]
    private void RemoveKey()
    {
        if (!TrySave(ai => ai with { ProtectedKey = "" }))
            return;
        TestedOk = false;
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
        if (Busy)
            return;
        if (!string.IsNullOrWhiteSpace(KeyText))
        {
            SaveKey();
            if (!string.IsNullOrEmpty(KeyText))
                return; // não deu para salvar: o aviso já está na tela
        }
        Persist();
        Busy = true;
        Status = "Testando...";
        try
        {
            var reply = await service.TestAsync();
            TestedOk = reply.Ok;
            Status = reply.Ok ? "Funcionando. A IA respondeu: " + reply.Text : reply.Error;
        }
        finally
        {
            Busy = false;
        }
    }
}
