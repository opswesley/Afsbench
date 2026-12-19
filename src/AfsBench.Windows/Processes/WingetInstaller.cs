using AfsBench.Core.Programs;

namespace AfsBench.Windows.Processes;

/// <summary>Instala programas da lista fechada pelo winget (id vindo só de <see cref="Installables"/>, sem montar linha de comando).</summary>
public sealed class WingetInstaller : IProgramInstaller
{
    // 0x8A150061: o winget avisa que o programa já está instalado.
    private const int AlreadyInstalledCode = unchecked((int)0x8A150061);

    // Só o winget da pasta protegida do Windows (o atalho em %LocalAppData% qualquer programa comum pode trocar,
    // e este instalador roda como administrador).
    private static string? Exe() => AfsBench.Windows.Apps.WingetLocator.Located;

    public bool IsAvailable() => Exe() is not null;

    internal static string[] Arguments(string wingetId) =>
        ["install", "--id", wingetId, "--exact", "--source", "winget", "--silent", "--disable-interactivity",
            "--accept-package-agreements", "--accept-source-agreements"];

    public async Task<ProgramInstallResult> InstallAsync(string wingetId, CancellationToken ct)
    {
        if (Exe() is not { } exe)
            return ProgramInstallResult.WingetMissing;
        // Só ids da lista fechada: a conferência aqui é a última barreira antes de rodar o programa.
        if (!Installables.All.Any(p => p.WingetId == wingetId))
            return ProgramInstallResult.Failed;
        try
        {
            var r = await ExternalTool.RunAsync(exe, Arguments(wingetId), TimeSpan.FromMinutes(20), ct).ConfigureAwait(false);
            if (r.TimedOut)
                return ProgramInstallResult.Failed;
            return r.ExitCode switch
            {
                0 => ProgramInstallResult.Installed,
                AlreadyInstalledCode => ProgramInstallResult.AlreadyInstalled,
                _ => ProgramInstallResult.Failed,
            };
        }
        catch (OperationCanceledException)
        {
            return ProgramInstallResult.Cancelled;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return ProgramInstallResult.Failed;
        }
    }
}
