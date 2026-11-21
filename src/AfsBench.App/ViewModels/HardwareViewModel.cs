using AfsBench.App.Presentation;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace AfsBench.App.ViewModels;

/// <param name="latestSensors">Última leitura dos sensores (para completar os discos com dados SMART); null se ainda não houver.</param>
public sealed partial class HardwareViewModel(
    IInventoryCollector collector, InventoryStore store, ILogger<HardwareViewModel> log,
    Func<SensorSnapshot?>? latestSensors = null) : ObservableObject
{
    [ObservableProperty] public partial HardwareInventory? Inventory { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<InfoSection> Sections { get; private set; } = [];
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial bool HardwareChanged { get; private set; }
    [ObservableProperty] public partial string? StatusText { get; private set; }

    /// <summary>Lê as unidades (C:, pendrive, HD externo) com o espaço usado; montado no App.</summary>
    public Func<IReadOnlyList<DriveCard>>? ReadDrives { get; init; }
    [ObservableProperty] public partial IReadOnlyList<DriveCard> Drives { get; private set; } = [];

    /// <summary>Relê as unidades em segundo plano (na abertura, ao analisar e quando um pendrive entra ou sai).</summary>
    public async Task RefreshDrivesAsync()
    {
        if (ReadDrives is null)
            return;
        try { Drives = await Task.Run(ReadDrives); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log.LogWarning(ex, "Não deu para ler as unidades"); }
    }

    /// <summary>
    /// Mostra o inventário salvo na hora; depois, em segundo plano, confere se alguma peça mudou.
    /// Se mudou, só avisa — quem decide analisar de novo é o usuário.
    /// </summary>
    public async Task InitializeAsync()
    {
        _ = RefreshDrivesAsync();
        var saved = store.Load();
        if (saved is null)
        {
            StatusText = "Nenhuma análise ainda. Clique em Analisar.";
            return;
        }

        try
        {
            Show(saved);
            var current = await collector.CollectAsync(CancellationToken.None);
            // Seção que falhou agora não é "peça removida": fica fora da comparação.
            var skip = current.FailedSections;
            HardwareChanged = HardwareFingerprint.Compute(current, skip) != HardwareFingerprint.Compute(saved, skip);
            StatusText = HardwareChanged ? "Detectei hardware diferente do salvo. Quer analisar de novo?" : null;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Verificação rápida de hardware falhou");
        }
    }

    [RelayCommand]
    private async Task AnalyzeAsync()
    {
        IsBusy = true;
        StatusText = "Analisando o hardware…";
        _ = RefreshDrivesAsync();
        try
        {
            var inventory = DiskSensorEnricher.Enrich(
                await collector.CollectAsync(CancellationToken.None), latestSensors?.Invoke());
            store.Save(inventory);
            Show(inventory);
            HardwareChanged = false;
            StatusText = $"Análise concluída em {inventory.CollectedAt.ToLocalTime():dd/MM/yyyy HH:mm}.";
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Análise de hardware falhou");
            StatusText = "Não foi possível concluir a análise. Detalhes no log.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Show(HardwareInventory inventory)
    {
        Inventory = inventory;
        Sections = InventoryPresenter.Build(inventory);
    }
}
