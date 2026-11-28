using System.Collections.ObjectModel;
using AfsBench.Windows.Drivers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed partial class GpuDriverRow(GpuDriverStatus status) : ObservableObject
{
    public GpuDriverStatus Status { get; } = status;
    public string Name => Status.GpuName;
    public string InstalledVersion => Status.Installed.Length > 0 ? Status.Installed : "?";
    public string? InstalledDate => Status.InstalledDate.Length > 0 ? Status.InstalledDate : null;
    public bool CanCheck => Status.Vendor is "NVIDIA" or "AMD";
    public bool IsNvidia => Status.Vendor == "NVIDIA";
    public AfsBench.Core.Presentation.GpuArtSpec Art => AfsBench.Core.Presentation.PartArtSpec.Gpu(Status.GpuName, Status.VramBytes);

    /// <summary>A versão mais nova, depois de consultar (null antes).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(LatestShown), nameof(HasLatest), nameof(InstallText))]
    public partial string? Latest { get; set; }

    /// <summary>"Game Ready, 640 MB": o tipo do driver e o tamanho do download.</summary>
    [ObservableProperty] public partial string? LatestSub { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMessage))] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool CanInstall { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMessage))] public partial bool UpdateAvailable { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMessage))] public partial bool UpToDate { get; set; }

    /// <summary>A frase só aparece quando as etiquetas "versão nova" / "em dia" não dizem o mesmo (erro, AMD, "Consultando...").</summary>
    public bool ShowMessage => Message is not null && !UpdateAvailable && !UpToDate;

    public bool HasLatest => Latest is not null;
    public string LatestShown => Latest ?? "-";
    public string InstallText => Latest is null ? "Instalar" : $"Instalar {Latest}";
    public string LatestHint => CanCheck ? "ainda não verificado" : "sem consulta automática: use o site oficial";

    /// <summary>Volta ao "ainda não verificado" (a escolha Game Ready / Studio mudou).</summary>
    public void Reset()
    {
        Latest = LatestSub = Message = null;
        CanInstall = UpdateAvailable = UpToDate = false;
        Status.Latest = Status.DownloadUrl = Status.SizeText = Status.Message = "";
    }
}

public sealed partial class WuRow(WuDriver driver) : ObservableObject
{
    public WuDriver Driver { get; } = driver;
    public string Title => Driver.Title;
    public string Size => Driver.SizeBytes > 0 ? AfsBench.Core.Formatting.Units.FormatBytes(Driver.SizeBytes) : "";
    [ObservableProperty] public partial bool IsChecked { get; set; } = true;
}

/// <summary>
/// Aba Drivers (do ResetExplode): driver de vídeo em destaque (consulta na NVIDIA ou na AMD, baixa e abre o instalador oficial
/// conferindo a assinatura), placa-mãe com a página de suporte, drivers do Windows Update, cópia de segurança para depois de
/// formatar e a lista dos instalados. Consultar não muda nada; só os botões de instalar mexem no PC. Tudo que toca no Windows
/// e na internet passa por <see cref="IDriverService"/>, para os testes usarem falsos.
/// </summary>
public sealed partial class DriversViewModel(IDriverService? service = null) : ObservableObject
{
    private readonly IDriverService drivers = service ?? new DriverService();
    private CancellationTokenSource? cts;
    private bool loaded;
    private bool loading;

    public ObservableCollection<GpuDriverRow> Gpus { get; } = [];
    public ObservableCollection<WuRow> WindowsUpdate { get; } = [];
    public ObservableCollection<DriverRow> Installed { get; } = [];

    /// <summary>As outras placas de vídeo (notebook com vídeo integrado e dedicado): ficam numa linha menor embaixo da principal.</summary>
    public ObservableCollection<GpuDriverRow> OtherGpus { get; } = [];

    /// <summary>A placa de vídeo em destaque (a da NVIDIA ou da AMD, se houver); null até a leitura acabar.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasMain), nameof(ShowChannel))]
    public partial GpuDriverRow? Main { get; private set; }

    /// <summary>0 = Game Ready, 1 = Studio (só a NVIDIA tem os dois).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Studio))]
    public partial int ChannelIndex { get; set; }

    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }
    [ObservableProperty] public partial double Progress { get; private set; }
    [ObservableProperty] public partial string BoardText { get; private set; } = "Lendo a placa-mãe...";
    /// <summary>A leitura inicial falhou: a tela mostra o botão "Tentar de novo".</summary>
    [ObservableProperty] public partial bool LoadFailed { get; private set; }
    [ObservableProperty] public partial string BiosText { get; private set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NoSupport))] public partial bool BoardKnown { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NoSupport))] public partial string? SupportUrl { get; private set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasBackup), nameof(NoBackup))]
    public partial string? BackupText { get; private set; }

    public bool Studio
    {
        get => ChannelIndex == 1;
        set => ChannelIndex = value ? 1 : 0;
    }

    public bool HasMain => Main is not null;
    public bool ShowChannel => Main?.IsNvidia == true;
    public bool HasOthers => OtherGpus.Count > 0;
    public bool HasBackup => BackupText is not null;
    public bool NoBackup => BackupText is null;
    public bool NoSupport => BoardKnown && SupportUrl is null;
    public string ChannelName => Studio ? "Studio" : "Game Ready";

    partial void OnChannelIndexChanged(int value)
    {
        OnPropertyChanged(nameof(ChannelName));
        // O que foi consultado era do outro tipo de driver.
        foreach (var g in Gpus)
            g.Reset();
    }

    /// <summary>Lê tudo que é só leitura (placas, placa-mãe, drivers instalados, última cópia) na primeira vez que a aba abre.</summary>
    public async Task LoadAsync()
    {
        if (loaded || loading)
            return;
        loading = true;
        (IReadOnlyList<GpuDriverStatus> Gpus, BoardInfo Board, IReadOnlyList<DriverRow> List, BackupInfo? Backup) read;
        try
        {
            read = await Task.Run(() => (drivers.ReadGpus(), drivers.ReadBoard(), drivers.Inventory(), drivers.LastBackup()));
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException
                                       or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException
                                       or NotSupportedException or TimeoutException)
        {
            // Falhou: mostra o aviso e deixa tentar de novo pelo botão.
            BoardText = "Não deu para ler a placa-mãe e os drivers.";
            LoadFailed = true;
            loading = false;
            return;
        }
        loading = false;
        loaded = true;
        LoadFailed = false;
        var (gpus, board, list, backup) = read;
        Gpus.Clear();
        OtherGpus.Clear();
        foreach (var g in gpus)
            Gpus.Add(new GpuDriverRow(g));
        Main = Gpus.FirstOrDefault(g => g.CanCheck) ?? Gpus.FirstOrDefault();
        foreach (var g in Gpus.Where(g => g != Main))
            OtherGpus.Add(g);
        OnPropertyChanged(nameof(HasOthers));
        BoardText = $"{board.Maker} {board.Model}".Trim() is { Length: > 0 } nome ? nome : "Placa-mãe não identificada";
        BiosText = board.Bios.Length > 0 ? $"BIOS {board.Bios}" : "BIOS não informada";
        BoardKnown = true;
        SupportUrl = board.SupportUrl.Length > 0 ? board.SupportUrl : null;
        Installed.Clear();
        foreach (var d in list)
            Installed.Add(d);
        BackupText = BackupLine(backup);
    }

    [RelayCommand]
    private Task RetryLoadAsync() => LoadAsync();

    /// <summary>"última cópia: 15/11/2026, 38 drivers"; null se nunca copiou.</summary>
    internal static string? BackupLine(BackupInfo? b) => b is null ? null
        : $"última cópia: {b.When:dd/MM/yyyy}, {(b.Count == 1 ? "1 driver" : $"{b.Count} drivers")}";

    [RelayCommand]
    private async Task CheckAsync(GpuDriverRow row)
    {
        if (!Begin())
            return;
        var studio = Studio;
        try
        {
            row.Message = "Consultando...";
            if (row.Status.Vendor == "NVIDIA")
                await drivers.CheckNvidiaAsync(row.Status, studio, cts!.Token);
            else
                await drivers.CheckAmdAsync(row.Status, cts!.Token);
            if (studio != Studio)
            {
                // Trocou Game Ready / Studio durante a consulta: o resultado é do outro tipo, descarta.
                row.Reset();
                return;
            }
            var st = row.Status;
            row.Latest = st.Latest.Length > 0 ? st.Latest : null;
            row.LatestSub = st.Latest.Length == 0 ? null
                : (st.Vendor == "NVIDIA" ? ChannelName : "Adrenalin") + (st.SizeText.Length > 0 ? $", {st.SizeText}" : "");
            row.Message = st.Message.Length > 0 ? st.Message : null;
            row.UpdateAvailable = st.UpdateAvailable;
            row.UpToDate = st.Vendor == "NVIDIA" && st.Latest.Length > 0 && !st.UpdateAvailable;
            row.CanInstall = st.CanAutoInstall && (st.UpdateAvailable || st.Vendor == "AMD");
        }
        catch (OperationCanceledException) { row.Message = "Parado."; }
        catch (Exception ex) when (NetErrors.Is(ex)) { row.Message = NetErrors.Offline; }
        finally { End(); }
    }

    [RelayCommand]
    private async Task InstallAsync(GpuDriverRow row)
    {
        if (!Begin())
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                Message = await drivers.DownloadAndLaunchAsync(row.Status, (text, p) => Dispatch(() => { Message = text; Progress = p; }), cts!.Token);
            }
            catch (OperationCanceledException) { Message = "Download parado."; }
            catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or UnauthorizedAccessException or TimeoutException)
            {
                Message = "Não deu para instalar: " + ex.Message;
            }
            finally { End(); }
        }, m => Message = m, "instalar o driver");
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
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var list = await drivers.SearchWindowsUpdateAsync();
                WindowsUpdate.Clear();
                foreach (var d in list)
                    WindowsUpdate.Add(new WuRow(d));
                Message = list.Count switch
                {
                    0 => "O Windows Update não tem drivers novos para este PC.",
                    1 => "1 driver no Windows Update. Marque e instale.",
                    _ => $"{list.Count} drivers no Windows Update. Marque e instale.",
                };
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
            {
                Message = "Não deu para consultar o Windows Update: " + ex.Message;
            }
            finally { End(); }
        }, m => Message = m, "consultar o Windows Update");
    }

    [RelayCommand]
    private async Task InstallWindowsUpdateAsync()
    {
        var chosen = WindowsUpdate.Where(w => w.IsChecked).Select(w => w.Driver).ToList();
        if (chosen.Count == 0 || !Begin())
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try { Message = await drivers.InstallWindowsUpdateAsync(chosen, text => Dispatch(() => Message = text), cts!.Token); }
            catch (OperationCanceledException) { Message = "Parado antes de instalar. Nada foi instalado."; }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
            {
                Message = "Não deu para instalar: " + ex.Message;
            }
            finally { End(); }
        }, m => Message = m, "instalar pelo Windows Update");
    }

    [RelayCommand]
    private async Task BackupAsync()
    {
        if (!Begin())
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                Message = await drivers.BackupAsync(text => Dispatch(() => Message = text), cts!.Token);
                BackupText = BackupLine(drivers.LastBackup()) ?? BackupText;
            }
            catch (OperationCanceledException) { Message = "Cópia parada."; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                Message = "Não deu para copiar os drivers: " + ex.Message;
            }
            finally { End(); }
        }, m => Message = m, "copiar os drivers");
    }

    [RelayCommand]
    private void Stop() => cts?.Cancel();

    private void Open(string url)
    {
        if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            drivers.OpenUrl(url);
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
