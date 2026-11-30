using System.Diagnostics;
using System.Runtime.InteropServices;
using AfsBench.Core.RamMode;
using AfsBench.Windows.Processes;

namespace AfsBench.Windows.RamMode;

/// <summary>
/// O Explorer do Windows. <b>Fechar</b>: manda a mensagem WM_USER+436 (0x5B4) para a janela "Shell_TrayWnd", o jeito
/// oficial de "Sair do Explorer" (o mesmo de Ctrl+Shift+clique na barra de tarefas): o Winlogon não o reabre sozinho,
/// ao contrário de encerrar o processo. Se passar do tempo e ele ainda estiver rodando, só avisa; nunca encerra à força.
/// <b>Abrir</b>: o AfsBench roda como administrador e um Explorer aberto direto por ele herdaria isso (tudo que o
/// Explorer abrir viraria administrador). Por isso a abertura passa por uma tarefa agendada de uso único, nível LIMITED,
/// no nome do usuário que está na tela (descoberto pela sessão do Windows), criada, rodada e apagada na hora.
/// </summary>
public sealed partial class ExplorerShell : IRamShell
{
    /// <summary>WM_USER + 436: pede ao Explorer para sair sem ser reaberto.</summary>
    public const uint ExitExplorerMessage = 0x400 + 436;

    private const string TaskName = "AfsBench_AbrirExplorer";
    private static readonly TimeSpan ToolTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan StartWait = TimeSpan.FromSeconds(12);

    public bool IsExplorerRunning()
    {
        var session = Process.GetCurrentProcess().SessionId;
        var running = false;
        foreach (var p in Process.GetProcessesByName("explorer"))
        {
            using (p)
            {
                try { running |= p.SessionId == session; }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
        }
        return running;
    }

    public bool ExitExplorer(TimeSpan wait)
    {
        var tray = FindWindowW("Shell_TrayWnd", null);
        if (tray != 0)
            PostMessageW(tray, ExitExplorerMessage, 0, 0);
        var deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        while (IsExplorerRunning())
        {
            if (Environment.TickCount64 >= deadline)
                return false;
            Thread.Sleep(200);
        }
        return true;
    }

    public void StartExplorer()
    {
        if (IsExplorerRunning())
            return;
        var user = InteractiveUser() ?? throw new InvalidOperationException("não achei o usuário que está na tela");
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        // Uma tarefa de sobra de uma queda anterior sairia do caminho: apaga antes de criar.
        ExternalTool.Run("schtasks.exe", Delete(), ToolTimeout);
        try
        {
            var create = ExternalTool.Run("schtasks.exe", Create(user, explorer), ToolTimeout);
            if (create.ExitCode != 0)
                throw new InvalidOperationException($"o Windows recusou criar a tarefa de abertura ({Short(create)})");
            var run = ExternalTool.Run("schtasks.exe", ["/run", "/tn", TaskName], ToolTimeout);
            if (run.ExitCode != 0)
                throw new InvalidOperationException($"o Windows recusou rodar a tarefa de abertura ({Short(run)})");
            var deadline = Environment.TickCount64 + (long)StartWait.TotalMilliseconds;
            while (!IsExplorerRunning())
            {
                if (Environment.TickCount64 >= deadline)
                    throw new TimeoutException("o Explorer não apareceu em 12 segundos");
                Thread.Sleep(250);
            }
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

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowW(string? className, string? windowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("wtsapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WTSQuerySessionInformationW(nint server, int session, int infoClass, out nint buffer, out int bytes);

    [LibraryImport("wtsapi32.dll")]
    private static partial void WTSFreeMemory(nint memory);
}
