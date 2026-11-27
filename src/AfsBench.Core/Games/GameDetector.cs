namespace AfsBench.Core.Games;

public sealed record ForegroundApp(int Pid, string ProcessName);

public abstract record GameEvent
{
    public sealed record Started(int Pid, string ProcessName) : GameEvent;
    public sealed record Stopped(int Pid) : GameEvent;
}

/// <summary>
/// Decide quando um jogo começou e terminou. Começa: processo em primeiro plano entregando 8 FPS ou mais
/// por 5 s seguidos (PC fraco pode rodar abaixo de 20; o que filtra não-jogo é a lista de excluídos,
/// o primeiro plano e os 5 s seguidos). Termina: 10 s sem quadros com o jogo em primeiro plano, 5 min sem
/// quadros com ele minimizado/em segundo plano, ou o processo fechou. Sair do primeiro plano (Alt+Tab) ou cair
/// de FPS depois de começar não encerra. Outro processo que fica em primeiro plano a 20 FPS ou mais por 5 s
/// substitui o jogo atual (o atual termina e o novo começa no tick seguinte).
/// </summary>
public sealed class GameDetector(IReadOnlySet<string> excluded)
{
    public const double MinFps = 8;
    /// <summary>FPS mínimo de um processo em primeiro plano para tomar o lugar de um jogo já em andamento.</summary>
    public const double SwitchMinFps = 20;
    public static readonly TimeSpan StartAfter = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan StopAfter = TimeSpan.FromSeconds(10);
    /// <summary>Tempo sem quadros tolerado com o jogo fora do primeiro plano (minimizado) e o processo vivo.</summary>
    public static readonly TimeSpan BackgroundStopAfter = TimeSpan.FromMinutes(5);

    public static IReadOnlySet<string> DefaultExcluded { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "AfsBench", "dwm", "explorer", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "TextInputHost",
        "chrome", "msedge", "firefox", "opera", "brave", "Discord", "obs64", "obs32", "TikTok LIVE Studio",
        "Streamlabs OBS", "steamwebhelper", "EpicGamesLauncher", "Battle.net",
        // Players de vídeo e apps que desenham animação contínua (não são jogo).
        "vlc", "mpc-hc", "mpc-hc64", "mpc-be", "mpc-be64", "PotPlayer", "PotPlayerMini", "PotPlayerMini64", "wmplayer", "Video.UI",
        "Microsoft.Media.Player", "ApplicationFrameHost", "msedgewebview2", "Spotify", "Teams", "ms-teams", "Zoom", "Slack",
        "WhatsApp", "WhatsApp.Root", "Telegram", "claude", "Code", "devenv", "blender", "Photoshop", "Resolve", "CapCut",
        "vivaldi", "ShareX", "NVIDIA app", "NVIDIA Overlay", "GameBar", "XboxPcApp",
        // Acesso remoto e streaming: desenham a tela de outro PC (ou esta) sem parar, mas não são jogo.
        "HopToDesk", "AnyDesk", "TeamViewer", "RustDesk", "parsecd", "Parsec", "mstsc", "msrdc", "Moonlight",
        "remoting_desktop", "remoting_host", "SteamLink",
    };

    private int? candidate;
    private DateTimeOffset candidateSince;
    private DateTimeOffset lastFrames;

    public int? ActivePid { get; private set; }

    /// <summary>Esquece o jogo atual sem evento de fim (o usuário disse que não é jogo).</summary>
    public void Forget()
    {
        ActivePid = null;
        candidate = null;
    }

    /// <param name="fpsLastSecond">FPS do processo no último segundo (0 sem quadros).</param>
    public GameEvent? Tick(DateTimeOffset now, ForegroundApp? foreground, Func<int, double> fpsLastSecond, Func<int, bool> processAlive)
    {
        if (ActivePid is { } active)
        {
            if (fpsLastSecond(active) > 0)
                lastFrames = now;
            var isForeground = foreground?.Pid == active;
            var limit = isForeground ? StopAfter : BackgroundStopAfter;
            if (!processAlive(active) || now - lastFrames >= limit)
            {
                ActivePid = null;
                candidate = null;
                return new GameEvent.Stopped(active);
            }
            // Outro jogo em primeiro plano e desenhando: o atual termina e o novo começa no tick seguinte
            // (o candidato é mantido de propósito).
            if (!isForeground && foreground is not null && !excluded.Contains(foreground.ProcessName)
                && fpsLastSecond(foreground.Pid) >= SwitchMinFps)
            {
                if (candidate != foreground.Pid)
                {
                    candidate = foreground.Pid;
                    candidateSince = now;
                }
                if (now - candidateSince >= StartAfter - TimeSpan.FromSeconds(1))
                {
                    ActivePid = null;
                    return new GameEvent.Stopped(active);
                }
            }
            else
                candidate = null;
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
