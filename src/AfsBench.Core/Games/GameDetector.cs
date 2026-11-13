namespace AfsBench.Core.Games;

public sealed record ForegroundApp(int Pid, string ProcessName);

public abstract record GameEvent
{
    public sealed record Started(int Pid, string ProcessName) : GameEvent;
    public sealed record Stopped(int Pid) : GameEvent;
}

/// <summary>
/// Decide quando um jogo começou e terminou. Começa: processo em primeiro plano entregando 20 FPS ou mais
/// por 5 s seguidos. Termina: 10 s sem quadros ou o processo fechou. Sair do primeiro plano (Alt+Tab)
/// ou cair abaixo de 20 FPS depois de começar não encerra.
/// </summary>
public sealed class GameDetector(IReadOnlySet<string> excluded)
{
    public const double MinFps = 20;
    public static readonly TimeSpan StartAfter = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan StopAfter = TimeSpan.FromSeconds(10);

    public static IReadOnlySet<string> DefaultExcluded { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "AfsBench", "dwm", "explorer", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "TextInputHost",
        "chrome", "msedge", "firefox", "opera", "brave", "Discord", "obs64", "obs32", "TikTok LIVE Studio",
        "Streamlabs OBS", "steamwebhelper", "EpicGamesLauncher", "Battle.net",
    };

    private int? candidate;
    private DateTimeOffset candidateSince;
    private DateTimeOffset lastFrames;

    public int? ActivePid { get; private set; }

    /// <param name="fpsLastSecond">FPS do processo no último segundo (0 sem quadros).</param>
    public GameEvent? Tick(DateTimeOffset now, ForegroundApp? foreground, Func<int, double> fpsLastSecond, Func<int, bool> processAlive)
    {
        if (ActivePid is { } active)
        {
            if (fpsLastSecond(active) > 0)
                lastFrames = now;
            if (!processAlive(active) || now - lastFrames >= StopAfter)
            {
                ActivePid = null;
                candidate = null;
                return new GameEvent.Stopped(active);
            }
            return null;
        }

        if (foreground is null || excluded.Contains(foreground.ProcessName) || fpsLastSecond(foreground.Pid) < MinFps)
        {
            candidate = null;
            return null;
        }
        if (candidate != foreground.Pid)
        {
            candidate = foreground.Pid;
            candidateSince = now;
        }
        // O FPS do primeiro tick já cobre 1 s de quadros: 4 s depois são 5 s seguidos.
        if (now - candidateSince < StartAfter - TimeSpan.FromSeconds(1))
            return null;

        ActivePid = foreground.Pid;
        lastFrames = now;
        candidate = null;
        return new GameEvent.Started(foreground.Pid, foreground.ProcessName);
    }
}
