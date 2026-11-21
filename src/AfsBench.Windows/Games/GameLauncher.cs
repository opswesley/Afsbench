// Adaptado de ResetExplode (MIT): GameLauncher.cs (achar o .exe principal e abrir sem privilégio de administrador).
// Mudanças: sem perfis, prioridade e plano de energia (isso fica com o modo jogo); tudo abre pelo Explorer.
using System.Diagnostics;
using System.Text.RegularExpressions;
using AfsBench.Core.Games;

namespace AfsBench.Windows.Games;

public static partial class GameLauncher
{
    private static readonly string[] IgnoredExe =
        ["unins", "crash", "redist", "vc_", "vcredist", "dxsetup", "dotnet", "easyanticheat", "beservice", "cef", "setup", "uninstall", "launcher_helper", "notification"];

    /// <summary>
    /// Abre o jogo pelo Explorer: pela loja (link steam://, epic, uplay) ou pelo .exe. O AfsBench roda como administrador
    /// e um jogo aberto direto por ele herdaria isso (atrapalha anti-cheat, overlay da Steam e o arrastar-e-soltar).
    /// Devolve null ou o motivo de não ter dado.
    /// </summary>
    public static string? Launch(LibraryGame game)
    {
        var target = game.LaunchUri ?? FindMainExe(game.InstallDir, game.Name);
        if (target is null)
            return "não achei o executável do jogo na pasta dele";
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer) { ArgumentList = { target }, UseShellExecute = false })?.Dispose();
        return null;
    }

    /// <summary>O .exe principal na pasta do jogo: nome parecido com o do jogo; senão, o maior. Pode errar.</summary>
    public static string? FindMainExe(string dir, string gameName)
    {
        try
        {
            if (!Directory.Exists(dir))
                return null;
            var exes = new DirectoryInfo(dir)
                .EnumerateFiles("*.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true })
                .Where(f => !IgnoredExe.Any(i => f.Name.Contains(i, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (exes.Count == 0)
                return null;
            var norm = NotAlnum().Replace(gameName.ToLowerInvariant(), "");
            var match = exes.Where(f =>
                {
                    var n = NotAlnum().Replace(Path.GetFileNameWithoutExtension(f.Name).ToLowerInvariant(), "");
                    return n.Length >= 3 && (norm.Contains(n) || n.Contains(norm));
                })
                .OrderByDescending(f => f.Length)
                .FirstOrDefault();
            return (match ?? exes.OrderByDescending(f => f.Length).First()).FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    [GeneratedRegex("[^a-z0-9]")]
    private static partial Regex NotAlnum();
}
