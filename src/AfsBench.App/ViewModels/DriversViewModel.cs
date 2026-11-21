using System.Collections.ObjectModel;
using System.Diagnostics;
using AfsBench.Windows.Drivers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed partial class GpuDriverRow(GpuDriverStatus status) : ObservableObject
{
    public GpuDriverStatus Status { get; } = status;
    public string Name => Status.GpuName;
    public string Installed => $"Instalado: {(Status.Installed.Length > 0 ? Status.Installed : "?")}";
    public bool CanCheck => Status.Vendor is "NVIDIA" or "AMD";
    [ObservableProperty] public partial string? Latest { get; set; }
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool CanInstall { get; set; }
}

public sealed partial class WuRow(WuDriver driver) : ObservableObject
{
    public WuDriver Driver { get; } = driver;
    public string Title => Driver.Title;
    public string Size => Driver.SizeBytes > 0 ? AfsBench.Core.Formatting.Units.FormatBytes(Driver.SizeBytes) : "";
    [ObservableProperty] public partial bool IsChecked { get; set; } = true;
}

/// <summary>
/// Aba Drivers (do ResetExplode): driver de vídeo (consulta na NVIDIA ou na AMD, baixa e abre o instalador oficial
/// conferindo a assinatura), placa-mãe com a página de suporte, drivers do Windows Update, lista dos instalados e cópia
/// de segurança para depois de formatar. Consultar não muda nada; só os botões de instalar mexem no PC.
/// </summary>
public sealed partial class DriversViewModel : ObservableObject
{
    private CancellationTokenSource? cts;
    private bool loaded;

    public ObservableCollection<GpuDriverRow> Gpus { get; } = [];
    public ObservableCollection<WuRow> WindowsUpdate { get; } = [];
    public ObservableCollection<DriverRow> Installed { get; } = [];

    [ObservableProperty] public partial bool Studio { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }
    [ObservableProperty] public partial double Progress { get; private set; }
    [ObservableProperty] public partial string BoardText { get; private set; } = "Lendo a placa-mãe...";
    [ObservableProperty] public partial string? SupportUrl { get; private set; }

    /// <summary>Lê tudo que é só leitura (placas, placa-mãe, drivers instalados) na primeira vez que a aba abre.</summary>
    public async Task LoadAsync()
    {
        if (loaded)
            return;
        loaded = true;
        var (gpus, board, list) = await Task.Run(() => (DriverUpdates.ReadGpus(), DriverUpdates.ReadBoard(), DriverUpdates.Inventory()));
        Gpus.Clear();
        foreach (var g in gpus)
            Gpus.Add(new GpuDriverRow(g));
        BoardText = $"{board.Maker} {board.Model}".Trim() + (board.Bios.Length > 0 ? $" · BIOS {board.Bios}" : "") +
                    (board.SupportUrl.Length == 0 ? " · fabricante sem página de suporte conhecida (comum em placas X99 chinesas)" : "");
        SupportUrl = board.SupportUrl.Length > 0 ? board.SupportUrl : null;
        Installed.Clear();
        foreach (var d in list)
            Installed.Add(d);
    }

    [RelayCommand]
    private async Task CheckAsync(GpuDriverRow row)
    {
        if (!Begin())
            return;
        try
        {
            row.Message = "Consultando...";
            if (row.Status.Vendor == "NVIDIA")
                await DriverUpdates.CheckNvidiaAsync(row.Status, Studio, cts!.Token);
            else
                await DriverUpdates.CheckAmdAsync(row.Status, cts!.Token);
            row.Latest = row.Status.Latest.Length > 0 ? $"Mais novo: {row.Status.Latest}" + (row.Status.SizeText.Length > 0 ? $" ({row.Status.SizeText})" : "") : null;
            row.Message = row.Status.Message;
            row.CanInstall = row.Status.CanAutoInstall && (row.Status.UpdateAvailable || row.Status.Vendor == "AMD");
        }
        catch (OperationCanceledException) { row.Message = "Parado."; }
        finally { End(); }
    }

    [RelayCommand]
    private async Task InstallAsync(GpuDriverRow row)
    {
        if (!Begin())
            return;
        try
        {
            Message = await DriverUpdates.DownloadAndLaunchAsync(row.Status, (text, p) => Dispatch(() => { Message = text; Progress = p; }), cts!.Token);
        }
        catch (OperationCanceledException) { Message = "Download parado."; }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            Message = "Não deu para instalar: " + ex.Message;
        }
        finally { End(); }
    }

    [RelayCommand]
    private void OpenPage(GpuDriverRow row) => Open(row.Status.OfficialPage);

    [RelayCommand]
    private void OpenSupport()
    {
        if (SupportUrl is not null)
            Open(SupportUrl);
    }

    [RelayCommand]
    private async Task SearchWindowsUpdateAsync()
    {
        if (!Begin())
            return;
        Message = "Perguntando ao Windows Update (pode levar um ou dois minutos)...";
        try
        {
            var list = await DriverUpdates.SearchWindowsUpdateAsync();
            WindowsUpdate.Clear();
            foreach (var d in list)
                WindowsUpdate.Add(new WuRow(d));
            Message = list.Count == 0 ? "O Windows Update não tem drivers novos para este PC." : $"{list.Count} driver(s) no Windows Update. Marque e instale.";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            Message = "Não deu para consultar o Windows Update: " + ex.Message;
        }
        finally { End(); }
    }

    [RelayCommand]
    private async Task InstallWindowsUpdateAsync()
    {
        var chosen = WindowsUpdate.Where(w => w.IsChecked).Select(w => w.Driver).ToList();
        if (chosen.Count == 0 || !Begin())
            return;
        try { Message = await DriverUpdates.InstallWindowsUpdateAsync(chosen, text => Dispatch(() => Message = text)); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            Message = "Não deu para instalar: " + ex.Message;
        }
        finally { End(); }
    }

    [RelayCommand]
    private async Task BackupAsync()
    {
        if (!Begin())
            return;
        try { Message = await DriverUpdates.BackupAsync(text => Dispatch(() => Message = text), cts!.Token); }
        catch (OperationCanceledException) { Message = "Cópia parada."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Message = "Não deu para copiar os drivers: " + ex.Message;
        }
        finally { End(); }
    }

    [RelayCommand]
    private void Stop() => cts?.Cancel();

    /// <summary>Abre o site pelo Explorer: o navegador abre como usuário comum, não como administrador.</summary>
    private static void Open(string url)
    {
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return;
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer) { ArgumentList = { url }, UseShellExecute = false })?.Dispose();
    }

    private static void Dispatch(Action a) => Avalonia.Threading.Dispatcher.UIThread.Post(a);

    private bool Begin()
    {
        if (IsBusy)
            return false;
        IsBusy = true;
        Progress = 0;
        cts = new CancellationTokenSource();
        return true;
    }

    private void End()
    {
        IsBusy = false;
        cts?.Dispose();
        cts = null;
    }
}
