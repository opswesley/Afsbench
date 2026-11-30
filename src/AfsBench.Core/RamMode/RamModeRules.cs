using AfsBench.Core.Optimization;

namespace AfsBench.Core.RamMode;

/// <summary>Serviço do Windows que o Modo RAM para (só para: o tipo de início nunca muda, então reiniciar o PC devolve tudo).</summary>
public sealed record RamServiceRule(string Name, string Display, string Reason);

/// <summary>
/// Dados do Modo RAM: quem nunca fecha (com o motivo) e quais serviços param. Parte da lista de proteção do modo jogo
/// (<see cref="BackgroundAppRules"/>), mas aqui lojas, launchers e o Discord <b>fecham</b>: o dono quer o PC só com o jogo.
/// </summary>
public static class RamModeRules
{
    /// <summary>Protegidos no modo jogo que o Modo RAM fecha de propósito (lojas, launchers e chat).</summary>
    public static IReadOnlySet<string> ClosableHere { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Discord", "Spotify", "steam", "steamwebhelper", "steamservice", "EpicGamesLauncher", "EpicWebHelper",
        "RiotClientServices", "RiotClientUx", "RiotClientCrashHandler", "LeagueClient", "LeagueClientUx", "LeagueClientUxRender",
        "Riot Client", "Battle.net", "Agent", "EADesktop", "EABackgroundService", "Ubisoft Connect", "UbisoftConnect", "upc",
        "GalaxyClient", "XboxPcApp",
        // Anti-cheat de outro jogo (Vanguard, do Valorant): o jogo do Modo RAM não usa.
        "vgtray",
    };

    private static readonly (string Reason, string[] Names)[] ExtraGroups =
    [
        ("Gerenciador de Tarefas: sua saída de emergência se algo travar.", ["Taskmgr"]),
        ("Programa de IA (Claude, Codex, ChatGPT): fechar derruba o assistente que está trabalhando.",
            ["claude", "codex", "ChatGPT", "chatgpt"]),
        ("Sua live: OBS, Streamlabs e TikTok LIVE Studio.", ["obs64", "obs32", "obs", "Streamlabs OBS", "Streamlabs Desktop",
            "TikTok LIVE Studio", "TikTokLIVEStudio"]),
        ("Acesso remoto: fechar corta o controle do PC de longe.",
            ["HopToDesk", "AnyDesk", "Parsec", "parsecd", "TeamViewer", "RustDesk"]),
        ("Áudio da live (Voicemeeter): fechar muda o som na hora.", ["voicemeeter", "voicemeeter8", "voicemeeter8x64", "voicemeeterpro"]),
        ("Ferramenta que as IAs usam por trás (Claude e Codex rodam comandos e a memória com ela): fechar derruba o assistente.",
            ["bun", "uv", "uvx", "node_repl", "deno"]),
    ];

    /// <summary>
    /// Pastas cujos programas nunca fecham, qualquer que seja o nome: tudo o que o Claude, o Codex e o ChatGPT instalam
    /// e rodam por trás (servidores de memória, ferramentas, o próprio shell do Git que eles usam).
    /// </summary>
    private static readonly (string Part, string Reason)[] KeepFolders =
    [
        (@"\Packages\Claude_", "Peça do Claude (roda por trás dele): fechar derruba o assistente."),
        (@"\WindowsApps\Claude_", "Peça do Claude (roda por trás dele): fechar derruba o assistente."),
        (@"\AnthropicClaude\", "Peça do Claude (roda por trás dele): fechar derruba o assistente."),
        (@"\.claude\", "Peça do Claude (roda por trás dele): fechar derruba o assistente."),
        (@"\.claude-mem\", "Memória do Claude: fechar derruba o assistente."),
        (@"\WindowsApps\OpenAI.", "Peça do Codex ou do ChatGPT (roda por trás): fechar derruba o assistente."),
        (@"\Packages\OpenAI.", "Peça do Codex ou do ChatGPT (roda por trás): fechar derruba o assistente."),
        (@"\.codex\", "Peça do Codex (roda por trás dele): fechar derruba o assistente."),
        (@"\Git\usr\bin\", "Ferramenta do Git que as IAs usam para trabalhar: fechar interrompe o que estiver rodando."),
        (@"\Git\bin\", "Ferramenta do Git que as IAs usam para trabalhar: fechar interrompe o que estiver rodando."),
        (@"\Git\mingw64\", "Ferramenta do Git que as IAs usam para trabalhar: fechar interrompe o que estiver rodando."),
    ];

    /// <summary>Por que um programa nunca fecha pela pasta onde está; null quando a pasta não protege.</summary>
    public static string? KeepReasonForPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        foreach (var (part, why) in KeepFolders)
            if (path.Contains(part, StringComparison.OrdinalIgnoreCase))
                return why;
        return null;
    }

    /// <summary>Começos de nome que também ficam abertos (os ajudantes de cada programa: claude-helper, TeamViewer_Desktop...).</summary>
    private static readonly (string Prefix, string Reason)[] Prefixes =
    [
        ("claude", "Programa de IA (Claude): fechar derruba o assistente que está trabalhando."),
        ("codex", "Programa de IA (Codex): fechar derruba o assistente que está trabalhando."),
        ("chatgpt", "Programa de IA (ChatGPT): fechar derruba o assistente que está trabalhando."),
        ("voicemeeter", "Áudio da live (Voicemeeter): fechar muda o som na hora."),
        ("obs-", "Sua live (OBS): fechar derruba a transmissão."),
        ("streamlabs", "Sua live (Streamlabs): fechar derruba a transmissão."),
        ("tiktok", "Sua live (TikTok LIVE Studio): fechar derruba a transmissão."),
        ("teamviewer", "Acesso remoto: fechar corta o controle do PC de longe."),
        ("anydesk", "Acesso remoto: fechar corta o controle do PC de longe."),
        ("hoptodesk", "Acesso remoto: fechar corta o controle do PC de longe."),
        ("rustdesk", "Acesso remoto: fechar corta o controle do PC de longe."),
        ("parsec", "Acesso remoto: fechar corta o controle do PC de longe."),
    ];

    /// <summary>Nome do processo sem ".exe" e sem espaços nas pontas (o que o usuário digita e o que o Windows informa).</summary>
    public static string Normalize(string name)
    {
        var n = name.Trim();
        return n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n[..^4].TrimEnd() : n;
    }

    /// <summary>Nomes exatos que nunca fecham, com o motivo.</summary>
    public static IReadOnlyDictionary<string, string> KeepReasons { get; } = BuildKeep();

    private static Dictionary<string, string> BuildKeep()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, reason) in BackgroundAppRules.ProtectedReasons)
            if (!ClosableHere.Contains(name))
                map[name] = reason;
        foreach (var (reason, names) in ExtraGroups)
            foreach (var n in names)
                map[n] = reason;
        return map;
    }

    /// <summary>Por que este programa nunca fecha no Modo RAM; null quando pode fechar.</summary>
    public static string? KeepReason(string name)
    {
        var n = Normalize(name);
        if (KeepReasons.TryGetValue(n, out var reason))
            return reason;
        foreach (var (prefix, why) in Prefixes)
            if (n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return why;
        return null;
    }

    /// <summary>
    /// Serviços que param enquanto o modo está ligado. Só param, nunca mudam o tipo de início. A ordem é a de parar:
    /// quem depende de outro vem antes dele (XblAuthManager por último). Fora da lista de propósito: áudio, rede, DHCP, DNS,
    /// WMI (Winmgmt, o AfsBench usa), EventLog (o AfsBench lê), PlugPlay, energia, driver da placa de vídeo, temas, área de
    /// transferência, teclado e caneta, Defender, RPC e o que o HopToDesk e o AnyDesk usam.
    /// </summary>
    public static IReadOnlyList<RamServiceRule> Services { get; } =
    [
        new("SysMain", "SysMain (pré-carregamento)", "Pré-carrega programas na RAM por antecedência e disputa o disco com o jogo."),
        new("WSearch", "Busca do Windows (indexação)", "Indexa arquivos em segundo plano e usa disco e processador."),
        new("DiagTrack", "Telemetria", "Envia dados de uso para a Microsoft."),
        new("DoSvc", "Otimização de Entrega", "Usa internet e disco para compartilhar atualizações."),
        new("BITS", "Downloads em segundo plano", "Baixa atualizações em segundo plano e consome a internet."),
        new("wuauserv", "Windows Update", "Só fica parado enquanto o modo está ligado: o Windows não baixa nem instala nada durante o jogo."),
        new("WerSvc", "Relatório de erros", "Monta e envia relatórios de erro do Windows."),
        new("Spooler", "Impressão", "Serviço de impressão: sem impressora em uso, só ocupa memória."),
        new("MapsBroker", "Mapas baixados", "Atualiza mapas offline do Windows."),
        new("PcaSvc", "Assistente de compatibilidade", "Vigia programas antigos para sugerir ajustes."),
        new("XblGameSave", "Xbox: jogos salvos na nuvem", "Sincroniza jogos salvos do Xbox; não serve a um jogo avulso."),
        new("XboxNetApiSvc", "Xbox: rede", "Rede do Xbox; não serve a um jogo avulso."),
        new("XblAuthManager", "Xbox: login", "Login do Xbox; não serve a um jogo avulso (jogo da Xbox ou do Game Pass precisa dele)."),
        new("lfsvc", "Localização", "Serviço de localização geográfica do Windows."),
        // Serviços de outros programas que rodam por trás sem precisar (conferidos no PC do Lucas em 30/11). Também só
        // param: voltam ao desligar o modo ou ao reiniciar. Ficam de fora de propósito: Cloudflare WARP (VPN), os do
        // Claude e do Codex, o HopToDesk (acesso remoto) e serviços desconhecidos.
        new("vgc", "Vanguard (anti-cheat do Valorant)", "Só serve para jogos da Riot; o Valorant liga de novo quando abrir."),
        new("Steam Client Service", "Serviço da Steam", "Serve à Steam, que o modo fecha."),
        new("MSI_Center_Service", "MSI Center", "Programa da MSI que fica rodando por trás."),
        new("MSI_Case_Service", "MSI Center: gabinete", "Controle do gabinete pelo MSI Center; as luzes ficam como estão."),
        new("Mystic_Light_Service", "MSI Mystic Light (luzes)", "Controle das luzes RGB; elas ficam no último efeito."),
        new("LightKeeperService", "MSI LightKeeper (luzes)", "Guarda o efeito das luzes RGB; elas ficam como estão."),
    ];
}
