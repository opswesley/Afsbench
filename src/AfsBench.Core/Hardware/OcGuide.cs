// Ideia do guia de overclock na BIOS: ResetExplode (MIT), MainWindow.Oc.cs. Aqui com a checagem de compatibilidade
// (chipset + processador), que o Reset não tinha: ele mostrava os passos de Ryzen para qualquer placa.
using System.Text.RegularExpressions;

namespace AfsBench.Core.Hardware;

/// <summary>O que dá para fazer: sim, só uma parte, não, ou não deu para saber.</summary>
public enum OcSupport { Sim, Parcial, Nao, Desconhecido }

/// <summary>Uma linha do quadro de compatibilidade (ex.: "Clock do processador: não, Xeon travado").</summary>
public sealed record OcCheckItem(string What, OcSupport Support, string Why);

/// <summary>Passo do guia: número, título, onde fica na BIOS e o que fazer.</summary>
public sealed record OcStep(string Number, string Title, string Where, string What);

/// <summary>O veredito em quatro níveis: nada dá, só memória e energia, o multiplicador sobe, ou tudo livre.</summary>
public enum OcLevel { Nenhum, Limitado, Bom, Livre }

public sealed record OcGuideResult(string Title, string Summary, string? Chipset, IReadOnlyList<OcCheckItem> Checks, IReadOnlyList<OcStep> Steps)
{
    /// <summary>
    /// Sai das checagens (a primeira é sempre o clock do processador). Nenhuma que dê (sim ou em parte) é Nenhum; se o
    /// multiplicador não sobe, mas memória ou energia dão, é Limitado; multiplicador que sobe é Bom; e só é Livre quando
    /// toda checagem é sim (no Intel os limites de energia são sempre "em parte", então só o Ryzen chega aqui).
    /// </summary>
    /// <summary>Falso quando nenhuma checagem deu resposta (processador não reconhecido): aí "Nenhum" não quer dizer "não dá".</summary>
    public bool Confirmed => Checks.Any(c => c.Support != OcSupport.Desconhecido);

    public OcLevel Level
    {
        get
        {
            static bool Gives(OcCheckItem c) => c.Support is OcSupport.Sim or OcSupport.Parcial;
            if (!Checks.Any(Gives))
                return OcLevel.Nenhum;
            if (Checks[0].Support != OcSupport.Sim)
                return OcLevel.Limitado;
            return Checks.All(c => c.Support == OcSupport.Sim) ? OcLevel.Livre : OcLevel.Bom;
        }
    }
}

/// <summary>
/// Guia de overclock na BIOS pelas regras de cada plataforma: o processador é destravado? O chipset deixa? Só mostra
/// os passos do que é possível; o resto aparece no quadro como "não compatível", com o motivo.
/// </summary>
public static partial class OcGuide
{
    /// <summary>
    /// Chipset pelo nome da placa ("X99-H9S", "PRIME B550M-A", "ROG STRIX Z790-E"); senão pelo ID da ponte ISA da
    /// Intel (PCI\VEN_8086&amp;DEV_xxxx), que entrega o chipset mesmo nas placas chinesas sem nome.
    /// </summary>
    public static string? Chipset(string? boardModel, IEnumerable<string> pciIds)
    {
        if (boardModel is not null && ChipsetInName().Match(boardModel.ToUpperInvariant()) is { Success: true } m)
            return m.Groups[1].Value;
        foreach (var id in pciIds)
        {
            if (IntelLpc().Match(id.ToUpperInvariant()) is not { Success: true } d)
                continue;
            var dev = Convert.ToInt32(d.Groups[1].Value, 16);
            if (dev is >= 0x8D40 and <= 0x8D5F) return "X99";
            if (dev is 0x1D40 or 0x1D41) return "X79";
            if (IntelLpcTable.TryGetValue(dev, out var name)) return name;
        }
        return null;
    }

    // Pontes ISA (LPC/eSPI) da Intel com o chipset certo. As mais novas quase sempre têm o chipset no nome da placa.
    private static readonly Dictionary<int, string> IntelLpcTable = new()
    {
        [0x8C44] = "Z87", [0x8C4A] = "H87", [0x8C50] = "B85", [0x8C5C] = "H81",
        [0x8CC4] = "Z97", [0x8CC6] = "H97",
        [0xA145] = "Z170", [0xA144] = "H170", [0xA148] = "B150", [0xA143] = "H110",
        [0xA2C5] = "Z270", [0xA2C4] = "H270", [0xA2C8] = "B250",
        [0xA305] = "Z390", [0xA304] = "H370", [0xA308] = "B360", [0xA303] = "H310",
    };

    public static OcGuideResult Build(string? cpuName, string? boardMaker, string? boardModel, string? chipset, bool isLaptop)
    {
        var cpu = (cpuName ?? "").Replace("(R)", "").Replace("(TM)", "").Trim();
        var cpuShort = Regex.Replace(Regex.Replace(cpu, @"\s*@.*$|\s+\d+-Core Processor$|\s+Processor$", ""), @"\s+CPU\b", "").Trim();
        var maker = MakerOf(boardMaker, boardModel);
        var boardText = maker switch
        {
            "" => boardModel ?? "placa-mãe",
            "Chinesa" => $"{boardModel} (placa chinesa)",
            _ => $"{maker} {boardModel}",
        };
        var title = $"Overclock na BIOS: {boardText} com {(cpuShort.Length > 0 ? cpuShort : "processador")}";

        if (isLaptop)
            return new(title, "Notebook não tem overclock na BIOS: a fábrica trava tudo. O que dá para fazer é pelo Windows (plano de energia, perfis da placa de vídeo na aba Placa de vídeo).",
                chipset, [new("Clock do processador", OcSupport.Nao, "BIOS de notebook não tem essas opções."),
                          new("Memória (XMP/EXPO)", OcSupport.Nao, "A memória do notebook roda na velocidade que a fábrica definiu.")], []);

        var amd = cpu.Contains("AMD", StringComparison.OrdinalIgnoreCase) || cpu.Contains("Ryzen", StringComparison.OrdinalIgnoreCase);
        var intel = !amd && (cpu.Contains("Intel", StringComparison.OrdinalIgnoreCase) || cpu.Contains("Xeon", StringComparison.OrdinalIgnoreCase)
                             || cpu.Contains("Core", StringComparison.OrdinalIgnoreCase));
        if (amd)
            return Amd(title, cpuShort, maker, chipset);
        if (intel)
            return Intel(title, cpuShort, maker, chipset);
        return new(title, "Não reconheci o processador. Sem saber a plataforma, o AfsBench não sugere ajustes na BIOS.", chipset,
            [new("Compatibilidade", OcSupport.Desconhecido, "Processador não reconhecido.")], []);
    }

    // ---------------- Intel ----------------

    private static OcGuideResult Intel(string title, string cpu, string maker, string? chipset)
    {
        var xeon = cpu.Contains("Xeon", StringComparison.OrdinalIgnoreCase);
        var unlocked = !xeon && UnlockedIntel().IsMatch(cpu);
        var cs = chipset ?? "";
        var ocChipset = cs.StartsWith('Z') || cs is "X58" or "X79" or "X99" or "X299" or "P67";
        // Desde a série 500 (B560, H570) a Intel liberou o XMP nas placas B e H.
        var memChipset = ocChipset || ChipsetNumber(cs) >= 560 || cs.StartsWith('W');
        var checks = new List<OcCheckItem>();
        var steps = new List<OcStep>();

        // Clock do processador
        if (xeon)
            checks.Add(new("Clock do processador", OcSupport.Nao,
                cpu.Contains(" v3", StringComparison.OrdinalIgnoreCase) && cs == "X99"
                    ? "Xeon é travado. Nos Xeon v3 existe o \"turbo unlock\" (BIOS modificada); não é oficial e o AfsBench não recomenda."
                    : "Xeon é travado de fábrica: o multiplicador não sobe em nenhuma placa."));
        else if (!unlocked)
            checks.Add(new("Clock do processador", OcSupport.Nao, $"O {cpu} não é da linha K/KF/KS: o multiplicador é travado."));
        else if (chipset is null)
            checks.Add(new("Clock do processador", OcSupport.Desconhecido, "O processador é destravado, mas não identifiquei o chipset. Só placas Z (ou X) deixam subir o clock."));
        else if (!ocChipset)
            checks.Add(new("Clock do processador", OcSupport.Nao, $"O processador é destravado, mas o chipset {cs} não deixa: só placas Z (ou X) fazem overclock no processador."));
        else
            checks.Add(new("Clock do processador", OcSupport.Sim, $"{cpu} destravado em chipset {cs}."));

        // Memória
        if (xeon)
            checks.Add(new("Memória (XMP)", OcSupport.Nao, "Com Xeon a memória fica na velocidade máxima do processador (ex.: 2400 MT/s nos v4), mesmo com pente mais rápido."));
        else if (chipset is null)
            checks.Add(new("Memória (XMP)", OcSupport.Desconhecido, "Não identifiquei o chipset. Procure XMP no menu de memória: se existir, a placa deixa."));
        else if (memChipset)
            checks.Add(new("Memória (XMP)", OcSupport.Sim, $"O chipset {cs} deixa a memória rodar na velocidade da etiqueta."));
        else
            checks.Add(new("Memória (XMP)", OcSupport.Nao, $"Placas {cs} (B/H antes da série 500) travam a memória na velocidade oficial do processador."));

        // Limites de energia (vale até em processador travado, em muitas placas)
        var powerOk = !xeon || cs == "X99";
        checks.Add(new("Limites de energia (turbo por mais tempo)", powerOk ? OcSupport.Parcial : OcSupport.Desconhecido,
            xeon ? "Algumas placas X99 deixam subir o limite de energia do Xeon para o turbo durar mais. Não sobe o clock máximo."
                 : "Quase toda placa deixa subir o PL1/PL2: o turbo dura mais em tarefas longas. Não passa do clock máximo de fábrica."));

        steps.Add(SaveProfile(maker));
        if (checks[1].Support == OcSupport.Sim)
            steps.Add(new("1", "Ative o perfil da memória (XMP)", Path(maker, "xmp"),
                "Maior ganho em jogos na maioria dos PCs: a memória sai do padrão lento. Depois rode o teste \"CPU + RAM\" na aba Testes ao vivo por 15 min."));
        if (checks[0].Support == OcSupport.Sim)
        {
            steps.Add(new("2", "Suba o multiplicador aos poucos", Path(maker, "intel-ratio"),
                "Comece com +1 ou +2 no multiplicador de todos os núcleos (100 ou 200 MHz). Teste cada passo com o teste de estabilidade. Se travar, volte um passo. Não mexa na tensão no começo."));
            steps.Add(new("3", "Tensão só se precisar", Path(maker, "intel-voltage"),
                "Se precisar de mais tensão, suba de 0,01 V em 0,01 V. Pare em 1,35 V (processadores de 12ª geração para cima: 1,30 V) e fique de olho na temperatura: abaixo de 90 °C no teste."));
        }
        if (powerOk)
            steps.Add(new((steps.Count).ToString(), "Limites de energia", Path(maker, "intel-power"),
                xeon ? "Procure \"Package Power Limit\" ou \"TDP\": se a placa deixar, suba o limite longo (PL1) até o do limite curto. O Xeon segura o turbo de todos os núcleos por mais tempo. Olhe a temperatura no teste."
                     : "Suba o PL1 até o valor do PL2 (ou o que o cooler aguentar). O turbo dura mais em tarefas longas. Olhe a temperatura no teste."));

        var cpuOc = checks[0].Support;
        var summary = cpuOc switch
        {
            OcSupport.Sim => "Compatível: dá para fazer overclock no processador e na memória. Uma mudança por vez, e teste depois de cada uma.",
            _ when xeon => "Overclock do processador não é compatível: Xeon é travado. Abaixo, só o que dá para ajustar nesta plataforma.",
            OcSupport.Nao => "Overclock do processador não é compatível com este conjunto. Abaixo, só o que dá para ajustar.",
            _ => "Não deu para confirmar tudo. Abaixo, o que costuma dar nesta plataforma: se a opção não existir na sua BIOS, a placa não deixa.",
        };
        return new(title, summary, chipset, checks, Numbered(steps));
    }

    // ---------------- AMD ----------------

    private static OcGuideResult Amd(string title, string cpu, string maker, string? chipset)
    {
        var cs = chipset ?? "";
        var ryzen = cpu.Contains("Ryzen", StringComparison.OrdinalIgnoreCase);
        var x3d5000 = Regex.IsMatch(cpu, @"\b5\d00X3D\b", RegexOptions.IgnoreCase);
        var x3d7000 = Regex.IsMatch(cpu, @"\b7\d00X3D\b", RegexOptions.IgnoreCase);
        var noOcChipset = cs is "A320" or "A520" or "A620";
        var checks = new List<OcCheckItem>();
        var steps = new List<OcStep>();

        if (!ryzen)
            checks.Add(new("Clock do processador", OcSupport.Desconhecido, "Processador AMD antigo (FX, Athlon, A-series): o AfsBench não tem guia para ele."));
        else if (noOcChipset)
            checks.Add(new("Clock do processador", OcSupport.Nao, $"O chipset {cs} não deixa overclock no processador (nem PBO). Placas B e X deixam."));
        else if (x3d5000)
            checks.Add(new("Clock do processador", OcSupport.Nao, "Os Ryzen 5000X3D são travados: sem multiplicador e sem PBO. Em BIOS novas dá para usar o Curve Optimizer (undervolt)."));
        else if (x3d7000)
            checks.Add(new("Clock do processador", OcSupport.Parcial, "Os Ryzen 7000X3D não sobem o multiplicador, mas aceitam PBO e Curve Optimizer."));
        else if (chipset is null)
            checks.Add(new("Clock do processador", OcSupport.Desconhecido, "Não identifiquei o chipset. Em placas B e X dá; em A320/A520/A620 não."));
        else
            checks.Add(new("Clock do processador", OcSupport.Sim, $"Ryzen é destravado e o chipset {cs} deixa (PBO e Curve Optimizer)."));

        checks.Add(chipset is null
            ? new("Memória (XMP/EXPO)", OcSupport.Desconhecido, "Não identifiquei o chipset. Procure EXPO/XMP/DOCP no menu de memória.")
            : new("Memória (XMP/EXPO)", OcSupport.Sim, $"O chipset {cs} deixa a memória rodar na velocidade da etiqueta (até em A320/A520)."));

        steps.Add(SaveProfile(maker));
        if (checks[1].Support != OcSupport.Nao)
            steps.Add(new("1", "Ative o perfil da memória (EXPO/XMP/DOCP)", Path(maker, "expo"),
                "Maior ganho em jogos na maioria dos PCs. Depois rode o teste \"CPU + RAM\" na aba Testes ao vivo por 15 min."));
        var cpuOc = checks[0].Support;
        if (cpuOc is OcSupport.Sim or OcSupport.Parcial)
        {
            steps.Add(new("2", "Precision Boost Overdrive (PBO)", Path(maker, "pbo"),
                "PBO em Advanced e os limites em Motherboard: o boost dura mais tempo. Teste com o teste de estabilidade."));
            steps.Add(new("3", "Curve Optimizer (undervolt)", Path(maker, "pbo") + " → Curve Optimizer",
                "All Cores → Negative → 10. Teste. Se passar, tente 15, 20... até falhar e volte 5. Roda mais frio e costuma ganhar clock."));
            steps.Add(new("4", "Alternativa fria: Eco Mode", Path(maker, "pbo") + " → Eco Mode",
                "Em vez de mais desempenho: limita o processador a 65 W (ou 105 W). Quase nada a menos em jogos, bem mais frio e silencioso."));
        }
        else if (x3d5000)
            steps.Add(new("2", "Curve Optimizer (se a BIOS tiver)", Path(maker, "pbo") + " → Curve Optimizer",
                "All Cores → Negative → 10 e teste. Só aparece em BIOS mais novas para os 5000X3D. Se não tiver, atualize a BIOS no site da placa."));

        var summary = cpuOc switch
        {
            OcSupport.Sim => "Compatível: dá para fazer overclock no processador (PBO e Curve Optimizer) e na memória.",
            OcSupport.Parcial => "Compatível em parte: PBO, Curve Optimizer e memória, sem subir o multiplicador.",
            OcSupport.Nao => "Overclock do processador não é compatível com este conjunto. Abaixo, só o que dá para ajustar.",
            _ => "Não deu para confirmar tudo. Se a opção não existir na sua BIOS, a placa não deixa.",
        };
        return new(title, summary, chipset, checks, Numbered(steps));
    }

    // ---------------- Onde fica na BIOS ----------------

    private static OcStep SaveProfile(string maker) => new("0", "Antes de começar",
        maker == "Gigabyte" ? "Save & Exit → Save Profiles" : "Save & Exit → Save Profile (ou User Profile)",
        "Salve o perfil atual da BIOS. Se o PC não ligar depois de um ajuste, espere 3 tentativas (muitas placas voltam sozinhas) ou limpe a CMOS (jumper CLR_CMOS ou tirando a bateria da placa por 1 minuto).");

    private static string Path(string maker, string what) => (maker, what) switch
    {
        ("Gigabyte", "xmp" or "expo") => "Tweaker → Extreme Memory Profile (X.M.P.)",
        ("ASUS", "xmp" or "expo") => "Ai Tweaker → Ai Overclock Tuner → XMP I / EXPO I / D.O.C.P.",
        ("MSI", "xmp" or "expo") => "OC → A-XMP / EXPO → Profile 1",
        ("ASRock", "xmp" or "expo") => "OC Tweaker → DRAM Configuration → Load XMP/EXPO",
        (_, "xmp" or "expo") => "procure XMP / EXPO / DOCP no menu de memória (Memory, DRAM)",
        ("Gigabyte", "pbo") => "Tweaker → Advanced CPU Settings → Precision Boost Overdrive",
        ("ASUS", "pbo") => "Advanced → AMD Overclocking → Precision Boost Overdrive",
        ("MSI", "pbo") => "OC → Advanced CPU Configuration → AMD Overclocking → Precision Boost Overdrive",
        ("ASRock", "pbo") => "Advanced → AMD Overclocking → Precision Boost Overdrive",
        (_, "pbo") => "procure Precision Boost Overdrive (AMD Overclocking / AMD CBS)",
        ("Gigabyte", "intel-ratio") => "Tweaker → CPU Clock Ratio",
        ("ASUS", "intel-ratio") => "Ai Tweaker → CPU Core Ratio → Sync All Cores",
        ("MSI", "intel-ratio") => "OC → CPU Ratio",
        ("ASRock", "intel-ratio") => "OC Tweaker → CPU Configuration → All Core",
        (_, "intel-ratio") => "procure CPU Ratio / Core Ratio",
        ("Gigabyte", "intel-voltage") => "Tweaker → Advanced Voltage Settings → CPU Vcore",
        ("ASUS", "intel-voltage") => "Ai Tweaker → CPU Core/Cache Voltage",
        ("MSI", "intel-voltage") => "OC → CPU Core Voltage",
        (_, "intel-voltage") => "procure CPU Vcore / Core Voltage",
        ("Chinesa", "intel-power") => "Advanced → CPU Configuration → Power & Performance (ou IntelRCSetup → Processor Configuration / Advanced Power Management)",
        (_, "intel-power") => "procure Package Power Limit / Long Duration Power Limit (PL1) no menu do processador",
        _ => "",
    };

    private static string MakerOf(string? boardMaker, string? boardModel)
    {
        var m = (boardMaker ?? "") + " " + (boardModel ?? "");
        if (m.Contains("Gigabyte", StringComparison.OrdinalIgnoreCase)) return "Gigabyte";
        if (m.Contains("ASUS", StringComparison.OrdinalIgnoreCase)) return "ASUS";
        if (m.Contains("Micro-Star", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(m, @"\bMSI\b")) return "MSI";
        if (m.Contains("ASRock", StringComparison.OrdinalIgnoreCase)) return "ASRock";
        // Placas chinesas (Huananzhi, Machinist, Jingsha...) costumam se apresentar como "INTEL" ou com o nome delas.
        if (Regex.IsMatch(m, "Huananzhi|Machinist|Jingsha|Kllisre|Atermiter|Qiyida", RegexOptions.IgnoreCase)
            || (boardMaker ?? "").Trim().Equals("INTEL", StringComparison.OrdinalIgnoreCase) && (boardModel ?? "").StartsWith('X'))
            return "Chinesa";
        return "";
    }

    private static IReadOnlyList<OcStep> Numbered(List<OcStep> steps) => [.. steps.Select((st, i) => st with { Number = i.ToString() })];

    private static int ChipsetNumber(string cs) => Regex.Match(cs, @"\d+") is { Success: true } m ? int.Parse(m.Value) : 0;

    [GeneratedRegex(@"(?<![A-Z0-9])([ABHQXZW]\d{2,3})[A-Z]?(?![0-9])")]
    private static partial Regex ChipsetInName();

    [GeneratedRegex(@"PCI\\VEN_8086&DEV_([0-9A-F]{4})")]
    private static partial Regex IntelLpc();

    // i5-12600K, i9-14900KF, i7-4790K, i9-7900X (HEDT), i5-13600KS; Core Ultra 9 285K.
    [GeneratedRegex(@"\d{3,5}(K|KF|KS|X|XE)\b|Ultra \d \d{3}K", RegexOptions.IgnoreCase)]
    private static partial Regex UnlockedIntel();
}
