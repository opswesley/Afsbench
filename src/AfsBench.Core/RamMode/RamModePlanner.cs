namespace AfsBench.Core.RamMode;

/// <summary>Um processo aberto, como o Windows informa (a foto que o planejador recebe).</summary>
/// <param name="Path">Executável; null quando o Windows não deixa ler (sem permissão).</param>
/// <param name="IsWindowsDir">O executável está dentro da pasta do Windows.</param>
public sealed record RamProcess(int Pid, string Name, string? Path, int SessionId, bool IsWindowsDir, bool HasWindow, long MemoryBytes = 0);

/// <summary>O que o planejador precisa saber de fora da lista de processos.</summary>
/// <param name="CurrentSession">Sessão do Windows do AfsBench (só ela é mexida).</param>
/// <param name="GameProcess">Processo do jogo detectado agora, ou null.</param>
/// <param name="ForegroundFullscreen">Processo da janela em tela cheia no primeiro plano, ou null.</param>
/// <param name="Exceptions">Programas que o usuário marcou para nunca fechar (nome do executável).</param>
public sealed record RamPlanContext(int CurrentSession, int OwnPid, string? GameProcess, string? ForegroundFullscreen,
    IReadOnlyCollection<string> Exceptions);

/// <summary>Estado de um serviço; <paramref name="RunningDependents"/> são os serviços que dependem dele e estão rodando.</summary>
public sealed record RamServiceState(string Name, bool Running, IReadOnlyList<string> RunningDependents);

/// <summary>Um programa a fechar: todos os processos de mesmo nome e mesmo arquivo (um "Update.exe" de outra pasta é outro).</summary>
public sealed record RamCloseTarget(string Name, string Path, int ProcessCount, long MemoryBytes, bool HasWindow);

public enum RamKeepKind
{
    /// <summary>Parte do Windows, serviço, outra sessão ou caminho desconhecido: nem aparece na prévia.</summary>
    System,
    /// <summary>O próprio AfsBench.</summary>
    Self,
    /// <summary>Na lista de proteção (live, acesso remoto, IA, áudio, driver).</summary>
    Protected,
    /// <summary>Na lista de exceções do usuário.</summary>
    Exception,
    /// <summary>O jogo detectado ou a janela em tela cheia.</summary>
    Game,
}

public sealed record RamKeptApp(string Name, string Reason, RamKeepKind Kind, int ProcessCount);

public sealed record RamStopTarget(string Name, string Display, string Reason);

public sealed record RamSkippedService(string Name, string Display, string Reason);

/// <summary>Tudo o que o Modo RAM faria agora, sem fazer nada.</summary>
public sealed record RamPlan(IReadOnlyList<RamCloseTarget> Close, IReadOnlyList<RamKeptApp> Kept,
    IReadOnlyList<RamStopTarget> Stop, IReadOnlyList<RamSkippedService> SkippedServices)
{
    public static RamPlan Empty { get; } = new([], [], [], []);

    public long CloseBytes => Close.Sum(c => c.MemoryBytes);
}

/// <summary>Decide o que fecha, o que fica e quais serviços param. Função pura: não olha o PC, só os dados recebidos.</summary>
public static class RamModePlanner
{
    public static RamPlan Plan(IEnumerable<RamProcess> processes, RamPlanContext ctx, IEnumerable<RamServiceState> services)
    {
        var exceptions = ctx.Exceptions.Select(RamModeRules.Normalize).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var game = ctx.GameProcess is { Length: > 0 } g ? RamModeRules.Normalize(g) : null;
        var fullscreen = ctx.ForegroundFullscreen is { Length: > 0 } f ? RamModeRules.Normalize(f) : null;

        var close = new Dictionary<(string, string), RamCloseTarget>();
        var kept = new Dictionary<string, RamKeptApp>(StringComparer.OrdinalIgnoreCase);

        foreach (var p in processes)
        {
            var name = RamModeRules.Normalize(p.Name);
            if (p.Pid == ctx.OwnPid || name.Equals("AfsBench", StringComparison.OrdinalIgnoreCase))
                Keep(name, "O próprio AfsBench.", RamKeepKind.Self);
            else if (p.SessionId != ctx.CurrentSession || p.SessionId == 0)
                Keep(name, "Serviço ou outra sessão do Windows.", RamKeepKind.System);
            else if (p.IsWindowsDir)
                Keep(name, "Parte do Windows.", RamKeepKind.System);
            else if (p.Path is null)
                Keep(name, "O Windows não deixa ver onde este programa está; por segurança fica aberto.", RamKeepKind.System);
            else if (game is not null && name.Equals(game, StringComparison.OrdinalIgnoreCase))
                Keep(name, "O jogo que está aberto.", RamKeepKind.Game);
            else if (fullscreen is not null && name.Equals(fullscreen, StringComparison.OrdinalIgnoreCase))
                Keep(name, "A janela em tela cheia agora (o jogo).", RamKeepKind.Game);
            else if (exceptions.Contains(name))
                Keep(name, "Está nas suas exceções.", RamKeepKind.Exception);
            else if (RamModeRules.KeepReason(name) is { } why)
                Keep(name, why, RamKeepKind.Protected);
            else if (RamModeRules.KeepReasonForPath(p.Path) is { } whyPath)
                Keep(name, whyPath, RamKeepKind.Protected);
            else
            {
                var key = (name.ToLowerInvariant(), p.Path.ToLowerInvariant());
                close[key] = close.TryGetValue(key, out var old)
                    ? old with { ProcessCount = old.ProcessCount + 1, MemoryBytes = old.MemoryBytes + p.MemoryBytes, HasWindow = old.HasWindow || p.HasWindow }
                    : new RamCloseTarget(name, p.Path, 1, p.MemoryBytes, p.HasWindow);
            }
        }

        void Keep(string name, string reason, RamKeepKind kind) =>
            kept[name] = kept.TryGetValue(name, out var old) ? old with { ProcessCount = old.ProcessCount + 1 } : new RamKeptApp(name, reason, kind, 1);

        // Um programa com o mesmo nome pode estar em dois caminhos (um fechável, um protegido): o protegido vence na prévia.
        var closeList = close.Values.Where(c => !kept.TryGetValue(c.Name, out var k) || k.Kind == RamKeepKind.System)
            .OrderByDescending(c => c.MemoryBytes).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();

        var stop = new List<RamStopTarget>();
        var skipped = new List<RamSkippedService>();
        var states = services.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
        var willStop = RamModeRules.Services.Where(r => states.TryGetValue(r.Name, out var s) && s.Running)
            .Select(r => r.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in RamModeRules.Services)
        {
            if (!states.TryGetValue(rule.Name, out var state))
                skipped.Add(new RamSkippedService(rule.Name, rule.Display, "não existe neste Windows"));
            else if (!state.Running)
                skipped.Add(new RamSkippedService(rule.Name, rule.Display, "já está parado"));
            else if (state.RunningDependents.Where(d => !willStop.Contains(d)).ToList() is { Count: > 0 } outside)
                skipped.Add(new RamSkippedService(rule.Name, rule.Display, "tem outros serviços rodando que dependem dele: " + string.Join(", ", outside)));
            else
                stop.Add(new RamStopTarget(rule.Name, rule.Display, rule.Reason));
        }

        return new RamPlan(closeList, [.. kept.Values.OrderBy(k => k.Name, StringComparer.OrdinalIgnoreCase)], stop, skipped);
    }
}
