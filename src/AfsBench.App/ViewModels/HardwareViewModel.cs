using AfsBench.App.Presentation;
using AfsBench.Core.Hardware;
using AfsBench.Core.Presentation;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Hardware > Peças: a ficha de cada peça, todas juntas em 4 colunas (o modelo é
/// docs/design-salvo/hardware/pecas-todas-fichas.html). Os valores que vale olhar ficam em laranja
/// (<see cref="PartWarnings.HotValues"/>). Copiar ficha põe tudo em texto na área de transferência; Ler de novo é o
/// <see cref="AnalyzeCommand"/>.
/// </summary>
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

    /// <summary>Layout da máquina (slots, PCIe, rede, monitores, instalação); null até a primeira leitura. Montado no App.</summary>
    public Func<MachineLayout?>? Layout { get; set; }
    /// <summary>Chipset da placa ("X99"), quando dá para saber. Montado no App.</summary>
    public Func<string?>? Chipset { get; set; }
    /// <summary>Põe o texto na área de transferência (a tela liga ao Clipboard da janela).</summary>
    /// <summary>Devolve false quando não deu para copiar (a janela ainda não tem área de transferência, por exemplo).</summary>
    public Func<string, Task<bool>>? CopyText { get; set; }
    /// <summary>Resposta do Copiar ficha, ao lado do botão; some sozinha depois de uns segundos.</summary>
    [ObservableProperty] public partial string? CopyMessage { get; private set; }
    public static readonly TimeSpan CopyMessageTime = TimeSpan.FromSeconds(4);
    public TimeProvider Time { get; init; } = TimeProvider.System;

    // ---------- as fichas (4 colunas: processador e rede, placa de vídeo e sistema, memória e monitores, discos e placa-mãe) ----------

    private static readonly PartCard Empty = new("", Core.Formatting.Units.NoReading, []);
    [ObservableProperty] public partial PartCard CpuCard { get; private set; } = Empty with { Name = "Processador" };
    [ObservableProperty] public partial PartCard NetCard { get; private set; } = Empty with { Name = "Rede" };
    [ObservableProperty] public partial PartCard GpuCard { get; private set; } = Empty with { Name = "Placa de vídeo" };
    [ObservableProperty] public partial PartCard SystemCard { get; private set; } = Empty with { Name = "Sistema" };
    [ObservableProperty] public partial PartCard RamCard { get; private set; } = Empty with { Name = "Memória RAM" };
    [ObservableProperty] public partial PartCard MonitorCard { get; private set; } = Empty with { Name = "Monitores" };
    [ObservableProperty] public partial PartCard DiskCard { get; private set; } = Empty with { Name = "Discos" };
    [ObservableProperty] public partial PartCard BoardCard { get; private set; } = Empty with { Name = "Placa-mãe" };
    /// <summary>Chaves dos valores em laranja (ver <see cref="PartWarnings"/>).</summary>
    [ObservableProperty] public partial IReadOnlyList<string> HotKeys { get; private set; } = [];

    // Desenhos pequenos do topo dos cartões.
    [ObservableProperty] public partial CpuArtSpec CpuSpec { get; private set; } = PartArtSpec.Cpu(null);
    [ObservableProperty] public partial GpuArtSpec GpuSpec { get; private set; } = PartArtSpec.Gpu(null, null);
    [ObservableProperty] public partial RamArtSpec RamSpec { get; private set; } = new([""], false);
    [ObservableProperty] public partial DiskArtSpec DiskSpec { get; private set; } = new(false, true, false);

    /// <summary>Todas as fichas na ordem da tela, para a cópia em texto.</summary>
    public IReadOnlyList<PartCard> Cards => [CpuCard, NetCard, GpuCard, SystemCard, RamCard, MonitorCard, DiskCard, BoardCard];

    /// <summary>Refaz as fichas com o inventário, o layout e as unidades de agora. Chamado também quando o layout muda.</summary>
    public void Refresh()
    {
        var inv = Inventory;
        MachineLayout? layout = null;
        string? chipset = null;
        try { layout = Layout?.Invoke(); chipset = Chipset?.Invoke(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            log.LogWarning(ex, "Não deu para ler o layout da máquina para as fichas");
        }
        var drives = Drives;
        IReadOnlyList<string> hot = inv is null ? [] : PartWarnings.HotValues(inv, layout, drives);
        HotKeys = hot;
        var now = Time.GetLocalNow().DateTime;
        CpuCard = PartsSheet.Cpu(inv);
        NetCard = PartsSheet.Network(layout);
        GpuCard = PartsSheet.Gpu(inv, layout, hot);
        SystemCard = PartsSheet.System(inv, layout, now, Time.LocalTimeZone);
        RamCard = PartsSheet.Memory(inv, layout, hot);
        MonitorCard = PartsSheet.Monitors(inv, layout, hot);
        DiskCard = PartsSheet.Disks(inv, drives, hot);
        BoardCard = PartsSheet.Board(inv, layout, chipset);

        CpuSpec = PartArtSpec.Cpu(inv?.Cpus.FirstOrDefault()?.Name);
        var gpu = MachineArtSpec.Dedicated(inv) ?? inv?.Gpus.FirstOrDefault();
        GpuSpec = PartArtSpec.Gpu(gpu?.Name, gpu?.VramBytes);
        var labels = PartsSheet.RamLabels(inv);
        RamSpec = new(labels.Count > 0 ? labels : [""], layout?.IsLaptop ?? false);
        var disks = inv?.Disks ?? [];
        DiskSpec = disks.Count == 0 ? new(false, true, false) : new(
            disks.Any(d => d.MediaType is "HDD" || (d.MediaType is null && d.BusType == "USB")),
            disks.Any(d => d.MediaType == "SSD" && d.BusType != "NVMe"),
            disks.Any(d => d.BusType == "NVMe"));
    }

    /// <summary>Copia a ficha de todas as peças em texto simples.</summary>
    [RelayCommand]
    private async Task CopyFichaAsync()
    {
        var ok = false;
        try
        {
            ok = CopyText is not null && await CopyText(PartsSheet.Text(Cards, Time.GetLocalNow().DateTime));
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Não deu para copiar a ficha");
        }
        var message = ok ? CopiedText : CopyFailedText;
        CopyMessage = message;
        CopyMessageClear = ClearCopyMessageAsync(message);
    }

    /// <summary>A espera que apaga a resposta do Copiar ficha (os testes esperam por ela).</summary>
    internal Task CopyMessageClear { get; private set; } = Task.CompletedTask;

    public const string CopiedText = "Ficha copiada. É só colar onde quiser.";
    public const string CopyFailedText = "Não deu para copiar agora. Tente de novo.";

    // A resposta do Copiar ficha some depois de uns segundos (se outra cópia não trocou a mensagem antes).
    private async Task ClearCopyMessageAsync(string message)
    {
        await Task.Delay(CopyMessageTime, Time);
        if (CopyMessage == message)
            CopyMessage = null;
    }

    /// <summary>Relê as unidades em segundo plano (na abertura, ao analisar e quando um pendrive entra ou sai).</summary>
    public async Task RefreshDrivesAsync()
    {
        if (ReadDrives is null)
            return;
        // Pedido durante uma leitura: roda de novo quando ela acabar (dois pendrives seguidos não ficam de fora).
        if (drivesRunning)
        {
            drivesPending = true;
            return;
        }
        drivesRunning = true;
        try
        {
            do
            {
                drivesPending = false;
                try
                {
                    Drives = await Task.Run(ReadDrives);
                    Refresh();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log.LogWarning(ex, "Não deu para ler as unidades"); }
            } while (drivesPending);
        }
        finally
        {
            drivesRunning = false;
        }
    }

    private bool drivesRunning, drivesPending;
    // Sobe a cada análise: a verificação rápida que começou antes dela descarta o resultado velho.
    private int analyzeGen;

    /// <summary>
    /// Mostra o inventário salvo na hora; depois, em segundo plano, confere se alguma peça mudou.
    /// Se mudou, só avisa — quem decide analisar de novo é o usuário.
    /// </summary>
    public async Task InitializeAsync(TimeSpan verifyDelay = default)
    {
        _ = RefreshDrivesAsync();
        var saved = store.Load();
        if (saved is null)
        {
            // Primeira vez: lê sozinho, para a aba da placa e a proteção não ficarem vazias.
            await AnalyzeAsync();
            return;
        }

        try
        {
            Show(saved);
            // A conferência completa pelo Windows (WMI) pesa no disco: na abertura espera um pouco, depois da janela e dos sensores.
            var gen = analyzeGen;
            if (verifyDelay > TimeSpan.Zero)
                await Task.Delay(verifyDelay);
            var current = await collector.CollectAsync(CancellationToken.None);
            if (gen != analyzeGen || IsBusy)
                return;
            // Seção que falhou agora não é "peça removida": fica fora da comparação.
            var skip = current.FailedSections;
            var changed = HardwareFingerprint.Compute(current, skip) != HardwareFingerprint.Compute(saved, skip);
            if (changed)
            {
                // Peça trocada: já atualiza sozinho com a leitura que acabou de fazer, sem precisar de "Ler de novo".
                var inventory = DiskSensorEnricher.Enrich(current, latestSensors?.Invoke());
                store.Save(inventory);
                Show(inventory);
                HardwareChanged = false;
                StatusText = "Detectei hardware diferente do salvo e atualizei a leitura sozinho.";
            }
            else
                StatusText = null;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Verificação rápida de hardware falhou");
        }
    }

    [RelayCommand]
    private async Task AnalyzeAsync()
    {
        if (IsBusy)
            return;
        analyzeGen++;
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

    /// <summary>Dicas do AfsBench por regra (sem IA): o que pode limitar o PC e o que dá para melhorar.</summary>
    [ObservableProperty] public partial string? AdviceText { get; private set; }

    /// <summary>Veredito dos ports de GTA VI para as peças deste PC.</summary>
    [ObservableProperty] public partial string? PortsText { get; private set; }

    public bool HasAdvice => !string.IsNullOrEmpty(AdviceText) || !string.IsNullOrEmpty(PortsText);

    partial void OnAdviceTextChanged(string? value) => OnPropertyChanged(nameof(HasAdvice));
    partial void OnPortsTextChanged(string? value) => OnPropertyChanged(nameof(HasAdvice));

    private void Show(HardwareInventory inventory)
    {
        var tips = AfsBench.Core.Ai.PcAdvisor.Advise(inventory);
        AdviceText = tips.Count == 0 ? "Não encontrei nada nas peças que limite o PC. Está tudo certo por aqui." : string.Join("\n", tips.Select(t => "• " + t));
        PortsText = AfsBench.Core.Ai.PcAdvisor.PortsCheck(inventory) is { } v ? v.Overall + "\n" + string.Join("\n", v.Lines.Select(l => "• " + l)) : null;
        Inventory = inventory;
        Sections = InventoryPresenter.Build(inventory);
        Refresh();
    }
}
