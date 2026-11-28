// Adaptado de ResetExplode (MIT): StartupManager.cs (listar e ativar/desativar).
// Mudanças: sem "remover" (só ligar e desligar, igual ao Gerenciador de Tarefas, sempre dá para voltar), itens do
// Windows e do antivírus travados, raízes do registro e pastas trocáveis nos testes.
using System.Diagnostics;
using Microsoft.Win32;

namespace AfsBench.Windows.Optimization;

/// <summary>Programa que abre junto com o Windows.</summary>
/// <param name="Kind">"Run", "Run32" ou "StartupFolder" (nome da chave StartupApproved).</param>
/// <param name="ApprovedName">Nome do valor em StartupApproved (o nome da entrada, ou o arquivo do atalho).</param>
/// <param name="Locked">Do Windows ou do antivírus: aparece, mas não dá para desligar por aqui.</param>
public sealed record StartupProgram(string Name, string Source, string Detail, bool Machine, string Kind, string ApprovedName,
    bool Enabled, bool Locked, bool FileMissing);

/// <summary>
/// Lista os programas de inicialização (chaves Run do usuário e do computador, e pastas Inicializar) e liga ou desliga
/// cada um pelas chaves StartupApproved, as mesmas que o Gerenciador de Tarefas usa: a entrada não é apagada, só fica
/// marcada como desativada, e vale a partir da próxima vez que o PC ligar.
/// </summary>
public sealed class StartupPrograms
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    /// <summary>Do Windows ou do antivírus: nunca desligar por aqui.</summary>
    private static readonly HashSet<string> LockedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "SecurityHealth", "WindowsDefender", "Windows Defender", "ctfmon", "OneDriveSetup",
    };

    private readonly RegistryKey user, machine64, machine32;
    private readonly string? userFolder, commonFolder;

    public StartupPrograms() : this(Registry.CurrentUser,
        RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64),
        RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32),
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup))
    {
    }

    /// <summary>Raízes e pastas trocáveis: os testes usam uma chave e pastas próprias, nunca as de verdade.</summary>
    public StartupPrograms(RegistryKey user, RegistryKey machine64, RegistryKey machine32, string? userFolder, string? commonFolder)
    {
        this.user = user;
        this.machine64 = machine64;
        this.machine32 = machine32;
        this.userFolder = userFolder;
        this.commonFolder = commonFolder;
    }

    public IReadOnlyList<StartupProgram> List()
    {
        var list = new List<StartupProgram>();
        ReadRun(list, user, "Run", machine: false, "Registro do usuário");
        ReadRun(list, machine64, "Run", machine: true, "Registro de todos os usuários");
        ReadRun(list, machine32, "Run32", machine: true, "Registro de todos os usuários (32 bits)");
        ReadFolder(list, userFolder, machine: false, "Pasta Inicializar do usuário");
        ReadFolder(list, commonFolder, machine: true, "Pasta Inicializar de todos os usuários");
        return [.. list.OrderBy(p => p.Locked).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Liga ou desliga (como o Gerenciador de Tarefas). Itens travados são recusados.</summary>
    public void SetEnabled(StartupProgram p, bool enabled)
    {
        if (p.Locked)
            throw new InvalidOperationException("Este item é do Windows ou do antivírus e não é desligado pelo AfsBench.");
        // 12 bytes: 02 = ligado, 03 = desligado; ao desligar, o Windows guarda a data (FILETIME) a partir do byte 4.
        var data = new byte[12];
        data[0] = enabled ? (byte)2 : (byte)3;
        if (!enabled)
            BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(data, 4);
        using var key = (p.Machine ? machine64 : user).CreateSubKey(ApprovedPath + p.Kind, writable: true);
        key.SetValue(p.ApprovedName, data, RegistryValueKind.Binary);
    }

    private void ReadRun(List<StartupProgram> list, RegistryKey root, string kind, bool machine, string source)
    {
        try
        {
            using var key = root.OpenSubKey(RunPath);
            if (key is null)
                return;
            foreach (var name in key.GetValueNames())
            {
                if (string.IsNullOrEmpty(name))
                    continue;
                var command = key.GetValue(name)?.ToString() ?? "";
                var exe = ExeFromCommand(command);
                var found = ResolveExecutable(command);
                list.Add(new StartupProgram(name, source, Describe(exe, found), machine, kind, name, IsApproved(machine, kind, name),
                    IsLocked(name, found ?? exe), exe is not null && found is null));
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }

    private void ReadFolder(List<StartupProgram> list, string? folder, bool machine, string source)
    {
        try
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return;
            foreach (var file in Directory.GetFiles(folder))
            {
                var fileName = Path.GetFileName(file);
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                    continue;
                var name = Path.GetFileNameWithoutExtension(fileName);
                list.Add(new StartupProgram(name, source, "Atalho na pasta Inicializar", machine, "StartupFolder", fileName,
                    IsApproved(machine, "StartupFolder", fileName), IsLocked(name, null), false));
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { }
    }

    private bool IsApproved(bool machine, string kind, string name)
    {
        try
        {
            using var key = (machine ? machine64 : user).OpenSubKey(ApprovedPath + kind);
            // Sem valor = ligado; byte 0 ímpar (03, 07) = desligado.
            return key?.GetValue(name) is not byte[] { Length: > 0 } b || (b[0] & 1) == 0;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return true;
        }
    }

    private static bool IsLocked(string name, string? exe) =>
        LockedNames.Contains(name)
        || (exe is not null && exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase));

    private static string Describe(string? exe, string? found)
    {
        if (exe is null)
            return "";
        if (found is null)
            return "O programa não existe mais nesse lugar";
        try
        {
            var v = FileVersionInfo.GetVersionInfo(found);
            return string.Join(" · ", new[] { v.FileDescription, v.CompanyName }.Where(s => !string.IsNullOrWhiteSpace(s)));
        }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
            return "";
        }
    }

    private static readonly string[] Extensions = [".exe", ".com", ".bat", ".cmd", ".lnk", ".msc", ".cpl"];

    /// <summary>
    /// O executável de uma linha de comando ("C:\x\a.exe" -min vira C:\x\a.exe). Não confere se existe: só separa o
    /// programa dos argumentos, depois de expandir variáveis (%ProgramFiles%) e tirar o prefixo \??\ do registro.
    /// </summary>
    public static string? ExeFromCommand(string command)
    {
        var cmd = Normalize(command);
        if (cmd.Length == 0)
            return null;
        if (cmd[0] == '"')
        {
            var end = cmd.IndexOf('"', 1);
            return end > 1 ? cmd[1..end] : null;
        }
        var exe = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe > 0 ? cmd[..(exe + 4)] : cmd.Split(' ')[0];
    }

    private static string Normalize(string command)
    {
        var cmd = Environment.ExpandEnvironmentVariables(command.Trim());
        return cmd.StartsWith(@"\??\", StringComparison.Ordinal) ? cmd[4..] : cmd;
    }

    /// <summary>
    /// Acha o arquivo que a linha de comando abre de verdade, ou null se não existe. Cobre o que o registro traz de
    /// verdade: caminho sem aspas com espaços e argumentos, nome solto (rundll32.exe, sem pasta, procurado na pasta do
    /// Windows e no PATH) e nome sem extensão.
    /// </summary>
    public static string? ResolveExecutable(string command)
    {
        var exe = ExeFromCommand(command);
        if (exe is null)
            return null;
        if (TryFind(exe) is { } found)
            return found;
        // Sem aspas e sem ".exe" no meio (um .bat, por exemplo): testa o começo da linha, palavra por palavra.
        var cmd = Normalize(command);
        if (cmd.Length > 0 && cmd[0] != '"')
        {
            for (var i = cmd.IndexOf(' '); i > 0; i = cmd.IndexOf(' ', i + 1))
                if (TryFind(cmd[..i]) is { } f)
                    return f;
        }
        return null;
    }

    private static string? TryFind(string path)
    {
        path = path.Trim();
        if (path.Length == 0)
            return null;
        try
        {
            if (Path.IsPathRooted(path))
                return Candidates(path).FirstOrDefault(File.Exists);
            // Nome solto: o Windows procura na pasta do sistema, na do Windows e no PATH.
            var dirs = new List<string> { Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows) };
            dirs.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
            foreach (var dir in dirs)
            {
                try
                {
                    if (Candidates(Path.Combine(dir.Trim('"'), path)).FirstOrDefault(File.Exists) is { } hit)
                        return hit;
                }
                catch (ArgumentException) { }
            }
        }
        catch (ArgumentException) { }
        return null;
    }

    private static IEnumerable<string> Candidates(string path)
    {
        yield return path;
        if (Path.GetExtension(path).Length == 0)
            foreach (var ext in Extensions)
                yield return path + ext;
    }
}
