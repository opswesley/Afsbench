using System.Diagnostics;
using System.Runtime.InteropServices;
using AfsBench.Core.RamMode;
using AfsBench.Windows.Processes;
using Microsoft.Win32;

namespace AfsBench.Windows.RamMode;

/// <summary>
/// O Explorer do Windows. Quem conta é a <b>barra de tarefas</b> (janela "Shell_TrayWnd"), não o processo explorer.exe:
/// depois de sair, o processo pode continuar vivo segurando janelas de pasta, e isso não é a barra.
/// <b>Fechar</b>: manda WM_USER+436 (0x5B4) para a barra, o jeito oficial de "Sair do Explorer" (o mesmo de
/// Ctrl+Shift+clique na barra de tarefas): o Winlogon não a reabre sozinho, ao contrário de encerrar o processo.
/// <b>Abrir o Explorer</b>: como o Gerenciador de Tarefas faz (o próprio explorer.exe se reabre sem administrador; ver
/// <see cref="StartExplorer"/>), com uma tarefa agendada LIMITED de reserva. <b>Abrir outros programas</b> (o navegador):
/// com a identidade de um processo do Windows que sempre roda como o usuário da tela (sihost), sem administrador.
/// </summary>
public sealed partial class ExplorerShell : IRamShell
{
    /// <summary>WM_USER + 436: pede ao Explorer para sair sem ser reaberto.</summary>
    public const uint ExitExplorerMessage = 0x400 + 436;

    private const string TaskName = "AfsBench_AbrirExplorer";
    private static readonly TimeSpan ToolTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan StartWait = TimeSpan.FromSeconds(12);

    /// <summary>Processos do Windows que rodam como o usuário da tela, sem administrador (de quem a identidade é emprestada).</summary>
    private static readonly string[] UserProcesses = ["sihost", "ctfmon", "RuntimeBroker", "taskhostw", "TextInputHost"];

    private static string ExplorerPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    public bool IsExplorerRunning() => FindWindowW("Shell_TrayWnd", null) != 0;

    public bool ExitExplorer(TimeSpan wait, bool closeAll = false)
    {
        var tray = FindWindowW("Shell_TrayWnd", null);
        if (tray == 0)
            return true;
        GetWindowThreadProcessId(tray, out var shellPid);
        PostMessageW(tray, ExitExplorerMessage, 0, 0);
        if (WaitTrayGone(wait))
        {
            EndOldShell((int)shellPid);
            return !closeAll || EndAllExplorers();
        }
        // Barra travada (não responde nem ao pedido de sair): encerra o processo dela. O Windows reabre um Explorer
        // novo e funcionando sozinho nesse caso, que é o que o "Recarregar" quer.
        if (IsHungAppWindow(tray) && GetWindowThreadProcessId(tray, out var pid) != 0 && pid != 0)
        {
            try
            {
                using var p = Process.GetProcessById((int)pid);
                p.Kill();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
            // Modo RAM: as pastas abertas rodam em outros processos e também têm de fechar.
            if (closeAll)
                return EndAllExplorers() && WaitTrayGone(TimeSpan.FromSeconds(3));
            return WaitTrayGone(TimeSpan.FromSeconds(3)) || FindWindowW("Shell_TrayWnd", null) != tray;
        }
        return false;
    }

    /// <summary>
    /// Depois de "Sair do Explorer" a barra some, mas o processo da barra antiga pode continuar vivo sem pasta nenhuma
    /// aberta, só com janelas internas do Windows. Visto no PC do Lucas em 02/12: esse processo "fantasma" fazia a barra
    /// nova travar, e só funcionava fechando os dois. Se ele não sair sozinho em 3 s e não tiver uma pasta aberta, é
    /// encerrado (ele já saiu do papel de barra, então o Windows não o reabre).
    /// </summary>
    private static void EndOldShell(int pid)
    {
        if (pid == 0)
            return;
        try
        {
            using var p = Process.GetProcessById(pid);
            if (p.WaitForExit(3000) || FolderWindowOwners().Contains(pid))
                return;
            p.Kill();
            p.WaitForExit(3000);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    /// <summary>
    /// Modo RAM ligando: fecha todo explorer.exe que sobrou na sessão (pastas abertas também; a barra já saiu, então o
    /// Windows não reabre nenhum) e confere que não ficou nenhum. true se não sobrou nenhum.
    /// </summary>
    private static bool EndAllExplorers()
    {
        var session = Process.GetCurrentProcess().SessionId;
        var deadline = Environment.TickCount64 + 5000;
        while (true)
        {
            var left = 0;
            foreach (var p in Process.GetProcessesByName("explorer"))
            {
                using (p)
                {
                    try
                    {
                        if (p.SessionId != session)
                            continue;
                        left++;
                        p.Kill();
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
            }
            if (left == 0)
                return true;
            if (Environment.TickCount64 >= deadline)
                return false;
            Thread.Sleep(300);
        }
    }

    private bool WaitTrayGone(TimeSpan wait)
    {
        var deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        while (IsExplorerRunning())
        {
            if (Environment.TickCount64 >= deadline)
                return false;
            Thread.Sleep(200);
        }
        return true;
    }

    /// <summary>
    /// Abre o Explorer do mesmo jeito que o Gerenciador de Tarefas ("Executar nova tarefa > explorer"): o explorer.exe,
    /// quando percebe que foi aberto por um programa administrador e não há barra de tarefas, se reabre sozinho como
    /// usuário comum, pelo caminho do próprio Windows (conferido no PC do Lucas em 30/11: o Explorer que funcionou ficou
    /// sem administrador e o processo que o abriu sumiu). Abrir com a identidade emprestada do sihost criava um Explorer
    /// com a área de trabalho mas com a barra do Windows 11 travada, por isso não é usado para o Explorer.
    /// </summary>
    public void StartExplorer()
    {
        if (IsExplorerRunning())
            return;
        // Sem barra na tela, qualquer explorer.exe que sobrou atrapalha a barra nova: o "fantasma" da barra antiga a deixa
        // travada (visto no PC do Lucas em 02/12) e uma janela de pasta viva faz o Windows abrir só uma pasta em vez da
        // barra. Fecha todos antes de abrir (sem barra, o Windows não reabre nenhum sozinho).
        EndAllExplorers();
        using (Process.Start(new ProcessStartInfo(ExplorerPath)
               {
                   UseShellExecute = false,
                   WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
               }))
        { }
        if (!WaitForTray())
        {
            // A barra não apareceu: tenta pela tarefa agendada (nível LIMITED) antes de desistir.
            StartByTask(ExplorerPath);
            if (!WaitForTray())
                throw new TimeoutException("a barra de tarefas não apareceu em 12 segundos");
        }
        CloseEmptyLeftovers(shellPid: -1, settle: true);
    }

    /// <summary>
    /// Explorer que sobrou rodando por trás sem pasta aberta (o da barra antiga, ou o que abriu o novo e ficou parado):
    /// gasta memória, aparece em dobro no Gerenciador de Tarefas e pode travar a barra nova. Encerra esses; o da barra
    /// de agora e qualquer um com uma pasta aberta ficam. Janelas internas do Windows (como a ThumbnailDeviceHelperWnd,
    /// que conta como "visível") não seguram o processo.
    /// </summary>
    private static void CloseEmptyLeftovers(int shellPid, bool settle)
    {
        if (settle)
            Thread.Sleep(1500); // o que abriu o novo costuma sair sozinho logo depois
        // -1: o processo da barra que está na tela agora (fica); 0: não há barra, nenhum fica por ser a barra.
        if (shellPid < 0)
        {
            var tray = FindWindowW("Shell_TrayWnd", null);
            if (tray == 0 || GetWindowThreadProcessId(tray, out var trayPid) == 0)
                return;
            shellPid = (int)trayPid;
        }
        var session = Process.GetCurrentProcess().SessionId;
        var withFolders = FolderWindowOwners();
        foreach (var p in Process.GetProcessesByName("explorer"))
        {
            using (p)
            {
                try
                {
                    if (p.Id == shellPid || p.SessionId != session || withFolders.Contains(p.Id))
                        continue;
                    p.Kill();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
        }
    }

    /// <summary>Processos com uma pasta do Explorer aberta (janela "CabinetWClass", a do Explorador de Arquivos).</summary>
    private static HashSet<int> FolderWindowOwners()
    {
        var owners = new HashSet<int>();
        var name = new System.Text.StringBuilder(64);
        EnumWindows((window, _) =>
        {
            name.Clear();
            if (GetClassNameW(window, name, name.Capacity) > 0 && name.ToString() == "CabinetWClass"
                && GetWindowThreadProcessId(window, out var pid) != 0)
                owners.Add((int)pid);
            return true;
        }, 0);
        return owners;
    }

    private bool WaitForTray()
    {
        var deadline = Environment.TickCount64 + (long)StartWait.TotalMilliseconds;
        while (!IsExplorerRunning())
        {
            if (Environment.TickCount64 >= deadline)
                return false;
            Thread.Sleep(250);
        }
        return true;
    }

    /// <summary>
    /// Abre uma pasta ("shell:Personal" = Documentos) pelo explorer.exe, como o Gerenciador de Tarefas faria: o Explorer
    /// se ajeita sozinho para rodar sem administrador. Com a barra fechada, o Windows às vezes traz a barra junto.
    /// </summary>
    public void OpenFolder(string shellPath)
    {
        var psi = new ProcessStartInfo(ExplorerPath)
        {
            UseShellExecute = false,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        };
        psi.ArgumentList.Add(shellPath);
        using (Process.Start(psi)) { }
    }

    // ---------------- Regra do Windows que reabre o Explorer (AutoRestartShell) ----------------

    private const string WinlogonKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon";

    public int? ReadAutoRestart()
    {
        using var key = Registry.LocalMachine.OpenSubKey(WinlogonKey)
            ?? throw new InvalidOperationException("não achei a configuração do Winlogon");
        return key.GetValue("AutoRestartShell") is int v ? v : null;
    }

    public int? HoldAutoRestart()
    {
        using var key = Registry.LocalMachine.OpenSubKey(WinlogonKey, writable: true)
            ?? throw new InvalidOperationException("não achei a configuração do Winlogon");
        var previous = key.GetValue("AutoRestartShell") is int v ? v : (int?)null;
        key.SetValue("AutoRestartShell", 0, RegistryValueKind.DWord);
        return previous;
    }

    public void RestoreAutoRestart(int? previous)
    {
        using var key = Registry.LocalMachine.OpenSubKey(WinlogonKey, writable: true)
            ?? throw new InvalidOperationException("não achei a configuração do Winlogon");
        if (previous is { } v)
            key.SetValue("AutoRestartShell", v, RegistryValueKind.DWord);
        else
            key.DeleteValue("AutoRestartShell", throwOnMissingValue: false);
    }

    // ---------------- Abrir como o usuário da tela (sem administrador) ----------------

    public void StartAsUser(string exePath)
    {
        var session = Process.GetCurrentProcess().SessionId;
        var token = UserToken(session) ?? throw new InvalidOperationException("não achei um processo do Windows rodando como você");
        try
        {
            var si = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>(), lpDesktop = @"winsta0\default" };
            // A linha de comando tem de ser um buffer que a função pode alterar (não uma string fixa do .NET).
            var cmd = new System.Text.StringBuilder($"\"{exePath}\"");
            if (!CreateProcessWithTokenW(token, 0, null, cmd, 0, 0, Path.GetDirectoryName(exePath), ref si, out var pi))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            CloseHandle(pi.hThread);
            CloseHandle(pi.hProcess);
        }
        finally
        {
            CloseHandle(token);
        }
    }

    /// <summary>Cópia da identidade de um processo do usuário da tela que NÃO é administrador; null se nenhum servir.</summary>
    private static nint? UserToken(int session)
    {
        foreach (var name in UserProcesses)
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                using (p)
                {
                    try
                    {
                        if (p.SessionId != session)
                            continue;
                        var process = OpenProcess(ProcessQueryLimitedInformation, false, p.Id);
                        if (process == 0)
                            continue;
                        try
                        {
                            if (!OpenProcessToken(process, TokenDuplicate | TokenQuery | TokenAssignPrimary, out var token))
                                continue;
                            try
                            {
                                if (IsElevated(token))
                                    continue;
                                if (DuplicateTokenEx(token, TokenQuery | TokenDuplicate | TokenAssignPrimary | TokenAdjustDefault | TokenAdjustSessionId,
                                        0, SecurityImpersonation, TokenPrimary, out var primary))
                                    return primary;
                            }
                            finally { CloseHandle(token); }
                        }
                        finally { CloseHandle(process); }
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
            }
        }
        return null;
    }

    private static bool IsElevated(nint token)
    {
        var size = sizeof(int);
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            return GetTokenInformation(token, TokenElevationClass, buffer, size, out _) && Marshal.ReadInt32(buffer) != 0;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    // ---------------- Navegador padrão ----------------

    public string? DefaultBrowser()
    {
        foreach (var scheme in new[] { "https", "http" })
        {
            using var choice = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\{scheme}\UserChoice");
            if (choice?.GetValue("ProgId") is not string progId || progId.Length == 0)
                continue;
            using var command = Registry.ClassesRoot.OpenSubKey($@"{progId}\shell\open\command");
            if (ExeFromCommand(command?.GetValue(null) as string) is { } exe && File.Exists(exe))
                return exe;
        }
        return null;
    }

    /// <summary>O .exe de uma linha de comando do registro ("\"C:\...\chrome.exe\" --single-argument %1" vira o caminho).</summary>
    public static string? ExeFromCommand(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return null;
        var c = Environment.ExpandEnvironmentVariables(command.Trim());
        if (c.StartsWith('"'))
        {
            var end = c.IndexOf('"', 1);
            return end > 1 ? c[1..end] : null;
        }
        var exe = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe > 0 ? c[..(exe + 4)] : null;
    }

    // ---------------- Plano B: tarefa agendada (LIMITED, no nome do usuário da tela) ----------------

    private static void StartByTask(string exePath)
    {
        var user = InteractiveUser() ?? throw new InvalidOperationException("não achei o usuário que está na tela");
        // Uma tarefa de sobra de uma queda anterior sairia do caminho: apaga antes de criar.
        ExternalTool.Run("schtasks.exe", Delete(), ToolTimeout);
        try
        {
            var create = ExternalTool.Run("schtasks.exe", Create(user, exePath), ToolTimeout);
            if (create.ExitCode != 0)
                throw new InvalidOperationException($"o Windows recusou criar a tarefa de abertura ({Short(create)})");
            var run = ExternalTool.Run("schtasks.exe", ["/run", "/tn", TaskName], ToolTimeout);
            if (run.ExitCode != 0)
                throw new InvalidOperationException($"o Windows recusou rodar a tarefa de abertura ({Short(run)})");
            Thread.Sleep(1500);
        }
        finally
        {
            ExternalTool.Run("schtasks.exe", Delete(), ToolTimeout);
        }
    }

    public static string[] Create(string user, string explorerPath) =>
        ["/create", "/tn", TaskName, "/tr", explorerPath, "/sc", "once", "/st", "00:00", "/it", "/rl", "LIMITED", "/ru", user, "/f"];

    private static string[] Delete() => ["/delete", "/tn", TaskName, "/f"];

    private static string Short(ToolResult r) =>
        r.TimedOut ? "demorou demais" : r.Output.Trim().Split('\n').FirstOrDefault()?.Trim() is { Length: > 0 } line ? line : $"código {r.ExitCode}";

    /// <summary>"DOMINIO\usuario" de quem está logado na sessão do AfsBench (não o administrador que eventualmente elevou o programa).</summary>
    private static string? InteractiveUser()
    {
        var session = Process.GetCurrentProcess().SessionId;
        var name = Query(session, WtsUserName);
        var domain = Query(session, WtsDomainName);
        if (!string.IsNullOrEmpty(name))
            return string.IsNullOrEmpty(domain) ? name : domain + "\\" + name;
        return System.Security.Principal.WindowsIdentity.GetCurrent().Name;
    }

    private const int WtsUserName = 5, WtsDomainName = 7;

    private static string? Query(int session, int infoClass)
    {
        if (!WTSQuerySessionInformationW(0, session, infoClass, out var buffer, out _))
            return null;
        try { return Marshal.PtrToStringUni(buffer); }
        finally { WTSFreeMemory(buffer); }
    }

    // ---------------- Win32 ----------------

    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenAssignPrimary = 0x1, TokenDuplicate = 0x2, TokenQuery = 0x8, TokenAdjustDefault = 0x80, TokenAdjustSessionId = 0x100;
    private const int SecurityImpersonation = 2, TokenPrimary = 1, TokenElevationClass = 20;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb;
        public string? lpReserved, lpDesktop, lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public nint lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public nint hProcess, hThread;
        public int dwProcessId, dwThreadId;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowW(string? className, string? windowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsHungAppWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    private delegate bool EnumWindowsProc(nint window, nint param);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint param);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint window, System.Text.StringBuilder className, int maxCount);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint access, out nint token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateTokenEx(nint token, uint access, nint attributes, int impersonation, int type, out nint newToken);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetTokenInformation(nint token, int infoClass, nint info, int length, out int returned);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessWithTokenW(nint token, int logonFlags, string? application, System.Text.StringBuilder commandLine,
        int creationFlags, nint environment, string? currentDirectory, ref StartupInfo startupInfo, out ProcessInformation processInfo);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("wtsapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WTSQuerySessionInformationW(nint server, int session, int infoClass, out nint buffer, out int bytes);

    [LibraryImport("wtsapi32.dll")]
    private static partial void WTSFreeMemory(nint memory);
}
