// Catálogo de jogos (lido em 2026-12-18). Requisitos oficiais: página de cada jogo na Steam (store.steampowered.com/app/<SteamAppId>,
// via store.steampowered.com/api/appdetails) e ea.com/games/ea-sports-fc/fc-27/system-requirements. Lançamento do FC 27: 24/09/2026.
// GTA VI: lançado só em consoles (19/11/2026, fonte: Wikipédia "2026 in video games" e imprensa); a Rockstar não publicou requisitos
// de PC, então a entrada é uma ESTIMATIVA marcada (Estimated) e a tela avisa.
// Como calibrar (mesmo critério em todo jogo novo): GpuRef = 6000 / índice da placa "recomendada" na GpuTable (recomendada = 60 FPS
// em 1080p/Alto; se a Steam diz 1440p, usa-se 8333 em vez de 6000; se diz 30 FPS ou usa upscaling, ajusta-se pelo fator do
// upscaling; jogos competitivos de tiro miram em ~90 FPS). CpuCap = 9600 / índice do processador recomendado na CpuTable
// (o mais fraco entre as opções). Séries anuais (CoD, EA FC) repetem o valor do irmão com a mesma exigência.
// Lote de 2026-12-18 (requisitos "recomendados" lidos de store.steampowered.com/api/appdetails?appids=<id>&cc=br em 2026-12-18):
// S.T.A.L.K.E.R. 2 (1643320), Indiana Jones (2677660), Space Marine 2 (2183900), Palworld (1623730), Elden Ring Nightreign (2622380),
// Delta Force (2507950), Ghost of Tsushima (2215430), The Last of Us Part I (1888930), Spider-Man 2 (2651280), Armored Core VI (1888160),
// Battlefield 2042 (1517290), Resident Evil 4 (2050650), Dragon's Dogma 2 (2054970), FF VII Rebirth (2909400), Star Wars Outlaws (2842040),
// Avowed (2457220), Path of Exile 2 (2694490), Dying Light 2 (534380), Atomic Heart (668580). Mesmo critério acima; quando a Steam não
// diz a resolução ou os FPS, vale 1080p/60 FPS/Alto; Delta Force (tiro competitivo) mira ~90 FPS. Processadores fora da tabela
// (i7-11700, i5-8400, i5-10700 e parecidos) entram com o índice do vizinho mais próximo. Lies of P ficou de fora: a Steam só
// lista uma máquina fraca como "recomendada", sem meta de FPS.
// GTA VI (ports da comunidade): sem requisito oficial; os números vêm das PRÓPRIAS partidas do dono do AfsBench (Ryzen 7 5700X,
// índice 77, e RTX 5060, índice 85, em 1920x1080): média ponderada pelo tempo jogado das sessões longas (5 min ou mais, placa
// trabalhando, sem trava de 60 FPS, janela de 1080p) dos ports "larp" (~32 h, ~70 FPS médio, 1% baixo ~21) e "vodka" (~15 h, ~68 FPS,
// 1% baixo ~12); conjunto ~69 FPS médio, com os ajustes misturados (o ajuste do port variou, inclusive DLSS Qualidade em 2K). Em 1080p/Alto:
// GpuRef = 69 / 0,85 = 81 e CpuCap = 95 (a CPU limita só um pouco acima, ~73 FPS, pois a placa ficou em ~75% de uso). O estimador
// devolve 1% baixo = 75% da média (~52), bem acima do medido (~12 a 21): vale só a média. Guia grosseiro, não requisito.
// Adaptado de ResetExplode (MIT): GameCatalog.cs e BottleneckAnalyzer.Balance.
// Mudanças: tabelas com Xeon, processadores antigos e placas antigas (RX 500, RX 5000, GTX 900/1000, GT 710...),
// índice calibrado pelos benchmarks do próprio AfsBench quando a peça não está na tabela, sem a API da HowManyFPS.
namespace AfsBench.Core.Games;

/// <summary>
/// Jogo do catálogo. Valores de referência APROXIMADOS (de benchmarks públicos): GpuRef = FPS médio em 1080p/Alto numa
/// RTX 4070 (índice 100); CpuCap = teto de FPS pelo processador num Ryzen 7 7700X (índice 100); EngineCap = trava do jogo.
/// </summary>
public sealed record CatalogGame(string Name, string Genre, double GpuRef, double CpuCap, double EngineCap = 0)
{
    /// <summary>Id do jogo na Steam: a capa vertical oficial vem de lá (veja <see cref="GameCovers"/>).</summary>
    public int? SteamAppId { get; init; }

    /// <summary>Id na Microsoft Store, para os jogos que não estão na Steam.</summary>
    public string? MsStoreId { get; init; }

    /// <summary>Ano de lançamento no PC (mostrado ao lado do tipo do jogo).</summary>
    public int Year { get; init; }

    /// <summary>Jogo sem requisitos oficiais no PC: os números são uma estimativa e a tela avisa.</summary>
    public bool Estimated { get; init; }

    /// <summary>De onde saem os números de um jogo Estimated sem requisito oficial ("estimado pelas suas partidas"); null = só chute.</summary>
    public string? EstimateBasis { get; init; }

    /// <summary>Jogo que o usuário adicionou à mão (veja <see cref="AfsBench.Core.Settings.CustomEstimateGame"/>).</summary>
    public bool Custom { get; init; }
}

public enum FpsLimiter { Gpu, Cpu, Engine, UserCap }

public sealed record FpsEstimate(double Avg, double Low1, FpsLimiter Limiter);

/// <summary>Índice de uma peça e de onde veio (tabela, benchmark do AfsBench ou chute padrão).</summary>
public sealed record PartIndex(double Value, string Source);

public static class FpsEstimator
{
    public static IReadOnlyList<string> Resolutions { get; } = ["1920x1080", "2560x1440", "3840x2160"];
    public static IReadOnlyList<string> Presets { get; } = ["Baixo", "Médio", "Alto", "Ultra"];
    public static IReadOnlyList<string> Upscalings { get; } = ["Desligado", "Quality", "Performance"];
    /// <summary>Limite de FPS do jogador (no jogo, V-Sync ou no driver); 0 = sem limite.</summary>
    public static IReadOnlyList<int> Caps { get; } = [0, 60, 75, 120, 144, 165, 240];

    // Escrito por lote; o catálogo mostrado fica do ano mais novo para o mais antigo (a ordem dentro do mesmo ano se mantém).
    private static readonly CatalogGame[] Catalog =
    [
        // 2027
        new("Lords of the Fallen II", "RPG de ação", 54, 150) { SteamAppId = 4767480, Year = 2027 },
        new("Tomb Raider: Legacy of Atlantis", "Aventura / ação", 43, 125) { SteamAppId = 3558670, Year = 2027 },
        new("Fable", "RPG de ação", 77, 130) { SteamAppId = 2769570, Year = 2027 },
        // 2026
        new("Call of Duty: Modern Warfare 4", "FPS", 135, 210) { SteamAppId = 4435490, Year = 2026 },
        new("EA SPORTS FC 27", "Esporte", 220, 260) { SteamAppId = 4080220, Year = 2026 },
        new("CONTROL Resonant", "Ação", 77, 145) { SteamAppId = 3669870, Year = 2026 },
        new("Gears of War: E-Day", "Ação / tiro", 77, 130) { SteamAppId = 3010850, Year = 2026 },
        new("Phantom Blade Zero", "Ação", 77, 125) { SteamAppId = 4115450, Year = 2026 },
        new("Halo: Campaign Evolved", "FPS", 49, 100) { SteamAppId = 2806050, Year = 2026 },
        new("Assassin's Creed Black Flag Resynced", "Ação mundo aberto", 100, 150) { SteamAppId = 3751950, Year = 2026 },
        new("The Blood of Dawnwalker", "RPG de ação", 86, 125) { SteamAppId = 3751260, Year = 2026 },
        new("007 First Light", "Ação / furtivo", 77, 110) { SteamAppId = 3768760, Year = 2026 },
        new("Forza Horizon 6", "Corrida", 77, 125) { SteamAppId = 2483190, Year = 2026 },
        new("Crimson Desert", "RPG mundo aberto", 75, 130) { SteamAppId = 3321460, Year = 2026 },
        new("Resident Evil Requiem", "Terror / ação", 67, 145) { SteamAppId = 3764200, Year = 2026 },
        new("Death Stranding 2: On the Beach", "Ação", 70, 130) { SteamAppId = 3280350, Year = 2026 },
        new("Marathon", "Extração PvP", 98, 240) { SteamAppId = 3065800, Year = 2026 },
        // Antes do "GTA VI": o nome jogado "GTA VI (ports ...)" acha este primeiro.
        new("GTA VI (ports da comunidade)", "Mundo aberto", 81, 95) { Year = 2026, Estimated = true, EstimateBasis = "estimado pelas suas partidas" },
        new("GTA VI", "Mundo aberto", 55, 90) { Year = 2026, Estimated = true },
        // 2025

        new("Elden Ring Nightreign", "Ação cooperativa", 143, 145) { SteamAppId = 2622380, Year = 2025 },
        new("Marvel's Spider-Man 2", "Ação mundo aberto", 109, 185) { SteamAppId = 2651280, Year = 2025 },
        new("Final Fantasy VII Rebirth", "RPG de ação", 68, 152) { SteamAppId = 2909400, Year = 2025 },
        new("Avowed", "RPG de ação", 54, 137) { SteamAppId = 2457220, Year = 2025 },        new("EA SPORTS FC 26", "Esporte", 220, 260) { SteamAppId = 3405690, Year = 2025 },
        new("Call of Duty: Black Ops 7", "FPS", 135, 210) { SteamAppId = 3606480, Year = 2025 },
        new("ARC Raiders", "Extração PvPvE", 87, 220) { SteamAppId = 1808500, Year = 2025 },
        new("The Outer Worlds 2", "RPG", 54, 126) { SteamAppId = 1449110, Year = 2025 },
        new("Dying Light: The Beast", "Terror / ação", 70, 100) { SteamAppId = 3008130, Year = 2025 },
        new("Mafia: The Old Country", "Ação mundo aberto", 68, 120) { SteamAppId = 1941540, Year = 2025 },
        new("DOOM: The Dark Ages", "FPS", 85, 125) { SteamAppId = 3017860, Year = 2025 },
        new("SILENT HILL f", "Terror", 75, 150) { SteamAppId = 2947440, Year = 2025 },
        new("Clair Obscur: Expedition 33", "RPG", 77, 120) { SteamAppId = 1903340, Year = 2025 },
        new("The Elder Scrolls IV: Oblivion Remastered", "RPG", 75, 145) { SteamAppId = 2623190, Year = 2025 },
        new("Kingdom Come: Deliverance II", "RPG mundo aberto", 60, 89) { SteamAppId = 1771300, Year = 2025 },
        new("Battlefield 6", "FPS", 120, 170) { SteamAppId = 2807960, Year = 2025 },
        new("Monster Hunter Wilds", "Ação", 60, 85) { SteamAppId = 2246340, Year = 2025 },
        new("Assassin's Creed Shadows", "Ação mundo aberto", 65, 110) { SteamAppId = 3159330, Year = 2025 },
        new("Borderlands 4", "Looter shooter", 55, 110) { SteamAppId = 1285190, Year = 2025 },
        // 2024

        new("S.T.A.L.K.E.R. 2: Heart of Chornobyl", "Tiro / sobrevivência", 72, 126) { SteamAppId = 1643320, Year = 2024 },
        new("Indiana Jones and the Great Circle", "Aventura / ação", 85, 101) { SteamAppId = 2677660, Year = 2024 },
        new("Warhammer 40,000: Space Marine 2", "Ação / tiro", 85, 120) { SteamAppId = 2183900, Year = 2024 },
        new("Palworld", "Sobrevivência / mundo aberto", 77, 126) { SteamAppId = 1623730, Year = 2024 },
        new("Delta Force", "FPS tático", 281, 240) { SteamAppId = 2507950, Year = 2024 },
        new("Ghost of Tsushima", "Ação mundo aberto", 125, 175) { SteamAppId = 2215430, Year = 2024 },
        new("Dragon's Dogma 2", "RPG de ação", 74, 143) { SteamAppId = 2054970, Year = 2024 },
        new("Star Wars Outlaws", "Ação mundo aberto", 62, 152) { SteamAppId = 2842040, Year = 2024 },
        new("Path of Exile 2", "RPG de ação", 125, 148) { SteamAppId = 2694490, Year = 2024 },        new("Call of Duty: Black Ops 6", "FPS", 140, 220) { SteamAppId = 4384550, Year = 2024 },
        new("Marvel Rivals", "FPS heroico", 110, 160) { SteamAppId = 2767030, Year = 2024 },
        new("Black Myth: Wukong", "Ação", 70, 140) { SteamAppId = 2358720, Year = 2024 },
        new("God of War Ragnarök", "Ação", 110, 170) { SteamAppId = 2322010, Year = 2024 },
        new("Helldivers 2", "Cooperativo", 90, 110) { SteamAppId = 553850, Year = 2024 },
        // 2023

        new("The Last of Us Part I", "Ação / aventura", 100, 152) { SteamAppId = 1888930, Year = 2023 },
        new("Armored Core VI", "Ação", 182, 185) { SteamAppId = 1888160, Year = 2023 },
        new("Resident Evil 4", "Terror / ação", 130, 152) { SteamAppId = 2050650, Year = 2023 },
        new("Atomic Heart", "Ação / tiro", 108, 175) { SteamAppId = 668580, Year = 2023 },        new("Counter-Strike 2", "FPS competitivo", 340, 420) { SteamAppId = 730, Year = 2023 },
        new("Baldur's Gate 3", "RPG", 110, 120) { SteamAppId = 1086940, Year = 2023 },
        new("Hogwarts Legacy", "RPG de ação", 90, 120) { SteamAppId = 990080, Year = 2023 },
        new("Starfield", "RPG espacial", 65, 90) { SteamAppId = 1716740, Year = 2023 },
        new("Alan Wake 2", "Terror / ação", 60, 140) { MsStoreId = "9PNZH065X7PV", Year = 2023 },
        // 2022

        new("Dying Light 2", "Terror / ação", 143, 160) { SteamAppId = 534380, Year = 2022 },        new("Overwatch 2", "FPS heroico", 280, 380) { SteamAppId = 2357570, Year = 2022 },
        new("Elden Ring", "RPG de ação", 110, 140, 60) { SteamAppId = 1245620, Year = 2022 },
        // 2021

        new("Battlefield 2042", "FPS", 100, 185) { SteamAppId = 1517290, Year = 2021 },        new("Forza Horizon 5", "Corrida", 140, 200) { SteamAppId = 1551360, Year = 2021 },
        // 2020
        new("VALORANT", "FPS competitivo", 600, 650) { MsStoreId = "9N1NLJK9SKRN", Year = 2020 },
        new("Call of Duty: Warzone", "Battle royale", 130, 200) { SteamAppId = 1962663, Year = 2020 },
        new("Cyberpunk 2077", "RPG mundo aberto", 95, 150) { SteamAppId = 1091500, Year = 2020 },
        // 2019
        new("Apex Legends", "Battle royale", 220, 300) { SteamAppId = 1172470, Year = 2019 },
        new("Red Dead Redemption 2", "Mundo aberto", 95, 160) { SteamAppId = 1174180, Year = 2019 },
        // 2017
        new("Fortnite", "Battle royale", 160, 250) { MsStoreId = "BT5P2X999VH2", Year = 2017 },
        new("PUBG: Battlegrounds", "Battle royale", 180, 220) { SteamAppId = 578080, Year = 2017 },
        // 2015
        new("Rainbow Six Siege", "FPS tático", 350, 430) { SteamAppId = 359550, Year = 2015 },
        new("Rocket League", "Esporte", 400, 450) { SteamAppId = 252950, Year = 2015 },
        new("GTA V", "Mundo aberto", 160, 190) { SteamAppId = 271590, Year = 2015 },
        new("The Witcher 3: Wild Hunt", "RPG", 120, 160) { SteamAppId = 292030, Year = 2015 },
        // 2013
        new("Dota 2", "MOBA", 260, 280) { SteamAppId = 570, Year = 2013 },
        // 2011
        new("Minecraft", "Sandbox", 300, 340) { MsStoreId = "9NBLGGH2JHXJ", Year = 2011 },
        // 2009
        new("League of Legends", "MOBA", 420, 480) { MsStoreId = "9PB301R051CQ", Year = 2009 },
        // Lote de 2026-12-19 (requisitos "recomendados" lidos de store.steampowered.com/api/appdetails?appids=<id>&cc=br em 2026-12-19, mesmo critério
        // do topo do arquivo; a placa e o processador mais fracos entre as opções da Steam, o processador por geração quando fora da tabela;
        // tiro competitivo mira ~90 FPS; jogos que travam em 60 levam a trava no último número). Silent Hill 2 foi lido à mão (a Steam escreve "2080RTX").
        // Ficaram de fora: Warframe e Hades II (a Steam não lista requisito recomendado) e Valheim (processador sem modelo).
        new("Enshrouded", "Sobrevivência", 88, 175) { SteamAppId = 1203620, Year = 2026 },
        new("TEKKEN 8", "Luta", 97, 185, 60) { SteamAppId = 1778820, Year = 2024 },
        new("Horizon Zero Dawn Remastered", "Ação mundo aberto", 109, 155) { SteamAppId = 2561580, Year = 2024 },
        new("Horizon Forbidden West", "Ação mundo aberto", 109, 155) { SteamAppId = 2420110, Year = 2024 },
        new("Sons Of The Forest", "Sobrevivência / terror", 97, 155) { SteamAppId = 1326470, Year = 2024 },
        new("Gray Zone Warfare", "FPS tático", 61, 150) { SteamAppId = 2479810, Year = 2024 },
        new("Once Human", "Sobrevivência", 188, 166) { SteamAppId = 2139460, Year = 2024 },
        new("SILENT HILL 2", "Terror", 75, 155) { SteamAppId = 2124490, Year = 2024 },
        new("Cities: Skylines II", "Construção", 54, 120) { SteamAppId = 949230, Year = 2023 },
        new("Diablo IV", "RPG de ação", 231, 209) { SteamAppId = 2344520, Year = 2023 },
        new("THE FINALS", "FPS", 145, 150) { SteamAppId = 2073850, Year = 2023 },
        new("Street Fighter 6", "Luta", 97, 155, 60) { SteamAppId = 1364780, Year = 2023 },
        new("Mortal Kombat 1", "Luta", 97, 155, 60) { SteamAppId = 1971870, Year = 2023 },
        new("ARK: Survival Ascended", "Sobrevivência", 61, 145) { SteamAppId = 2399830, Year = 2023 },
        new("Forza Motorsport", "Corrida", 61, 141) { SteamAppId = 2440510, Year = 2023 },
        new("Remnant II", "Ação / tiro", 109, 145) { SteamAppId = 1282100, Year = 2023 },
        new("Marvel's Spider-Man Remastered", "Ação mundo aberto", 188, 213) { SteamAppId = 1817070, Year = 2022 },
        new("DEATH STRANDING DIRECTOR'S CUT", "Ação", 182, 240) { SteamAppId = 1850570, Year = 2022 },
        new("Need for Speed Unbound", "Corrida", 109, 155) { SteamAppId = 1846380, Year = 2022 },
        new("Call of Duty: Modern Warfare III", "FPS", 150, 155) { SteamAppId = 1938090, Year = 2022 },
        new("Resident Evil Village", "Terror / ação", 130, 148) { SteamAppId = 1196590, Year = 2021 },
        new("Days Gone", "Ação mundo aberto", 188, 209) { SteamAppId = 1259420, Year = 2021 },
        new("Hell Let Loose", "FPS tático", 273, 155) { SteamAppId = 686810, Year = 2021 },
        new("Sea of Thieves", "Aventura", 86, 213) { SteamAppId = 1172620, Year = 2020 },
        new("Squad", "FPS tático", 150, 132) { SteamAppId = 393380, Year = 2020 },
        new("Phasmophobia", "Terror cooperativo", 109, 148) { SteamAppId = 739630, Year = 2020 },
        new("Destiny 2", "FPS / looter", 194, 274) { SteamAppId = 1085660, Year = 2019 },
        new("Sekiro", "Ação", 214, 274, 60) { SteamAppId = 814380, Year = 2019 },
        new("Assetto Corsa Competizione", "Corrida", 188, 155) { SteamAppId = 805550, Year = 2019 },
        new("Rust", "Sobrevivência", 100, 175) { SteamAppId = 252490, Year = 2018 },
        new("Dark Souls III", "RPG de ação", 194, 240, 60) { SteamAppId = 374320, Year = 2016 },
        new("Skyrim SE", "RPG", 273, 274, 60) { SteamAppId = 489830, Year = 2016 },
        new("Fallout 4", "RPG", 273, 209, 60) { SteamAppId = 377160, Year = 2015 },
        new("Euro Truck Simulator 2", "Simulação", 171, 150) { SteamAppId = 227300, Year = 2012 },
    ];

    public static IReadOnlyList<CatalogGame> Games { get; } = [.. Catalog.OrderByDescending(g => g.Year)];

    /// <summary>
    /// Os jogos do usuário como jogos do catálogo: a exigência do "parecido com" dividida pelo peso (1,6x = pede 60% a
    /// mais, então roda menos). Jogo cujo "parecido com" saiu do catálogo é ignorado.
    /// </summary>
    public static IReadOnlyList<CatalogGame> CustomGames(IEnumerable<AfsBench.Core.Settings.CustomEstimateGame> custom) =>
    [
        .. custom.Select(c => c.Normalized()).OfType<AfsBench.Core.Settings.CustomEstimateGame>()
            .Select(c => (Custom: c, Base: Games.First(g => g.Name == c.SimilarTo)))
            .Select(x => new CatalogGame(x.Custom.Name, "parecido com " + x.Base.Name, x.Base.GpuRef / x.Custom.Heaviness,
                x.Base.CpuCap / x.Custom.Heaviness, x.Base.EngineCap) { Custom = true }),
    ];

    /// <summary>Desempenho relativo em jogos (raster, 1080p), RTX 4070 = 100. Aproximado.</summary>
    public static IReadOnlyList<(string Key, double Index)> GpuTable { get; } =
    [
        ("RTX 5090", 265), ("RTX 5080", 175), ("RTX 5070 Ti", 150), ("RTX 5070", 118), ("RTX 5060 Ti", 95), ("RTX 5060", 85),
        ("RTX 4090", 210), ("RTX 4080 SUPER", 160), ("RTX 4080", 157), ("RTX 4070 Ti SUPER", 136), ("RTX 4070 Ti", 124),
        ("RTX 4070 SUPER", 116), ("RTX 4070", 100), ("RTX 4060 Ti", 82), ("RTX 4060", 70),
        ("RTX 3090 Ti", 135), ("RTX 3090", 125), ("RTX 3080 Ti", 122), ("RTX 3080", 112), ("RTX 3070 Ti", 92), ("RTX 3070", 86),
        ("RTX 3060 Ti", 78), ("RTX 3060", 60), ("RTX 3050", 40),
        ("RTX 2080 Ti", 98), ("RTX 2080 SUPER", 85), ("RTX 2080", 80), ("RTX 2070 SUPER", 76), ("RTX 2070", 68),
        ("RTX 2060 SUPER", 64), ("RTX 2060", 55),
        ("GTX 1660 SUPER", 40), ("GTX 1660 Ti", 41), ("GTX 1660", 38), ("GTX 1650 SUPER", 32), ("GTX 1650", 28),
        ("GTX 1080 Ti", 70), ("GTX 1080", 56), ("GTX 1070 Ti", 50), ("GTX 1070", 46), ("GTX 1060", 33), ("GTX 1050 Ti", 20), ("GTX 1050", 16),
        ("GTX 980 Ti", 48), ("GTX 980", 38), ("GTX 970", 31), ("GTX 960", 20), ("GTX 950", 15), ("GTX 750 Ti", 11),
        ("GT 1030", 9), ("GT 730", 4), ("GT 710", 2.5),
        ("RX 9070 XT", 160), ("RX 9070", 140), ("RX 7900 XTX", 170), ("RX 7900 XT", 150), ("RX 7900 GRE", 128),
        ("RX 7800 XT", 115), ("RX 7700 XT", 98), ("RX 7600 XT", 72), ("RX 7600", 70),
        ("RX 6950 XT", 125), ("RX 6900 XT", 118), ("RX 6800 XT", 112), ("RX 6800", 98), ("RX 6750 XT", 86), ("RX 6700 XT", 82),
        ("RX 6650 XT", 68), ("RX 6600 XT", 65), ("RX 6600", 58), ("RX 6500 XT", 25),
        ("RX 5700 XT", 62), ("RX 5700", 55), ("RX 5600 XT", 48), ("RX 5600", 44), ("RX 5500 XT", 32), ("RX 5500", 28),
        ("RX Vega 64", 47), ("RX Vega 56", 42),
        ("RX 590", 35), ("RX 580", 32), ("RX 570", 28), ("RX 480", 30), ("RX 470", 26), ("RX 560", 15), ("RX 550", 10), ("RX 540", 8),
        ("Arc B580", 80), ("Arc A770", 68), ("Arc A750", 62), ("Arc A380", 22),
        ("Radeon(TM) Graphics", 6), ("Radeon Graphics", 6),
    ];

    /// <summary>Desempenho relativo em jogos limitados pelo processador, Ryzen 7 7700X = 100. Aproximado.</summary>
    public static IReadOnlyList<(string Key, double Index)> CpuTable { get; } =
    [
        ("9950X3D", 138), ("9800X3D", 140), ("7950X3D", 126), ("7900X3D", 127), ("7800X3D", 128), ("5800X3D", 95), ("5700X3D", 90),
        ("9950X", 112), ("9900X", 110), ("9700X", 108), ("9600X", 104), ("7950X", 104), ("7900X", 102), ("7700X", 100),
        ("7700", 97), ("7600X", 96), ("7600", 93), ("5950X", 82), ("5900X", 81), ("5800X", 80), ("5700X", 77), ("5600X", 76), ("5600", 73),
        ("5500", 68), ("5600G", 66), ("4500", 62), ("3700X", 67), ("3600", 65), ("3300X", 60), ("2600", 52), ("1700", 46), ("1600", 45),
        ("285K", 112), ("265K", 108), ("245K", 100), ("14900K", 116), ("14700K", 112), ("14600K", 104), ("13900K", 113),
        ("13700K", 108), ("13600K", 101), ("13400", 84), ("12900K", 98), ("12700K", 95), ("12600K", 90), ("12400", 78), ("12100", 72),
        ("11400", 68), ("10400", 63), ("9400", 60), ("8700K", 66), ("7700K", 58), ("6700K", 55),
        ("i7-4790K", 52), ("i7-4770", 46), ("i5-4590", 42), ("i7-3770K", 42), ("i7-3770", 40), ("i5-3470", 34), ("i7-2600", 35),
        // Xeon (clock em jogo pesa mais que núcleos): Broadwell/Haswell-EP, Sandy/Ivy e os antigos X5600.
        ("E5-1650 v4", 50), ("E5-1650 v3", 48), ("E5-1620 v4", 48),
        ("E5-2667 v4", 45), ("E5-2690 v4", 41), ("E5-2680 v4", 38), ("E5-2697 v4", 40), ("E5-2650 v4", 35), ("E5-2640 v4", 37),
        ("E5-2699 v4", 37), ("E5-2696 v4", 38), ("E5-2630 v4", 35), ("E5-2620 v4", 33),
        ("E5-2667 v3", 43), ("E5-2690 v3", 40), ("E5-2680 v3", 37), ("E5-2678 v3", 36), ("E5-2670 v3", 34), ("E5-2699 v3", 36),
        ("E5-2650 v3", 33), ("E5-2640 v3", 38), ("E5-2620 v3", 32),
        ("E5-2690 v2", 35), ("E5-2680 v2", 32), ("E5-2670 v2", 31), ("E5-2689", 33), ("E5-2670", 26), ("E3-1230 v3", 45),
        ("X5690", 25), ("X5670", 22), ("X5650", 21),
    ];

    /// <summary>
    /// Benchmarks do AfsBench de referência para calibrar peças fora da tabela: o Xeon E5-2667 v4 (índice 45) fez 142 FPS
    /// no "Processador em jogo" e a RTX 5060 (índice 85) fez 4.258 na "Cena de jogo".
    /// </summary>
    public const double CpuGamePerIndex = 142.0 / 45, GpuScenePerIndex = 4258.0 / 85;

    /// <summary>Jogo do catálogo pelo nome jogado ("Minecraft* 1.21.11 - Singleplayer" acha "Minecraft"; "Valorant" acha "VALORANT").</summary>
    public static CatalogGame? Find(string played) =>
        Games.FirstOrDefault(g => NameMatches(played, g.Name))
        ?? LegacyNames.Where(a => NameMatches(played, a.Old)).Select(a => Games.FirstOrDefault(g => g.Name == a.Current)).FirstOrDefault();

    private static bool NameMatches(string played, string name) =>
        played.StartsWith(name, StringComparison.OrdinalIgnoreCase)
        && (played.Length == name.Length || !char.IsLetterOrDigit(played[name.Length]));

    /// <summary>
    /// Nomes antigos que saíram do catálogo mas continuam no histórico de quem jogou: a série da EA chama EA SPORTS FC
    /// desde 2023 (FIFA 25 nunca existiu) e as edições antigas têm a mesma exigência da atual.
    /// </summary>
    public static IReadOnlyList<(string Old, string Current)> LegacyNames { get; } =
    [
        ("EA Sports FC 25", "EA SPORTS FC 26"), ("EA Sports FC 24", "EA SPORTS FC 26"), ("FIFA 25", "EA SPORTS FC 26"),
        ("FIFA 24", "EA SPORTS FC 26"), ("FIFA 23", "EA SPORTS FC 26"),
    ];

    /// <summary>A peça da tabela que o nome é (para saber se duas partidas foram no mesmo processador ou placa).</summary>
    public static string? GpuKey(string? name) => name is null ? null : KeyOf(GpuTable, name) ?? KeyOf(GpuTable, ShortGpuName(name));
    public static string? CpuKey(string? name) => name is null ? null : KeyOf(CpuTable, name);

    /// <summary>Mesma peça: a mesma linha da tabela, ou o mesmo nome quando ela não está na tabela.</summary>
    public static bool SamePart(string? a, string? b, Func<string?, string?> key) =>
        a is not null && b is not null && (key(a) is { } ka ? ka == key(b) : Norm(a) == Norm(b));

    private static string Norm(string s) => string.Join(' ', s.Replace("(R)", "").Replace("(TM)", "").Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static string? KeyOf(IReadOnlyList<(string Key, double Index)> table, string name) =>
        table.Where(t => Matches(table, name, t.Key)).OrderByDescending(t => t.Key.Length).Select(t => t.Key).FirstOrDefault();

    /// <summary>
    /// Chave da tabela dentro do nome. Na tabela de processadores as chaves são só números ("7700"): Ryzen exige a
    /// palavra "Ryzen" e fim de palavra (i7-7700 não é Ryzen 7 7700); Intel só vale fora de Ryzen e sem número colado.
    /// </summary>
    private static bool Matches(IReadOnlyList<(string Key, double Index)> table, string name, string key)
    {
        if (!ReferenceEquals(table, CpuTable) || !char.IsDigit(key[0]))
            return name.Contains(key, StringComparison.OrdinalIgnoreCase);
        var intel = key.EndsWith('K') || key.All(char.IsDigit) && key.Length == 5 || key == "9400";
        if (intel == name.Contains("Ryzen", StringComparison.OrdinalIgnoreCase))
            return false;
        for (var i = name.IndexOf(key, StringComparison.OrdinalIgnoreCase); i >= 0; i = name.IndexOf(key, i + 1, StringComparison.OrdinalIgnoreCase))
        {
            var before = i == 0 || !char.IsLetterOrDigit(name[i - 1]);
            var end = i + key.Length;
            // Intel aceita sufixo de letras (12400F, 13600KF); Ryzen exige fim de palavra
            var after = end >= name.Length || (intel ? !char.IsDigit(name[end]) : !char.IsLetterOrDigit(name[end]));
            if (before && after)
                return true;
        }
        return false;
    }

    public static double? GpuPerf(string gpuName) => Lookup(GpuTable, gpuName) ?? Lookup(GpuTable, ShortGpuName(gpuName));
    public static double? CpuPerf(string cpuName) => Lookup(CpuTable, cpuName);

    /// <summary>Tabela; senão o benchmark de cena do AfsBench; senão um valor médio (aí o resultado é só um palpite).</summary>
    public static PartIndex GpuIndex(string? name, double? sceneScore) =>
        name is not null && GpuPerf(name) is { } t ? new(t, "tabela")
        : sceneScore is > 0 ? new(sceneScore.Value / GpuScenePerIndex, "seu benchmark de cena")
        : new(50, "palpite (placa fora da tabela e sem benchmark)");

    public static PartIndex CpuIndex(string? name, double? cpuGameScore) =>
        name is not null && CpuPerf(name) is { } t ? new(t, "tabela")
        : cpuGameScore is > 0 ? new(cpuGameScore.Value / CpuGamePerIndex, "seu benchmark de processador em jogo")
        : new(80, "palpite (processador fora da tabela e sem benchmark)");

    /// <summary>A chave mais longa contida no nome vence ("RTX 5070 Ti" antes de "RTX 5070").</summary>
    private static double? Lookup(IReadOnlyList<(string Key, double Index)> table, string name)
    {
        var hit = table.Where(t => Matches(table, name, t.Key)).OrderByDescending(t => t.Key.Length).FirstOrDefault();
        return hit.Key is null ? null : hit.Index;
    }

    public static double ResolutionFactor(string res) => res switch { "2560x1440" => 0.72, "3840x2160" => 0.42, _ => 1.0 };

    public static double PresetFactor(string preset) => preset switch { "Baixo" => 1.6, "Médio" => 1.3, "Ultra" => 0.82, _ => 1.0 };

    /// <summary>Upscaling (DLSS/FSR) só alivia a placa; o ganho cresce com a resolução.</summary>
    public static double UpscalingFactor(string upscaling, string res) => upscaling switch
    {
        "Quality" => res == "1920x1080" ? 1.25 : 1.4,
        "Performance" => res == "1920x1080" ? 1.45 : 1.75,
        _ => 1.0,
    };

    /// <summary>FPS = o menor entre o teto da placa, o teto do processador e a trava do jogo.</summary>
    public static FpsEstimate Estimate(CatalogGame g, double gpuIdx, double cpuIdx, string res, string preset, string upscaling, int userCap = 0)
    {
        var gpuFps = g.GpuRef * gpuIdx / 100 * ResolutionFactor(res) * PresetFactor(preset) * UpscalingFactor(upscaling, res);
        var cpuFps = g.CpuCap * cpuIdx / 100 * (preset == "Baixo" ? 1.1 : preset == "Ultra" ? 0.95 : 1.0);
        var fps = Math.Min(gpuFps, cpuFps);
        var limiter = gpuFps <= cpuFps ? FpsLimiter.Gpu : FpsLimiter.Cpu;
        if (g.EngineCap > 0 && g.EngineCap < fps)
        {
            fps = g.EngineCap;
            limiter = FpsLimiter.Engine;
        }
        if (userCap > 0 && userCap < fps)
        {
            fps = userCap;
            limiter = FpsLimiter.UserCap;
        }
        return new FpsEstimate(Math.Round(fps), Math.Round(fps * 0.75), limiter);
    }

    /// <summary>Equilíbrio teórico: razão placa ÷ processador e o que ela quer dizer.</summary>
    public static (double Ratio, string Text) Balance(double gpuIdx, double cpuIdx)
    {
        var ratio = gpuIdx / cpuIdx;
        var text = ratio switch
        {
            > 1.8 => "Placa muito mais forte que o processador: em boa parte dos jogos o processador vai limitar o FPS, principalmente em 1080p.",
            > 1.3 => "Placa um pouco à frente do processador: jogos competitivos em 1080p tendem a ficar limitados pelo processador; em 1440p e 4K a placa volta a ser o limite.",
            >= 0.7 => "Equilibrado: na maioria dos jogos a placa de vídeo será o limite, que é o ideal.",
            > 0.4 => "Processador mais forte que a placa: a placa de vídeo é o limite. Trocar a placa traria o maior ganho.",
            _ => "Placa muito fraca para este processador: ela limita quase tudo.",
        };
        return (ratio, text);
    }

    /// <summary>Posição de 0 a 1 na barra (escala logarítmica de 0,4× a 2,5×; o meio é equilibrado).</summary>
    public static double BalancePosition(double ratio) =>
        Math.Clamp((Math.Log(ratio) - Math.Log(0.4)) / (Math.Log(2.5) - Math.Log(0.4)), 0, 1);

    /// <summary>"NVIDIA GeForce RTX 5060" vira "RTX 5060".</summary>
    public static string ShortGpuName(string name)
    {
        var s = name.Replace("(TM)", "").Replace("(R)", "");
        foreach (var w in new[] { "NVIDIA", "GeForce", "AMD", "Intel" })
            s = s.Replace(w, "");
        if (s.Contains("Radeon RX"))
            s = s.Replace("Radeon", "");
        s = string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (s.StartsWith("Arc", StringComparison.Ordinal) && s.EndsWith(" Graphics", StringComparison.Ordinal))
            s = s[..^9];
        return s;
    }
}
