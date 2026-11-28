using System.Diagnostics;

namespace AfsBench.Windows.Drivers;

/// <summary>
/// Tudo que a aba Drivers pede ao Windows e à internet. Existe para os testes trocarem por falsos: nada de instalar driver,
/// abrir o Windows Update, copiar drivers ou abrir o navegador de verdade.
/// </summary>
public interface IDriverService
{
    IReadOnlyList<GpuDriverStatus> ReadGpus();
    BoardInfo ReadBoard();
    IReadOnlyList<DriverRow> Inventory();
    BackupInfo? LastBackup();
    Task CheckNvidiaAsync(GpuDriverStatus gpu, bool studio, CancellationToken ct);
    Task CheckAmdAsync(GpuDriverStatus gpu, CancellationToken ct);
    Task<string> DownloadAndLaunchAsync(GpuDriverStatus gpu, Action<string, double> progress, CancellationToken ct);
    Task<IReadOnlyList<WuDriver>> SearchWindowsUpdateAsync();
    Task<string> InstallWindowsUpdateAsync(IReadOnlyList<WuDriver> items, Action<string> progress, CancellationToken ct);
    Task<string> BackupAsync(Action<string> progress, CancellationToken ct);

    /// <summary>Abre um endereço https no navegador (só https).</summary>
    void OpenUrl(string url);
}

/// <summary>O jeito de verdade: chama o <see cref="DriverUpdates"/>.</summary>
public sealed class DriverService : IDriverService
{
    public IReadOnlyList<GpuDriverStatus> ReadGpus() => DriverUpdates.ReadGpus();
    public BoardInfo ReadBoard() => DriverUpdates.ReadBoard();
    public IReadOnlyList<DriverRow> Inventory() => DriverUpdates.Inventory();
    public BackupInfo? LastBackup() => DriverUpdates.LastBackup();
    public Task CheckNvidiaAsync(GpuDriverStatus gpu, bool studio, CancellationToken ct) => DriverUpdates.CheckNvidiaAsync(gpu, studio, ct);
    public Task CheckAmdAsync(GpuDriverStatus gpu, CancellationToken ct) => DriverUpdates.CheckAmdAsync(gpu, ct);
    public Task<string> DownloadAndLaunchAsync(GpuDriverStatus gpu, Action<string, double> progress, CancellationToken ct) =>
        DriverUpdates.DownloadAndLaunchAsync(gpu, progress, ct);
    public Task<IReadOnlyList<WuDriver>> SearchWindowsUpdateAsync() => DriverUpdates.SearchWindowsUpdateAsync();
    public Task<string> InstallWindowsUpdateAsync(IReadOnlyList<WuDriver> items, Action<string> progress, CancellationToken ct) => DriverUpdates.InstallWindowsUpdateAsync(items, progress, ct);
    public Task<string> BackupAsync(Action<string> progress, CancellationToken ct) => DriverUpdates.BackupAsync(progress, ct);

    /// <summary>Abre o site pelo Explorer: o navegador abre como usuário comum, não como administrador.</summary>
    public void OpenUrl(string url)
    {
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return;
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer) { ArgumentList = { url }, UseShellExecute = false })?.Dispose();
    }
}
