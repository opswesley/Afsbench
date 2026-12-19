// Adaptado de ResetExplode (MIT): AppSettings.cs (GameProfile) e GameLauncher.cs (BuildArgs, atalhos de Extras).
// Mudanças: os extras são conferidos (nada de aspas, &, | ou quebra de linha), o estilo da engine pode ser "auto" e os
// programas auxiliares só abrem e fecham pelo Explorer, sem forçar o fechamento.
using System.Text.RegularExpressions;

namespace AfsBench.Core.Games;

/// <summary>Programa que abre junto com o jogo (Discord, OBS...). Fecha junto quando o jogo fecha, se marcado.</summary>
public sealed record HelperProgram(string Path, bool CloseWithGame = true);

/// <summary>
/// Jeito de abrir um jogo: desempenho (prioridade, plano de energia, placa dedicada, otimização de tela cheia),
/// argumentos de gráficos (modo de tela, resolução, Hz, extras) e programas que abrem junto.
/// </summary>
public sealed partial record LaunchProfile
{
    public const int MaxExtra = 200;
    public const int MaxHelpers = 5;
    public static readonly string[] Priorities = ["normal", "above", "high"];
    public static readonly string[] WinModes = ["default", "full", "borderless", "window"];
    public static readonly string[] Resolutions = ["default", "1280x720", "1600x900", "1920x1080", "2560x1440", "3840x2160"];
    public static readonly string[] Styles = ["auto", "source", "unity", "unreal"];

    public string Priority { get; init; } = "normal";
    /// <summary>Plano Alto desempenho só enquanto o jogo está aberto (volta ao plano de antes).</summary>
    public bool HighPerfPlan { get; init; }
    /// <summary>"Configurações gráficas" do Windows: placa dedicada para o .exe do jogo.</summary>
    public bool GpuHigh { get; init; }
    /// <summary>Desliga as "otimizações de tela cheia" do Windows para o .exe do jogo.</summary>
    public bool DisableFso { get; init; }
    public string WinMode { get; init; } = "default";
    public string Res { get; init; } = "default";
    /// <summary>0 = não definir.</summary>
    public int Hz { get; init; }
    /// <summary>Engine do jogo, que muda como os argumentos são escritos. "auto" = o AfsBench olha a pasta do jogo.</summary>
    public string Style { get; init; } = "auto";
    public string Extra { get; init; } = "";
    public IReadOnlyList<HelperProgram> Helpers { get; init; } = [];

    /// <summary>Chave do perfil: o link da loja ou o arquivo (jogo adicionado à mão); senão, a pasta.</summary>
    public static string KeyOf(LibraryGame game) => game.LaunchUri ?? game.InstallDir;

    /// <summary>Nada escolhido: o JOGAR abre como sempre.</summary>
    public bool IsDefault => Normalize() is { Priority: "normal", HighPerfPlan: false, GpuHigh: false, DisableFso: false,
        WinMode: "default", Res: "default", Hz: 0, Extra: "", Helpers.Count: 0 };

    /// <summary>Corrige valores vindos de arquivo editado à mão ou de versão antiga.</summary>
    public LaunchProfile Normalize() => this with
    {
        Priority = Priorities.Contains(Priority) ? Priority : "normal",
        WinMode = WinModes.Contains(WinMode) ? WinMode : "default",
        Res = Resolutions.Contains(Res) ? Res : "default",
        Hz = Hz is >= 24 and <= 500 ? Hz : 0,
        Style = Styles.Contains(Style) ? Style : "auto",
        Extra = SafeExtra(Extra) ?? "",
        Helpers = [.. (Helpers ?? []).Where(h => h is not null && !string.IsNullOrWhiteSpace(h.Path)
                                                 && System.IO.Path.GetExtension(h.Path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            .Select(h => h with { Path = h.Path.Trim() })
            .DistinctBy(h => h.Path, StringComparer.OrdinalIgnoreCase).Take(MaxHelpers)],
    };

    /// <summary>
    /// Extras aceitos: opções de linha de comando comuns (-novid, +fps_max 0, -ResX=1920). Null quando tem algo que
    /// não é argumento de jogo (aspas, &amp;, |, &lt;, &gt;, %, quebra de linha) ou passa do tamanho.
    /// </summary>
    public static string? SafeExtra(string? extra)
    {
        var s = string.Join(' ', (extra ?? "").Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries));
        return s.Length <= MaxExtra && ExtraChars().IsMatch(s) ? s : null;
    }

    [GeneratedRegex(@"^[A-Za-z0-9 +\-_=.:,/]*\z")]
    private static partial Regex ExtraChars();
}

/// <summary>Atalho de "Extras": o texto do botão, a opção, uma dica e a engine em que funciona ("geral" = vários jogos).</summary>
public sealed record ExtraPreset(string Label, string Token, string? Hint = null, string Group = "source");

/// <summary>Grupo de atalhos na tela (título e os atalhos).</summary>
public sealed record PresetGroup(string Title, IReadOnlyList<ExtraPreset> Presets);

public static partial class LaunchArgs
{
    public static readonly IReadOnlyList<ExtraPreset> Presets =
    [
        // Valve: CS2, Dota 2 e outros jogos Source
        new("Pular intro (-novid)", "-novid"),
        new("Prioridade alta (-high)", "-high", "Mesmo efeito da prioridade alta do perfil, mas pela própria Steam."),
        new("Sem limite de FPS (+fps_max 0)", "+fps_max 0"),
        new("Mostrar FPS (+cl_showfps 1)", "+cl_showfps 1"),
        new("Rodar o autoexec (+exec autoexec)", "+exec autoexec", "Roda o arquivo autoexec.cfg da pasta cfg do jogo (suas configs de mira, binds etc.)."),
        new("Vulkan (-vulkan)", "-vulkan", "CS2 e Dota 2 podem rodar em Vulkan em vez de DirectX. Em algumas placas dá mais FPS, em outras menos: meça com o AfsBench."),
        new("Sem partículas suaves (-softparticlesdefaultoff)", "-softparticlesdefaultoff", "Fumaça e fogo mais simples: ajuda placa fraca."),
        new("Jogo em inglês (-language english)", "-language english"),
        new("Sem joystick (-nojoy)", "-nojoy"),
        new("Abrir console (-console)", "-console"),
        new("Programas de terceiros (-allow_third_party_software)", "-allow_third_party_software",
            "CS2: libera a captura de jogo do OBS, ReShade e overlays que o modo confiável bloqueia. Pode baixar o Fator de Confiança da conta."),
        // Unreal
        new("DirectX 11 (-dx11)", "-dx11", "Placa antiga ou travadinhas no DirectX 12: costuma ficar mais estável.", "unreal"),
        new("DirectX 12 (-dx12)", "-dx12", null, "unreal"),
        new("Usar todos os núcleos (-USEALLAVAILABLECORES)", "-USEALLAVAILABLECORES", "Ajuda em processador com muitos núcleos, como os Xeon.", "unreal"),
        new("Pular telas de abertura (-nosplash)", "-nosplash", null, "unreal"),
        new("Sem streaming de texturas (-notexturestreaming)", "-notexturestreaming", "Carrega tudo na VRAM: menos texturas borradas, mas só com placa de 8 GB ou mais.", "unreal"),
        // Unity
        new("DirectX 11 (-force-d3d11)", "-force-d3d11", null, "unity"),
        new("DirectX 12 (-force-d3d12)", "-force-d3d12", null, "unity"),
        new("Vulkan (-force-vulkan)", "-force-vulkan", null, "unity"),
        new("Tela cheia exclusiva (-window-mode exclusive)", "-window-mode exclusive", "Menos atraso que a tela cheia sem borda.", "unity"),
        new("Abrir no 2º monitor (-monitor 2)", "-monitor 2", null, "unity"),
        // Vários jogos
        new("DirectX 11 (-dx11)", "-dx11", "Muitos jogos aceitam (GTA V, Rainbow Six, jogos Unreal).", "geral"),
        new("DirectX 12 (-dx12)", "-dx12", null, "geral"),
        new("Vulkan (-vulkan)", "-vulkan", "Jogos da id (Doom), Valve e alguns outros.", "geral"),
        new("GTA V: ignorar a outra placa (-ignoreDifferentVideoCard)", "-ignoreDifferentVideoCard",
            "Evita o aviso de \"placa de vídeo mudou\" e configurações voltando ao padrão.", "geral"),
    ];

    /// <summary>Atalhos para a engine escolhida ("auto" = todos), com os de vários jogos no fim.</summary>
    public static IReadOnlyList<PresetGroup> GroupsFor(string style)
    {
        // Engine não reconhecida ("generic"): nenhum grupo; só Tela, Resolução, Hz e o campo livre de Extras.
        if (style is "generic" or "")
            return [];
        (string Key, string Title)[] all = [("source", "Valve (CS2, Dota 2)"), ("unreal", "Unreal"), ("unity", "Unity"), ("geral", "Vários jogos")];
        return [.. all.Where(g => style is "auto" || g.Key == style || g.Key == "geral")
            .Select(g => new PresetGroup(g.Title, [.. Presets.Where(p => p.Group == g.Key)]))];
    }

    /// <summary>Soma um atalho aos extras sem repetir.</summary>
    public static string AddToken(string extra, string token)
    {
        if (extra.Contains(token, StringComparison.OrdinalIgnoreCase))
            return extra;
        // -vulkan e -force-vulkan fazem o mesmo: se um já está, não soma o outro.
        string[] vulkan = ["-vulkan", "-force-vulkan"];
        if (vulkan.Contains(token, StringComparer.OrdinalIgnoreCase)
            && extra.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(t => vulkan.Contains(t, StringComparer.OrdinalIgnoreCase)))
            return extra;
        return (extra.Trim() + " " + token).Trim();
    }

    /// <summary>Linha de argumentos do perfil (modo de tela, resolução, Hz e extras) no jeito da engine.</summary>
    public static string Build(LaunchProfile profile, string style)
    {
        var p = profile.Normalize();
        var a = new List<string>();
        int w = 0, h = 0;
        if (Res().Match(p.Res) is { Success: true } m)
        {
            w = int.Parse(m.Groups[1].Value);
            h = int.Parse(m.Groups[2].Value);
        }
        switch (style)
        {
            case "unity":
                if (p.WinMode == "full") a.Add("-screen-fullscreen 1");
                else if (p.WinMode == "window") a.Add("-screen-fullscreen 0");
                else if (p.WinMode == "borderless") a.Add("-popupwindow");
                if (w > 0) a.Add($"-screen-width {w} -screen-height {h}");
                break;
            case "unreal":
                if (p.WinMode == "full") a.Add("-fullscreen");
                else if (p.WinMode is "window" or "borderless") a.Add("-windowed");
                if (w > 0) a.Add($"-ResX={w} -ResY={h}");
                break;
            default: // source / CS2
                if (p.WinMode == "full") a.Add("-fullscreen");
                else if (p.WinMode == "window") a.Add("-windowed");
                else if (p.WinMode == "borderless") a.Add("-windowed -noborder");
                if (w > 0) a.Add($"-w {w} -h {h}");
                if (p.Hz > 0) a.Add($"-freq {p.Hz}");
                break;
        }
        if (p.Extra.Length > 0)
            a.Add(p.Extra);
        return string.Join(" ", a);
    }

    /// <summary>
    /// Engine pela pasta do jogo: Unity tem UnityPlayer.dll ou a pasta "*_Data"; Unreal tem "Engine\Binaries" ou um
    /// .exe dentro de "Binaries\Win64"; Valve (Source) tem gameinfo.txt, .vpk ou "game\bin\win64". Sem nenhum sinal
    /// devolve "generic": o AfsBench não chuta a engine nem mostra atalhos de uma engine que o jogo pode não ter.
    /// </summary>
    public static string GuessStyle(IEnumerable<string> relativeFiles)
    {
        var files = relativeFiles.Select(f => f.Replace('/', '\\')).ToList();
        if (files.Any(f => f.EndsWith("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase)
                           || f.Contains("_Data\\globalgamemanagers", StringComparison.OrdinalIgnoreCase)))
            return "unity";
        if (files.Any(f => f.StartsWith("Engine\\Binaries\\", StringComparison.OrdinalIgnoreCase)
                           || f.Contains("\\Binaries\\Win64\\", StringComparison.OrdinalIgnoreCase)))
            return "unreal";
        if (files.Any(f => f.EndsWith("gameinfo.txt", StringComparison.OrdinalIgnoreCase)
                           || f.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase)
                           || f.Contains("game\\bin\\win64\\", StringComparison.OrdinalIgnoreCase)
                           || f.EndsWith("steam.inf", StringComparison.OrdinalIgnoreCase)))
            return "source";
        return "generic";
    }

    /// <summary>
    /// Link da Steam com argumentos (steam://run/&lt;id&gt;//&lt;args&gt;/); null se não é um jogo da Steam. A Steam
    /// pergunta uma vez se aceita abrir com esses argumentos.
    /// </summary>
    public static string? SteamRunUri(string? launchUri, string args)
    {
        if (launchUri is null || SteamId().Match(launchUri) is not { Success: true } m)
            return null;
        return args.Length == 0 ? launchUri : $"steam://run/{m.Groups[1].Value}//{Uri.EscapeDataString(args)}/";
    }

    /// <summary>
    /// "Otimizações de tela cheia" na aba Compatibilidade do .exe: o valor novo do registro (null = apagar).
    /// Mantém as outras opções que já estavam lá (ex.: executar como administrador).
    /// </summary>
    public static string? CompatFlags(string? current, bool disableFso)
    {
        const string flag = "DISABLEDXMAXIMIZEDWINDOWEDMODE";
        var tokens = (current ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => t != "~").ToList();
        if (disableFso && !tokens.Contains(flag))
            tokens.Add(flag);
        if (!disableFso)
            tokens.Remove(flag);
        return tokens.Count == 0 ? null : "~ " + string.Join(" ", tokens);
    }

    [GeneratedRegex(@"^(\d{3,4})x(\d{3,4})$")]
    private static partial Regex Res();

    [GeneratedRegex(@"^steam://rungameid/([0-9]+)\z")]
    private static partial Regex SteamId();
}
