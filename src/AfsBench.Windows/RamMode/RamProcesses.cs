using System.ComponentModel;
using System.Diagnostics;
using AfsBench.Core.Optimization;
using AfsBench.Core.RamMode;
using AfsBench.Windows.Optimization;

namespace AfsBench.Windows.RamMode;

/// <summary>
/// Os processos do PC para o Modo RAM. Fechar: pede com CloseMainWindow, espera um pouco e só então encerra o que sobrou
/// (o dono pediu parada total, então vale encerrar à força). Mesmas regras do <see cref="BackgroundApps"/>: só a sessão do
/// AfsBench e só o mesmo arquivo (um "Update.exe" de outra pasta é outro programa).
/// Encerra processo por processo, <b>sem</b> a árvore inteira: um launcher (Steam, Rockstar) é pai do jogo aberto, e
/// matar a árvore derrubaria o jogo que o modo existe para proteger.
/// </summary>
public sealed class RamProcesses : IRamProcesses
{
    private static readonly TimeSpan KillWait = TimeSpan.FromSeconds(2);
    private static readonly string WindowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    public int CurrentSessionId { get; } = Process.GetCurrentProcess().SessionId;

    public int OwnProcessId => Environment.ProcessId;

    public IReadOnlyList<RamProcess> Snapshot()
    {
        var list = new List<RamProcess>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    var path = SafePath(p);
                    var inWindows = path is not null && IsInsideWindows(path);
                    long memory;
                    try { memory = p.WorkingSet64; }
                    catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { memory = 0; }
                    list.Add(new RamProcess(p.Id, p.ProcessName, path, SafeSession(p), inWindows, SafeHasWindow(p), memory));
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { /* saiu no meio da leitura */ }
            }
        }
        return list;
    }

    /// <summary>Programa que o Modo RAM nunca fecha, pelo nome ou pela pasta (as mesmas regras do plano).</summary>
    public static bool IsNeverClosed(string name, string? path) =>
        RamModeRules.Normalize(name).Equals("AfsBench", StringComparison.OrdinalIgnoreCase)
        || RamModeRules.KeepReason(name) is not null
        || RamModeRules.KeepReasonForPath(path) is not null
        || (path is not null && IsInsideWindows(path));

    public RamCloseOutcome Close(RamCloseTarget target, TimeSpan graceWait)
    {
        // O plano já deixa esses de fora; conferido de novo aqui, antes de encerrar qualquer coisa.
        if (IsNeverClosed(target.Name, target.Path))
            return new RamCloseOutcome(false, false, "programa protegido: o Modo RAM não fecha");
        var procs = Mine(target.Name, target.Path);
        if (procs.Count == 0)
            return new RamCloseOutcome(true, false);
        try
        {
            foreach (var p in procs)
            {
                try
                {
                    if (p.MainWindowHandle != 0)
                        p.CloseMainWindow();
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
            }
            WaitAll(procs, graceWait);
        }
        finally
        {
            Dispose(procs);
        }

        var left = Mine(target.Name, target.Path);
        if (left.Count == 0)
            return new RamCloseOutcome(true, false);
        try
        {
            foreach (var p in left)
            {
                try { p.Kill(entireProcessTree: false); }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException) { }
            }
            WaitAll(left, KillWait);
        }
        finally
        {
            Dispose(left);
        }
        var still = Mine(target.Name, target.Path);
        var closed = still.Count == 0;
        Dispose(still);
        return new RamCloseOutcome(closed, true, closed ? null : "o Windows não deixou encerrar (programa protegido ou como administrador)");
    }

    public bool IsRunning(string name, string? path)
    {
        var procs = Mine(name, path);
        var running = procs.Count > 0;
        Dispose(procs);
        return running;
    }

    public void Reopen(ClosedApp app) => new BackgroundApps().Reopen(app);

    private List<Process> Mine(string name, string? path)
    {
        var mine = new List<Process>();
        foreach (var p in Process.GetProcessesByName(RamModeRules.Normalize(name)))
        {
            if (BackgroundApps.IsSame(path, SafePath(p)) && SafeSession(p) == CurrentSessionId)
                mine.Add(p);
            else
                p.Dispose();
        }
        return mine;
    }

    private static void WaitAll(List<Process> procs, TimeSpan total)
    {
        var deadline = Environment.TickCount64 + (long)total.TotalMilliseconds;
        foreach (var p in procs)
        {
            try { p.WaitForExit((int)Math.Max(0, deadline - Environment.TickCount64)); }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
        }
    }

    private static void Dispose(List<Process> procs)
    {
        foreach (var p in procs)
            p.Dispose();
    }

    /// <summary>O arquivo está dentro da pasta do Windows (com a barra no fim: "C:\Windows.old" não conta).</summary>
    public static bool IsInsideWindows(string path) =>
        path.StartsWith(WindowsDir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    private static int SafeSession(Process p)
    {
        try { return p.SessionId; }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { return -1; }
    }

    private static bool SafeHasWindow(Process p)
    {
        try { return p.MainWindowHandle != 0; }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { return false; }
    }

    private static string? SafePath(Process p)
    {
        try { return p.MainModule?.FileName; }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { return null; }
    }
}
