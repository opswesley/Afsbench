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
        // A pasta do programa pode estar em Downloads ou na Área de Trabalho, onde qualquer programa grava. Por isso o
        // instalador é copiado para uma pasta só de administrador, travado, conferido lá e executado de lá.
        string? runFolder = null;
        FileStream? locked = null;
        try
        {
            string? copy = null;
            if (exists)
            {
                runFolder = AfsBench.Windows.Security.ProtectedFolder.CreateRun();
                copy = Path.Combine(runFolder, Path.GetFileName(bundled));
                File.Copy(bundled, copy);
                locked = new FileStream(copy, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
            var source = ChooseSource(exists, copy is not null && AuthenticodeVerifier.IsSignedBy(copy, OfficialPublisher), WingetPath() is not null);
            log.LogInformation("Instalação do PawnIO pela fonte {Source}", source);

            switch (source)
            {
                case InstallSource.Rejected:
                    log.LogWarning("Instalador do PawnIO na pasta do programa sem assinatura oficial; não executado");
                    return DriverInstallResult.InstallerRejected;
                case InstallSource.Website:
                    // Pelo Explorer: o navegador não herda o administrador.
                    var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    Process.Start(new ProcessStartInfo(explorer) { ArgumentList = { WebsiteUrl }, UseShellExecute = false })?.Dispose();
                    return DriverInstallResult.OpenedWebsite;
                case InstallSource.Bundled:
                    // Sem processo para esperar, a pasta fica: apagar agora poderia cortar a instalação no meio.
                    if (!await RunAsync(new ProcessStartInfo(copy!) { UseShellExecute = true, WorkingDirectory = runFolder }, ct))
                        runFolder = null;
                    break;
                case InstallSource.Winget:
                    await RunAsync(new ProcessStartInfo(WingetPath()!,
                        "install --id namazso.PawnIO --exact --source winget --accept-package-agreements --accept-source-agreements")
                        { UseShellExecute = false, CreateNoWindow = false }, ct);
                    break;
            }

            return IsInstalled() ? DriverInstallResult.Installed : DriverInstallResult.NotInstalled;
        }
        finally
        {
            // A cópia sai junto com a instalação: o original continua na pasta do programa para a próxima vez.
            locked?.Dispose();
            if (runFolder is not null)
                AfsBench.Windows.Security.ProtectedFolder.TryDelete(runFolder);
        }
    }

    /// <returns>false quando o Windows não devolveu o processo para esperar.</returns>
    private static async Task<bool> RunAsync(ProcessStartInfo info, CancellationToken ct)
    {
        using var process = Process.Start(info);
        if (process is null)
            return false;
        await process.WaitForExitAsync(ct);
        return true;
    }

    // O winget da pasta protegida do Windows (nem PATH nem o atalho da pasta do usuário, já que roda como administrador).
    private static string? WingetPath() => AfsBench.Windows.Apps.WingetLocator.Located;
}
