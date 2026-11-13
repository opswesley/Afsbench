using System.Diagnostics;
using AfsBench.Core.Drivers;
using AfsBench.Windows.Sensors;
using Microsoft.Extensions.Logging;

namespace AfsBench.Windows.Drivers;

public enum InstallSource { Bundled, Winget, Website, Rejected }

/// <summary>
/// Instala o driver PawnIO (necessário para temperatura da CPU e sensores da placa-mãe).
/// Ordem: instalador oficial na pasta do programa (conferindo a assinatura) → winget → site oficial.
/// O instalador abre a própria janela; nada é instalado escondido.
/// </summary>
public sealed class PawnIoInstaller(string appDirectory, ILogger<PawnIoInstaller> log) : IDriverInstaller
{
    public const string BundledRelativePath = @"drivers\PawnIO_setup.exe";
    public const string OfficialPublisher = "namazso.eu";
    public const string WebsiteUrl = "https://pawnio.eu/";

    public bool IsInstalled() => LhmSensorProvider.IsPawnIoInstalled();

    public static InstallSource ChooseSource(bool bundledExists, bool bundledTrusted, bool wingetAvailable) =>
        bundledExists ? (bundledTrusted ? InstallSource.Bundled : InstallSource.Rejected)
        : wingetAvailable ? InstallSource.Winget
        : InstallSource.Website;

    public async Task<DriverInstallResult> InstallAsync(CancellationToken ct)
    {
        var bundled = Path.Combine(appDirectory, BundledRelativePath);
        var exists = File.Exists(bundled);
        var source = ChooseSource(exists, exists && AuthenticodeVerifier.IsSignedBy(bundled, OfficialPublisher), WingetPath() is not null);
        log.LogInformation("Instalação do PawnIO pela fonte {Source}", source);

        switch (source)
        {
            case InstallSource.Rejected:
                log.LogWarning("Instalador do PawnIO na pasta do programa sem assinatura oficial; não executado");
                return DriverInstallResult.InstallerRejected;
            case InstallSource.Website:
                Process.Start(new ProcessStartInfo(WebsiteUrl) { UseShellExecute = true });
                return DriverInstallResult.OpenedWebsite;
            case InstallSource.Bundled:
                await RunAsync(new ProcessStartInfo(bundled) { UseShellExecute = true }, ct);
                break;
            case InstallSource.Winget:
                await RunAsync(new ProcessStartInfo(WingetPath()!,
                    "install --id namazso.PawnIO --exact --source winget --accept-package-agreements --accept-source-agreements")
                    { UseShellExecute = false, CreateNoWindow = false }, ct);
                break;
        }

        return IsInstalled() ? DriverInstallResult.Installed : DriverInstallResult.NotInstalled;
    }

    private static async Task RunAsync(ProcessStartInfo info, CancellationToken ct)
    {
        using var process = Process.Start(info);
        if (process is not null)
            await process.WaitForExitAsync(ct);
    }

    // Caminho absoluto do winget da Microsoft (não confia no PATH, já que o programa roda como administrador).
    private static string? WingetPath()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", "winget.exe");
        return File.Exists(path) ? path : null;
    }
}
