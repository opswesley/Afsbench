using AfsBench.Core.Optimization;
using AfsBench.Core.RamMode;

namespace AfsBench.Core.Tests.RamMode;

/// <summary>
/// O PC inteiro de mentira para o Modo RAM: processos, Explorer, serviços e memória. Nada aqui toca o Windows de verdade:
/// cada ação só entra na lista <see cref="Calls"/>.
/// </summary>
internal sealed class FakeRamPc : IRamProcesses, IRamShell, IRamServices, IRamMemory
{
    public const long Gb = 1L << 30;

    public List<string> Calls { get; } = [];
    public List<RamProcess> Procs { get; } = [];
    public Dictionary<string, RamServiceState> ServiceStates { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Chamado antes de cada ação que muda algo (para o teste olhar o diário nesse instante).</summary>
    public Action<string>? Before { get; set; }

    public HashSet<string> Refusing { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ForcedOnes { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ServiceStopFails { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ServiceStartFails { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool ExplorerRunning { get; set; } = true;
    public bool ExplorerWillExit { get; set; } = true;
    /// <summary>A barra sai, mas sobra uma janela do Explorer.</summary>
    public bool ExplorerLeftover { get; set; }
    public bool StartExplorerThrows { get; set; }
    public bool ReopenThrows { get; set; }
    public string? BrowserPath { get; set; }
    public long Total { get; set; } = 16 * Gb;
    public long Available { get; set; } = 8 * Gb;
    public long PurgeFreesBytes { get; set; } = Gb;
    public int Purges { get; private set; }

    public int CurrentSessionId => 1;
    public int OwnProcessId => 4242;

    public IReadOnlyList<RamProcess> Snapshot() => [.. Procs];

    public RamCloseOutcome Close(RamCloseTarget target, TimeSpan graceWait)
    {
        Before?.Invoke("close:" + target.Name);
        Calls.Add("close:" + target.Name);
        if (Refusing.Contains(target.Name))
            return new RamCloseOutcome(false, true, "recusou");
        Procs.RemoveAll(p => p.Name.Equals(target.Name, StringComparison.OrdinalIgnoreCase)
            && string.Equals(p.Path, target.Path, StringComparison.OrdinalIgnoreCase));
        return new RamCloseOutcome(true, ForcedOnes.Contains(target.Name));
    }

    public bool IsRunning(string name, string? path) =>
        Procs.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && string.Equals(p.Path, path, StringComparison.OrdinalIgnoreCase));

    public void Reopen(ClosedApp app)
    {
        Calls.Add("reopen:" + app.ProcessName);
        if (ReopenThrows)
            throw new IOException("sumiu");
    }

    public bool IsExplorerRunning() => ExplorerRunning;

    public bool? LastCloseAll { get; private set; }

    public bool ExitExplorer(TimeSpan wait, bool closeAll = false)
    {
        Before?.Invoke("exit-explorer");
        Calls.Add("exit-explorer");
        LastCloseAll = closeAll;
        if (ExplorerWillExit)
            ExplorerRunning = false;
        return !ExplorerRunning && !ExplorerLeftover;
    }

    public void StartExplorer()
    {
        Calls.Add("start-explorer");
        if (StartExplorerThrows)
            throw new InvalidOperationException("tarefa recusada");
        ExplorerRunning = true;
    }

    public string? DefaultBrowser() => BrowserPath;

    public void OpenFolder(string shellPath) => Calls.Add("open-folder:" + shellPath);

    /// <summary>A regra AutoRestartShell de mentira (1 = o Windows reabre o Explorer, como vem de fábrica).</summary>
    public int? AutoRestart { get; set; } = 1;

    public int? ReadAutoRestart() => AutoRestart;
    public bool RestoreAutoRestartThrows { get; set; }

    public int? HoldAutoRestart()
    {
        Calls.Add("hold-autorestart");
        var previous = AutoRestart;
        AutoRestart = 0;
        return previous;
    }

    public void RestoreAutoRestart(int? previous)
    {
        Calls.Add("restore-autorestart");
        if (RestoreAutoRestartThrows)
            throw new UnauthorizedAccessException("Acesso negado.");
        AutoRestart = previous;
    }

    public void StartAsUser(string exePath) => Calls.Add("start-user:" + Path.GetFileNameWithoutExtension(exePath));

    public RamServiceState? State(string name) => ServiceStates.GetValueOrDefault(name);

    public string? Stop(string name)
    {
        Before?.Invoke("stop:" + name);
        Calls.Add("stop:" + name);
        if (ServiceStopFails.Contains(name))
            return "acesso negado";
        ServiceStates[name] = ServiceStates[name] with { Running = false };
        return null;
    }

    public string? Start(string name)
    {
        Calls.Add("start:" + name);
        if (ServiceStartFails.Contains(name))
            return "recusou";
        ServiceStates[name] = ServiceStates[name] with { Running = true };
        return null;
    }

    public (long Total, long Available)? Usage() => (Total, Available);

    public (long FreedBytes, string? Error) PurgeStandby()
    {
        Calls.Add("purge");
        Purges++;
        Available += PurgeFreesBytes;
        return (PurgeFreesBytes, null);
    }

    public RamProcess Add(string name, string? path = null, int session = 1, bool windows = false, bool window = true, int pid = 0)
    {
        var p = new RamProcess(pid == 0 ? 100 + Procs.Count : pid, name, path ?? $@"C:\Users\Lucas\AppData\{name}\{name}.exe", session, windows, window, 100_000_000);
        Procs.Add(p);
        return p;
    }

    /// <summary>Todos os serviços da lista rodando e sem dependentes.</summary>
    public void AllServicesRunning()
    {
        foreach (var rule in RamModeRules.Services)
            ServiceStates[rule.Name] = new RamServiceState(rule.Name, true, []);
    }
}
