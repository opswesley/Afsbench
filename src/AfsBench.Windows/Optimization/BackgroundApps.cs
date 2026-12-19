// Adaptado de ResetExplode (MIT): Optimizer.cs (lista de programas e fechar sem forçar os que têm janela).
// Mudanças: lista de proteção com a live e acesso remoto, reabrir depois como usuário comum, sem limpar memória.
using System.Diagnostics;
using AfsBench.Core.Optimization;

namespace AfsBench.Windows.Optimization;

/// <summary>
/// Programas abertos do usuário (mesma sessão do Windows, fora da pasta do Windows), agrupados pelo nome. Só entram os
/// que têm janela e os de segundo plano da lista de sugeridos: processo sem janela desconhecido pode ser serviço de
/// alguém (anti-cheat, VPN, ferramenta) e não aparece. Fechar: com janela, pede para fechar e espera (nunca força: pode
/// ter algo sem salvar); sem janela (só sugeridos), encerra.
/// </summary>
public sealed class BackgroundApps : IBackgroundApps
{
    private static readonly TimeSpan CloseWait = TimeSpan.FromSeconds(5);

    public IReadOnlyList<RunningApp> List()
    {
        var session = Process.GetCurrentProcess().SessionId;
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var list = new List<RunningApp>();
        foreach (var group in Process.GetProcesses().GroupBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase))
        {
            var name = group.Key;
            try
            {
                if (BackgroundAppRules.Protected.Contains(name))
                    continue;
                var procs = group.Where(p => SafeSession(p) == session).ToList();
                if (procs.Count == 0)
                    continue;
                var path = procs.Select(SafePath).FirstOrDefault(p => p is not null);
                if (path is null || path.StartsWith(windows, StringComparison.OrdinalIgnoreCase))
                    continue;
                var window = procs.FirstOrDefault(p => { try { return p.MainWindowHandle != 0; } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } });
                var suggested = BackgroundAppRules.Suggested.TryGetValue(name, out var why);
                if (window is null && !suggested)
                    continue;
                var title = FileDescription(path) ?? name;
                var memory = procs.Sum(p => { try { return p.WorkingSet64; } catch (InvalidOperationException) { return 0; } });
                var detail = suggested ? why! : window is not null ? "Programa aberto (fecha como se você clicasse no X)" : "Rodando em segundo plano";
                list.Add(new RunningApp(name, title, path, memory, window is not null, suggested, detail));
            }
            finally
            {
                foreach (var p in group)
                    p.Dispose();
            }
        }
        return [.. list.OrderByDescending(a => a.Suggested).ThenByDescending(a => a.MemoryBytes)];
    }

    public IReadOnlyList<KeptApp> ProtectedOpen()
    {
        var session = Process.GetCurrentProcess().SessionId;
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var kept = new Dictionary<string, KeptApp>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    // Os da pasta do Windows ficam de fora: são dezenas de processos do sistema, só poluiriam a lista.
                    if (!BackgroundAppRules.ProtectedReasons.TryGetValue(p.ProcessName, out var why) || SafeSession(p) != session)
                        continue;
                    if (SafePath(p) is not { } path || path.StartsWith(windows, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var title = FileDescription(path) ?? p.ProcessName;
                    kept.TryAdd(title, new KeptApp(title, why));
                }
                catch (InvalidOperationException) { }
            }
        }
        return [.. kept.Values.OrderBy(k => k.Title, StringComparer.CurrentCultureIgnoreCase)];
    }

    public IReadOnlyList<ClosedApp> Close(IEnumerable<RunningApp> apps)
    {
        var session = Process.GetCurrentProcess().SessionId;
        var closed = new List<ClosedApp>();
        foreach (var app in apps)
        {
            // A lista pode ter mudado; a proteção vale de novo aqui.
            if (BackgroundAppRules.Protected.Contains(app.ProcessName))
                continue;
            var procs = Mine(app, session);
            if (procs.Count == 0)
                continue;
            try
            {
                foreach (var p in procs)
                {
                    try
                    {
                        if (p.MainWindowHandle != 0)
                            p.CloseMainWindow();
                        else if (!app.HasWindow && BackgroundAppRules.Suggested.ContainsKey(app.ProcessName))
                            p.Kill();
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
                var deadline = Environment.TickCount64 + (long)CloseWait.TotalMilliseconds;
                foreach (var p in procs)
                {
                    try { p.WaitForExit((int)Math.Max(0, deadline - Environment.TickCount64)); }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
                var still = Mine(app, session);
                if (still.Count == 0)
                    closed.Add(new ClosedApp(app.ProcessName, app.Path));
                foreach (var p in still)
                    p.Dispose();
            }
            finally
            {
                foreach (var p in procs)
                    p.Dispose();
            }
        }
        return closed;
    }

    /// <summary>
    /// Os processos deste programa: mesmo nome, nesta sessão do Windows (não de outro usuário logado no PC) e no mesmo
    /// arquivo da lista (um "Update.exe" de outra pasta é outro programa). Os outros são devolvidos ao Windows.
    /// </summary>
    private static List<Process> Mine(RunningApp app, int session)
    {
        var mine = new List<Process>();
        foreach (var p in Process.GetProcessesByName(app.ProcessName))
        {
            if (IsSame(app.Path, SafePath(p)) && SafeSession(p) == session)
                mine.Add(p);
            else
                p.Dispose();
        }
        return mine;
    }

    /// <summary>Mesmo programa: o caminho da lista bate com o do processo (sem caminho conhecido, não arrisca).</summary>
    public static bool IsSame(string? listed, string? actual) =>
        listed is not null && actual is not null && string.Equals(listed, actual, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Reabre pelo Explorer, que roda como usuário comum: o AfsBench é administrador e um programa aberto direto por ele
    /// herdaria isso (o OneDrive como administrador, por exemplo, é um problema).
    /// </summary>
    public void Reopen(ClosedApp app)
    {
        if (app.Path is null || !File.Exists(app.Path))
            throw new FileNotFoundException("o programa não está mais no mesmo lugar");
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer) { ArgumentList = { app.Path }, UseShellExecute = false })?.Dispose();
    }

    private static int SafeSession(Process p)
    {
        try { return p.SessionId; }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return -1; }
    }

    private static string? SafePath(Process p)
    {
        try { return p.MainModule?.FileName; }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return null; }
    }

    private static string? FileDescription(string path)
    {
        try { return FileVersionInfo.GetVersionInfo(path).FileDescription is { Length: > 0 } d ? d : null; }
        catch (Exception ex) when (ex is IOException or ArgumentException) { return null; }
    }
}
