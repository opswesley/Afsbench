namespace AfsBench.Windows.Apps;

/// <summary>
/// Acha o winget.exe de verdade, dentro de C:\Program Files\WindowsApps (pasta protegida: só o Windows grava lá).
/// O atalho em %LOCALAPPDATA%\Microsoft\WindowsApps fica numa pasta do usuário, que qualquer programa sem
/// administrador consegue trocar; como o AfsBench roda como administrador, ele nunca é usado.
/// </summary>
public static class WingetLocator
{
    /// <summary>Pacote "Instalador de Aplicativo" da Microsoft (o final é o código fixo do publicador Microsoft).</summary>
    private const string PackagePattern = "Microsoft.DesktopAppInstaller_*__8wekyb3d8bbwe";

    private static readonly Lazy<string?> Cached = new(() =>
        Find(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps")));

    /// <summary>Caminho do winget.exe protegido, ou null se não houver (o Windows sem o Instalador de Aplicativo).</summary>
    public static string? Located => Cached.Value;

    /// <summary>Entre as versões instaladas do pacote, a mais nova que tem o winget.exe.</summary>
    public static string? Find(string windowsAppsDir)
    {
        try
        {
            if (!Directory.Exists(windowsAppsDir))
                return null;
            return Directory.GetDirectories(windowsAppsDir, PackagePattern)
                .Select(dir => (Dir: dir, Version: VersionOf(Path.GetFileName(dir))))
                .Where(p => p.Version is not null && File.Exists(Path.Combine(p.Dir, "winget.exe")))
                .OrderByDescending(p => p.Version)
                .Select(p => Path.Combine(p.Dir, "winget.exe"))
                .FirstOrDefault();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    // "Microsoft.DesktopAppInstaller_1.24.25200.0_x64__8wekyb3d8bbwe" -> 1.24.25200.0
    private static Version? VersionOf(string folderName)
    {
        var parts = folderName.Split('_');
        return parts.Length >= 2 && Version.TryParse(parts[1], out var v) ? v : null;
    }
}
