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
        // A pasta de cima e a raiz também ficam só com administrador: senão um programa comum poderia criá-las antes
        // e trocar a pasta de execução entre a criação e o uso.
        Secure(Path.GetDirectoryName(Root)!);
        Secure(Root);
        var run = Path.Combine(Root, Guid.NewGuid().ToString("N"));
        // Criada já com as permissões certas: não existe um instante em que ela fica aberta para outros programas.
        AdminOnly().CreateDirectory(run);
        return run;
    }

    /// <summary>Cria a pasta já protegida; se ela já existia, toma a posse e troca as permissões. Atalho de pasta é recusado.</summary>
    private static void Secure(string path)
    {
        var dir = new DirectoryInfo(path);
        if (!dir.Exists)
            AdminOnly().CreateDirectory(path);
        dir.Refresh();
        if (IsLink(path))
            throw new IOException($"a pasta {path} é um atalho para outro lugar e não é segura para instalar");
        var security = AdminOnly();
        security.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
        dir.SetAccessControl(security);
    }

    private static bool IsLink(string path)
    {
        var dir = new DirectoryInfo(path);
        return dir.Exists && dir.Attributes.HasFlag(FileAttributes.ReparsePoint);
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
            // Atalho de pasta no lugar da nossa: apagar "as sobras" apagaria pastas de outro lugar, como administrador.
            if (Directory.Exists(Root) && !IsLink(Root) && !IsLink(Path.GetDirectoryName(Root)!))
                foreach (var dir in Directory.GetDirectories(Root))
                    if (!HoldsBackup(dir))
                        TryDelete(dir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        foreach (var old in oldFolders)
            TryDelete(old);
    }

    /// <summary>A subpasta guarda a cópia de segurança de uma atualização que falhou? Então a limpeza não apaga.</summary>
    public static bool HoldsBackup(string runFolder) =>
        File.Exists(Path.Combine(runFolder, "AfsBench-atualizacao", AfsBench.Core.Updates.UpdateInstaller.KeepBackupMarker));

    /// <summary>
    /// Espera o instalador fechar e apaga a subpasta dele, sem segurar quem chamou.
    /// Alguns instaladores abrem outro processo e fecham logo; o que sobrar é apagado na próxima abertura.
    /// </summary>
    public static void DeleteWhenDone(System.Diagnostics.Process? installer, string runFolder)
    {
        // Sem processo para esperar, a instalação pode ainda estar extraindo: a limpeza da próxima abertura resolve.
        if (installer is null)
            return;
        _ = Task.Run(async () =>
        {
            try
            {
                await installer.WaitForExitAsync();
                await Task.Delay(TimeSpan.FromSeconds(5));
            }
            catch (InvalidOperationException) { }
            finally
            {
                installer.Dispose();
                TryDelete(runFolder);
            }
        });
    }
}
