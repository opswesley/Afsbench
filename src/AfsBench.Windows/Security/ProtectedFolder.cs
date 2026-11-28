using System.Security.AccessControl;
using System.Security.Principal;

namespace AfsBench.Windows.Security;

/// <summary>
/// Pasta para os instaladores que o AfsBench baixa ou copia antes de executar como administrador.
/// Cada instalação ganha uma subpasta nova, com nome aleatório e permissão só para Administradores e o Windows
/// (SYSTEM): um programa sem administrador não consegue pôr nem trocar arquivos lá dentro.
/// A subpasta é apagada quando o instalador termina, e as sobras são limpas na próxima abertura do AfsBench.
/// </summary>
public static class ProtectedFolder
{
    public static string Root =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "AfsBench", "instaladores");

    /// <summary>Permissões: só Administradores e SYSTEM, sem herdar nada da pasta de cima.</summary>
    public static DirectorySecurity AdminOnly()
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        foreach (var sid in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null), FileSystemRights.FullControl,
                inherit, PropagationFlags.None, AccessControlType.Allow));
        return security;
    }

    /// <summary>Cria uma subpasta nova e protegida para uma instalação e devolve o caminho.</summary>
    public static string CreateRun()
    {
        Directory.CreateDirectory(Root);
        var run = Path.Combine(Root, Guid.NewGuid().ToString("N"));
        // Criada já com as permissões certas: não existe um instante em que ela fica aberta para outros programas.
        AdminOnly().CreateDirectory(run);
        return run;
    }

    /// <summary>Apaga a subpasta de uma instalação (sem erro se o instalador ainda estiver usando algum arquivo).</summary>
    public static void TryDelete(string runFolder)
    {
        try
        {
            if (Directory.Exists(runFolder))
                Directory.Delete(runFolder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Na abertura: apaga as sobras de instalações anteriores (e a pasta antiga, que ficava na pasta do usuário).</summary>
    public static void CleanLeftovers(params string[] oldFolders)
    {
        try
        {
            if (Directory.Exists(Root))
                foreach (var dir in Directory.GetDirectories(Root))
                    TryDelete(dir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        foreach (var old in oldFolders)
            TryDelete(old);
    }

    /// <summary>
    /// Espera o instalador fechar e apaga a subpasta dele, sem segurar quem chamou.
    /// Alguns instaladores abrem outro processo e fecham logo; o que sobrar é apagado na próxima abertura.
    /// </summary>
    public static void DeleteWhenDone(System.Diagnostics.Process? installer, string runFolder)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                if (installer is not null)
                    await installer.WaitForExitAsync();
                await Task.Delay(TimeSpan.FromSeconds(5));
            }
            catch (InvalidOperationException) { }
            finally
            {
                installer?.Dispose();
                TryDelete(runFolder);
            }
        });
    }
}
