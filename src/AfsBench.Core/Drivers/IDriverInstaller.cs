namespace AfsBench.Core.Drivers;

public enum DriverInstallResult
{
    /// <summary>Instalado com sucesso (o serviço do driver existe).</summary>
    Installed,
    /// <summary>O instalador rodou mas o driver não ficou instalado (cancelado ou falhou).</summary>
    NotInstalled,
    /// <summary>O instalador encontrado não tem a assinatura oficial; não foi executado.</summary>
    InstallerRejected,
    /// <summary>Sem instalador local nem winget: abriu o site oficial.</summary>
    OpenedWebsite,
}

public interface IDriverInstaller
{
    bool IsInstalled();
    Task<DriverInstallResult> InstallAsync(CancellationToken ct);
}
