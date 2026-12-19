using System.Globalization;
using System.Text.RegularExpressions;
using AfsBench.Core.Hardware;

namespace AfsBench.Core.Ai;

/// <summary>
/// Dicas do próprio AfsBench, por regra (sem IA): olha as peças e diz o que pode limitar, o que dá para melhorar e o que checar.
/// Serve para quem não usa IA e também alimenta o resumo que vai para a IA. Nada aqui chama a internet.
/// </summary>
public static partial class PcAdvisor
{
    public static IReadOnlyList<string> Advise(HardwareInventory? inv)
    {
        var tips = new List<string>();
        if (inv is null)
            return tips;

        Cpu(inv, tips);
        Gpu(inv, tips);
        Ram(inv, tips);
        Disk(inv, tips);
        foreach (var m in inv.Monitors.Take(1))
            if (m.CanRaiseRefresh())
                tips.Add($"O seu monitor está em {m.CurrentRefreshHz} Hz, mas aceita {m.MaxRefreshHz} Hz. Aumente em Configurações do Windows > Tela > Taxa de atualização para ver o jogo mais fluido.");
        return tips;
    }

    private static void Cpu(HardwareInventory inv, List<string> tips)
    {
        var cpu = inv.Cpus.FirstOrDefault();
        if (cpu is null)
            return;
        if (cpu.InstructionSets.Count > 0 && !cpu.InstructionSets.Contains("AVX2"))
            tips.Add("O processador não tem AVX2. Jogos novos e os ports de GTA VI exigem esse recurso: nesse processador eles não rodam. Só trocando o processador (e provavelmente a placa-mãe).");
        else if (cpu.Cores is > 0 and < 6)
            tips.Add($"O processador tem {cpu.Cores} núcleos. Em jogo pesado ele tende a ser o gargalo mesmo com placa de vídeo boa. Para upgrade, procure 6 núcleos ou mais.");
    }

    private static void Gpu(HardwareInventory inv, List<string> tips)
    {
        foreach (var g in inv.Gpus)
        {
            switch (ClassOf(g))
            {
                case PortGpu.TooOld:
                    tips.Add($"A {Short(g.Name)} não tem ray tracing em hardware nem mesh shaders. Os ports de GTA VI pedem RTX 20 ou mais nova (ou RX 6000 ou mais nova). Nela eles não rodam nas versões principais.");
                    break;
                case PortGpu.Marginal:
                    tips.Add($"A {Short(g.Name)} costuma vir com 6 GB de VRAM (a RTX 2060 também existe de 12 GB), abaixo do mínimo oficial de 8 GB dos ports de GTA VI, mas há relatos de que roda. Se a sua tiver menos de 8 GB, espere stutter: use preset baixo, textura baixa e DLSS ou FSR em desempenho.");
                    break;
                case PortGpu.Experimental:
                    tips.Add($"A {Short(g.Name)} é AMD RX 6000 ou mais nova: nos ports de GTA VI funciona de forma experimental. Comece com FSR ligado e a geração de quadros desligada.");
                    break;
                case PortGpu.IntelArc:
                    tips.Add($"A {Short(g.Name)} (Intel Arc) não tem verificação oficial nos ports de GTA VI. Não dá para garantir que roda.");
                    break;
            }
        }
    }

    private static void Ram(HardwareInventory inv, List<string> tips)
    {
        var mods = inv.Memory.Where(m => m.CapacityBytes > 0).ToList();
        if (mods.Count == 0)
            return;
        var totalGb = mods.Sum(m => m.CapacityBytes) / (1024.0 * 1024 * 1024);
        if (totalGb < 15)
            tips.Add(string.Create(CultureInfo.InvariantCulture, $"Só {totalGb:0} GB de memória. Jogo pesado pede 16 GB no mínimo e 32 GB para ficar tranquilo. É o upgrade que mais ajuda."));
        else if (totalGb < 31)
            tips.Add(string.Create(CultureInfo.InvariantCulture, $"{totalGb:0} GB de memória é o mínimo prático. Com 32 GB sobra folga, principalmente em jogo pesado e com programas abertos ao mesmo tempo. Mantenha o arquivo de paginação (pagefile) grande, em SSD."));

        if (mods.Count == 1)
            tips.Add("Só 1 pente de memória: ela roda em canal único (single channel), que rende menos. Dois pentes iguais costumam render mais, porque usam dual channel.");
        else if (mods.Count == 3)
            tips.Add("3 pentes de memória quebram o dual channel. Com 2 ou 4 pentes iguais ele funciona melhor.");
        else if (mods.Count >= 4)
            tips.Add("4 pentes de memória pesam no controlador do processador e podem exigir frequência menor. 2 pentes de maior capacidade costumam render mais.");

        if (mods.Select(m => m.CapacityBytes).Distinct().Count() > 1 || mods.Select(m => m.SpeedMts).Distinct().Count() > 1)
            tips.Add("Os pentes de memória são diferentes (tamanho ou velocidade). O conjunto roda na velocidade do mais lento e pode perder o dual channel. O ideal é um kit de pentes iguais.");

        var rated = mods.Max(m => m.SpeedMts ?? 0);
        var running = mods.Min(m => m.ConfiguredSpeedMts ?? m.SpeedMts ?? 0);
        if (rated > 0 && running > 0 && rated - running >= 200)
            tips.Add($"A memória aceita {rated} MT/s, mas está rodando a {running} MT/s. Entre na BIOS e ligue o XMP (Intel) ou EXPO/DOCP (AMD) para ganhar desempenho de graça.");
        else if (running > 0 && mods[0].Type is { } type)
        {
            if (type.Contains("DDR4", StringComparison.OrdinalIgnoreCase) && running < 3000)
                tips.Add($"A memória DDR4 está a {running} MT/s. Kits de 3200 a 3600 MT/s rendem mais, principalmente com processador AMD Ryzen.");
            else if (type.Contains("DDR5", StringComparison.OrdinalIgnoreCase) && running < 5200)
                tips.Add($"A memória DDR5 está a {running} MT/s. Ligue o EXPO ou XMP na BIOS; kits de 5600 a 6000 MT/s são o ponto bom.");
        }
    }

    private static void Disk(HardwareInventory inv, List<string> tips)
    {
        if (inv.Disks.Any(d => string.Equals(d.MediaType, "HDD", StringComparison.OrdinalIgnoreCase)))
            tips.Add("Um dos discos é HD. Jogos instalados nele carregam e compilam shaders bem mais devagar. Instale os jogos pesados num SSD (NVMe é o ideal) e deixe espaço livre.");
    }

    public enum PortGpu { Unknown, Ok, TooOld, Experimental, IntelArc, Marginal }

    /// <summary>Classifica a placa de vídeo pelo nome, para os ports de GTA VI (regra: RTX 20+ ok; RX 6000+ experimental; GTX, RX 400, 500, Vega e 5000 não roda).</summary>
    public static PortGpu GpuClass(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return PortGpu.Unknown;
        // RTX 2060 e RTX 3050 de 6 GB: abaixo do mínimo de 8 GB, mas relatados rodando nos ports (informação do dono, 18/12/2026).
        if (Regex.IsMatch(name, @"\bRTX\s*(2060|3050)\b(?!\s*SUPER)", RegexOptions.IgnoreCase))
            return PortGpu.Marginal;
        if (RtxRegex().IsMatch(name))
            return PortGpu.Ok;
        if (GtxRegex().IsMatch(name))
            return PortGpu.TooOld;
        if (name.Contains("Intel", StringComparison.OrdinalIgnoreCase) && name.Contains("Arc", StringComparison.OrdinalIgnoreCase))
            return PortGpu.IntelArc;
        if (name.Contains("Vega", StringComparison.OrdinalIgnoreCase) || name.Contains("Radeon VII", StringComparison.OrdinalIgnoreCase))
            return PortGpu.TooOld;
        if (RxRegex().Match(name) is { Success: true } m && int.TryParse(m.Groups[1].Value, out var n))
            return n >= 6000 ? PortGpu.Experimental : PortGpu.TooOld;
        return PortGpu.Unknown;
    }

    /// <summary>
    /// Como <see cref="GpuClass"/>, mas usando a VRAM lida da placa quando há: 6 GB fica abaixo do mínimo de 8 GB
    /// (RTX 2050/4050 de notebook) e uma RTX 3050 ou 2060 de 8 GB ou mais serve. Sem leitura confiável, vale o nome.
    /// </summary>
    public static PortGpu ClassOf(GpuInfo gpu)
    {
        var byName = GpuClass(gpu.Name);
        var gb = gpu.VramBytes / (1024.0 * 1024 * 1024);
        if (byName == PortGpu.Marginal && gb >= 7.5)
            return PortGpu.Ok;
        return byName == PortGpu.Ok && gb is >= 5 and < 7 ? PortGpu.Marginal : byName;
    }

    /// <summary>Uma linha curta para o resumo da IA: o que o PC tem em relação aos requisitos dos ports de GTA VI.</summary>
    public static string PortsLine(HardwareInventory? inv)
    {
        if (inv is null)
            return "";
        var parts = new List<string>();
        if (inv.Cpus.FirstOrDefault() is { } c && c.InstructionSets.Count > 0)
            parts.Add("processador " + (c.InstructionSets.Contains("AVX2") ? "com AVX2" : "SEM AVX2 (não roda)") + (c.Cores > 0 ? $", {c.Cores} núcleos" : ""));
        if (inv.Gpus.Count > 0)
            parts.Add("placa de vídeo: " + string.Join(", ", inv.Gpus.Take(2).Select(g => Short(g.Name) + " (" + ClassOf(g) switch
            {
                PortGpu.Ok => "serve",
                PortGpu.TooOld => "não roda, é antiga",
                PortGpu.Experimental => "experimental",
                PortGpu.Marginal => "abaixo de 8 GB de VRAM mas relatada rodando",
                PortGpu.IntelArc => "sem verificação",
                _ => "não sei classificar",
            } + ")")));
        var gb = inv.Memory.Sum(m => m.CapacityBytes) / (1024.0 * 1024 * 1024);
        if (gb > 0)
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"memória {gb:0} GB em {inv.Memory.Count(m => m.CapacityBytes > 0)} pente(s)"));
        return parts.Count == 0 ? "" : "Conferência para os ports de GTA VI: " + string.Join("; ", parts) + ".";
    }

    /// <summary>Veredito dos ports de GTA VI para as peças deste PC, por regra: uma linha por peça e uma conclusão.</summary>
    public sealed record PortsVerdict(string Overall, IReadOnlyList<string> Lines);

    public static PortsVerdict? PortsCheck(HardwareInventory? inv)
    {
        if (inv is null || (inv.Cpus.Count == 0 && inv.Gpus.Count == 0 && inv.Memory.Count == 0))
            return null;
        var lines = new List<string>();
        var worst = 0; // 0 ok, 1 no limite ou experimental, 2 não roda

        if (inv.Cpus.FirstOrDefault() is { } c)
        {
            if (c.InstructionSets.Count == 0)
                lines.Add("Processador: não consegui ver se tem AVX2 (precisa ter).");
            else if (!c.InstructionSets.Contains("AVX2"))
            {
                lines.Add("Processador: SEM AVX2, não roda.");
                worst = 2;
            }
            else if (c.Cores is > 0 and < 6)
            {
                lines.Add($"Processador: tem AVX2, mas só {c.Cores} núcleos. Roda no limite e tende a ser o gargalo.");
                worst = Math.Max(worst, 1);
            }
            else
                lines.Add("Processador: ok (tem AVX2" + (c.Cores > 0 ? $", {c.Cores} núcleos" : "") + ").");
        }

        // Vale a melhor placa (a integrada de um notebook não conta quando há uma dedicada).
        var gpuClasses = inv.Gpus.Select(g => (g, k: ClassOf(g))).ToList();
        var best = gpuClasses.OrderBy(x => x.k switch { PortGpu.Ok => 0, PortGpu.Marginal => 1, PortGpu.Experimental => 2, PortGpu.IntelArc => 3, PortGpu.TooOld => 4, _ => 5 }).FirstOrDefault();
        if (best.g is not null && best.k != PortGpu.Unknown)
        {
            var n = Short(best.g.Name);
            switch (best.k)
            {
                case PortGpu.Ok: lines.Add($"Placa de vídeo: ok ({n}). Confira se tem 8 GB ou mais de VRAM."); break;
                case PortGpu.Marginal: lines.Add($"Placa de vídeo: {n} está abaixo de 8 GB (se for a de 6 GB), mas há relatos de que roda. Espere stutter."); worst = Math.Max(worst, 1); break;
                case PortGpu.Experimental: lines.Add($"Placa de vídeo: {n} (AMD RX 6000 ou mais nova) é experimental. Comece com FSR e sem geração de quadros."); worst = Math.Max(worst, 1); break;
                case PortGpu.IntelArc: lines.Add($"Placa de vídeo: {n} (Intel Arc) sem verificação oficial. Não dá para garantir."); worst = Math.Max(worst, 1); break;
                default: lines.Add($"Placa de vídeo: {n} não roda (sem ray tracing e mesh shaders em hardware)."); worst = 2; break;
            }
        }
        else if (inv.Gpus.Count > 0)
            lines.Add("Placa de vídeo: não consegui classificar. Precisa de RTX 20 ou mais nova (ou RX 6000 ou mais nova) com 8 GB ou mais de VRAM.");

        var gb = inv.Memory.Sum(m => m.CapacityBytes) / (1024.0 * 1024 * 1024);
        if (gb > 0)
        {
            var text = string.Create(CultureInfo.InvariantCulture, $"{gb:0}");
            if (gb < 12) { lines.Add($"Memória: {text} GB não roda (o piso prático é 16 GB)."); worst = 2; }
            else if (gb < 16) { lines.Add($"Memória: {text} GB fica abaixo do piso de 16 GB. Não recomendo."); worst = Math.Max(worst, 1); }
            else if (gb < 24) { lines.Add($"Memória: {text} GB é o piso: roda no limite e pede um arquivo de paginação (pagefile) grande em SSD."); worst = Math.Max(worst, 1); }
            else if (gb < 31) lines.Add($"Memória: {text} GB roda com mais folga que 16 GB, ainda abaixo dos 32 GB recomendados.");
            else lines.Add($"Memória: {text} GB, o recomendado.");
        }

        var overall = worst switch
        {
            2 => "Pelas peças, este PC NÃO roda os ports de GTA VI.",
            1 => "Este PC pode rodar os ports de GTA VI, mas no limite.",
            _ => "Pelas peças, este PC roda os ports de GTA VI.",
        };
        return new PortsVerdict(overall, lines);
    }

    private static string Short(string name) =>
        name.Replace("NVIDIA ", "", StringComparison.OrdinalIgnoreCase).Replace("AMD ", "", StringComparison.OrdinalIgnoreCase).Trim();

    [GeneratedRegex(@"\bRTX\s*(20|30|40|50)\d\d", RegexOptions.IgnoreCase)]
    private static partial Regex RtxRegex();

    [GeneratedRegex(@"\b(GTX|GT)\s*\d{3,4}", RegexOptions.IgnoreCase)]
    private static partial Regex GtxRegex();

    [GeneratedRegex(@"\bRX\s*(\d{3,4})", RegexOptions.IgnoreCase)]
    private static partial Regex RxRegex();
}
