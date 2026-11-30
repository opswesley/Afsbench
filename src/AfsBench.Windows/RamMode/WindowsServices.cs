using System.Text.RegularExpressions;
using AfsBench.Core.RamMode;
using AfsBench.Windows.Optimization;
using AfsBench.Windows.Processes;
using AfsBench.Windows.Testing;

namespace AfsBench.Windows.RamMode;

/// <summary>Lê a saída do sc.exe (as palavras RUNNING, STOPPED... não mudam com o idioma do Windows).</summary>
public static partial class ScOutput
{
    [GeneratedRegex(@"\b\d+\s+(STOPPED|START_PENDING|STOP_PENDING|RUNNING|CONTINUE_PENDING|PAUSE_PENDING|PAUSED)\b")]
    private static partial Regex StateRegex();

    [GeneratedRegex(@"^\s*[^\s:]+\s*:\s*(\S+)\s*$", RegexOptions.Multiline)]
    private static partial Regex NameLine();

    /// <summary>O estado (RUNNING, STOPPED...) da primeira linha de estado, ou null.</summary>
    public static string? State(string output) => StateRegex().Match(output) is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>Serviços listados por "sc enumdepend" que estão rodando (cada serviço é um bloco separado por linha em branco).</summary>
    public static IReadOnlyList<string> RunningDependents(string output)
    {
        var names = new List<string>();
        foreach (var block in Regex.Split(output.Replace("\r", ""), @"\n\s*\n"))
        {
            if (State(block) != "RUNNING")
                continue;
            var name = NameLine().Match(block) is { Success: true } m ? m.Groups[1].Value : "?";
            names.Add(name);
        }
        return names;
    }
}

/// <summary>
/// Serviços do Windows pelo sc.exe (com limite de tempo, pelo <see cref="ExternalTool"/>). Só mexe nos serviços da lista
/// do Modo RAM, e só para e inicia: o tipo de início (automático, manual) nunca é alterado, então reiniciar o PC devolve tudo.
/// </summary>
public sealed class WindowsServices : IRamServices
{
    private const int NotFound = 1060, NotStarted = 1062, AlreadyRunning = 1056;
    private static readonly TimeSpan ToolTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SettleWait = TimeSpan.FromSeconds(15);

    private static bool Allowed(string name) => RamModeRules.Services.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public RamServiceState? State(string name)
    {
        if (!Allowed(name))
            return null;
        var query = ExternalTool.Run("sc.exe", ["query", name], ToolTimeout);
        if (query.ExitCode == NotFound)
            return null;
        var running = ScOutput.State(query.Output) == "RUNNING";
        var dependents = running ? ScOutput.RunningDependents(ExternalTool.Run("sc.exe", ["enumdepend", name], ToolTimeout).Output) : [];
        return new RamServiceState(name, running, dependents);
    }

    public string? Stop(string name)
    {
        if (!Allowed(name))
            return "serviço fora da lista do Modo RAM";
        var r = ExternalTool.Run("sc.exe", ["stop", name], ToolTimeout);
        if (r.TimedOut)
            return "o Windows demorou demais";
        if (r.ExitCode is not (0 or NotStarted))
            return Reason(r);
        return WaitFor(name, "STOPPED") ? null : "continua parando depois de 15 segundos";
    }

    public string? Start(string name)
    {
        if (!Allowed(name))
            return "serviço fora da lista do Modo RAM";
        var r = ExternalTool.Run("sc.exe", ["start", name], ToolTimeout);
        if (r.TimedOut)
            return "o Windows demorou demais";
        if (r.ExitCode is not (0 or AlreadyRunning))
            return Reason(r);
        return WaitFor(name, "RUNNING") ? null : "continua iniciando depois de 15 segundos";
    }

    private static bool WaitFor(string name, string wanted)
    {
        var deadline = Environment.TickCount64 + (long)SettleWait.TotalMilliseconds;
        while (true)
        {
            var q = ExternalTool.Run("sc.exe", ["query", name], ToolTimeout);
            if (ScOutput.State(q.Output) == wanted)
                return true;
            if (Environment.TickCount64 >= deadline)
                return false;
            Thread.Sleep(300);
        }
    }

    private static string Reason(ToolResult r) => r.ExitCode switch
    {
        1051 => "outro serviço ainda depende dele",
        5 => "acesso negado (o AfsBench precisa estar como administrador)",
        _ => $"o Windows recusou, código {r.ExitCode}",
    };
}

/// <summary>Memória do PC para o Modo RAM: leitura do Windows e limpeza da lista em espera (<see cref="StandbyMemory"/>).</summary>
public sealed class WindowsRamMemory : IRamMemory
{
    public (long Total, long Available)? Usage() => MemoryStatus.PhysicalUsage();

    public (long FreedBytes, string? Error) PurgeStandby() => StandbyMemory.Purge();
}
