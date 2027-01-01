using System.Globalization;
using System.Text.RegularExpressions;
using AfsBench.Core.Ai;
using AfsBench.Core.Hardware;
using AfsBench.Core.RamMode;

namespace AfsBench.Core.Games;

/// <summary>
/// A análise de uma partida, por regra (sem IA): liga os números medidos (FPS, uso, temperatura, memória) à causa mais provável
/// e diz o que fazer. Cada frase carrega o número que a justifica; nada de conselho que serviria para qualquer partida.
/// Também vai para a IA como base já calculada, para ela explicar e completar em vez de inventar.
/// </summary>
public sealed record GameDiagnosis(string Headline, IReadOnlyList<string> Findings, IReadOnlyList<string> Actions)
{
    public string ToText()
    {
        var lines = new List<string> { Headline };
        lines.AddRange(Findings.Select(f => "• " + f));
        if (Actions.Count > 0)
        {
            lines.Add("O que fazer:");
            lines.AddRange(Actions.Select(a => "• " + a));
        }

        return string.Join("\n", lines);
    }

    /// <summary>Versão curta para a lista de partidas: a conclusão, os 3 achados mais fortes e as 2 ações mais importantes.</summary>
    public string ToShortText()
    {
        var lines = new List<string> { Headline };
        lines.AddRange(Findings.Take(3).Select(f => "• " + f));
        if (Actions.Count > 0)
        {
            lines.Add("O que fazer primeiro:");
            lines.AddRange(Actions.Take(2).Select(a => "• " + a));
        }

        return string.Join("\n", lines);
    }
}

public static partial class GameDiagnoser
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // Só as linhas "Limitado pela ..." do BottleneckAnalyzer: "CPU perto do limite de temperatura" não é gargalo de uso.
    [GeneratedRegex(@"^Limitado pela (?<who>CPU|GPU) em (?<pct>\d+)\s*%", RegexOptions.IgnoreCase)]
    private static partial Regex BottleneckPct();

    /// <param name="others">As outras partidas do mesmo jogo (para comparar), sem a própria.</param>
    /// <param name="keepOpen">Programas que o usuário marcou como "deixar aberto" no Modo RAM: nunca entram numa sugestão de fechar.</param>
    public static GameDiagnosis Analyze(GameSessionRecord r, IReadOnlyList<GameSessionRecord> others, HardwareInventory? inv, IReadOnlyList<string>? keepOpen = null)
    {
        var f = r.Fps;
        var findings = new List<string>();
        var actions = new List<string>();
        var causes = new List<string>(); // as causas, da mais forte para a mais fraca

        double? Avg(string k) => r.Metrics.FirstOrDefault(m => m.Metric == k)?.Average;
        double? Max(string k) => r.Metrics.FirstOrDefault(m => m.Metric == k)?.Max;
        string N(double v) => v.ToString("0", Inv);

        var minutes = f.Measured.TotalMinutes;
        if (minutes > 0 && minutes < 3)
            findings.Add($"Partida curta ({N(Math.Max(1, minutes))} min medidos): os números são menos confiáveis. Jogue uns 10 minutos para uma análise melhor.");

        // Gargalos que o programa já apontou, com a porcentagem.
        double cpuPct = 0, gpuPct = 0;
        foreach (var b in r.Bottlenecks ?? [])
            if (BottleneckPct().Match(b) is { Success: true } m && double.TryParse(m.Groups["pct"].Value, out var p))
            {
                if (m.Groups["who"].Value.Equals("CPU", StringComparison.OrdinalIgnoreCase)) cpuPct = Math.Max(cpuPct, p);
                else gpuPct = Math.Max(gpuPct, p);
            }

        var cpuAvg = Avg("CpuLoad"); var cpuMax = Max("CpuLoad"); var gpuAvg = Avg("GpuLoad");
        var hz = r.Game.RefreshHz;
        var capped = FpsCalibration.LooksCapped(f) || (hz is > 0 && f.Max <= hz.Value + 2 && f.Average >= hz.Value * 0.93);

        // 1) FPS preso num limite.
        if (capped)
        {
            var capTxt = hz is > 0 && f.Max <= hz.Value + 2 ? $"{hz} (o Hz do jogo)" : N(f.Max);
            var line = $"O FPS ficou preso em cerca de {capTxt}: média {N(f.Average)}, máximo {N(f.Max)}. É um limite (V-Sync, limitador do jogo ou o Hz do monitor), não o máximo que o PC consegue.";
            if (gpuAvg is < 60)
                line += $" A placa de vídeo usou só {N(gpuAvg.Value)}% em média, então sobra folga.";
            findings.Add(line);
            causes.Add("o FPS preso em um limite");
            if (r.Game.MaxRefreshHz is { } mx && hz is { } cur && mx > cur)
                actions.Add($"Suba o monitor de {cur} para {mx} Hz (Configurações do Windows > Tela > Taxa de atualização) e ajuste o limite de FPS do jogo para {mx}.");
            else if (gpuAvg is < 60)
                actions.Add("Se quiser mais FPS, tire o V-Sync ou o limitador do jogo. Se aparecerem cortes na imagem, use G-Sync ou FreeSync do monitor.");
        }

        // 2) Quedas nos piores momentos.
        var stutter = f.Average > 0 && f.OnePercentLow / f.Average < 0.6;
        var hardStutter = f.Average > 0 && f.PointOnePercentLow / f.Average < 0.35;
        if (stutter || hardStutter)
        {
            var ratio = f.OnePercentLow / f.Average;
            var line = $"Os piores momentos são bem piores que a média: 1% baixo {N(f.OnePercentLow)} contra média {N(f.Average)} ({N(ratio * 100)}% dela)";
            line += hardStutter ? $", e o 0,1% baixo chegou a {N(f.PointOnePercentLow)}: travadas pontuais fortes." : ".";
            findings.Add(line);
        }

        // 3) Processador.
        var cpuBound = cpuPct >= 30 || (cpuMax is >= 98 && cpuAvg is >= 50);
        if (cpuBound)
        {
            var txt = cpuPct >= 30 ? $"O processador segurou o FPS em {N(cpuPct)}% do tempo" : "O processador chegou ao limite";
            findings.Add($"{txt} (uso médio {N(cpuAvg ?? 0)}%, pico {N(cpuMax ?? 0)}%).");
            causes.Add("o processador");
            if (gpuAvg is < 60)
                findings.Add($"Enquanto isso a placa de vídeo ficou folgada ({N(gpuAvg.Value)}% de uso médio): o gargalo não é ela.");
            if (cpuPct >= 30 && cpuAvg is < 70)
                findings.Add($"O uso total do processador foi de só {N(cpuAvg!.Value)}% e mesmo assim ele limitou o FPS: o jogo depende de poucos núcleos (um núcleo trabalhando no máximo). Para este jogo importa mais a força de um núcleo (clock) do que a quantidade de núcleos.");
            actions.Add("Baixe as opções que pesam no processador (quantidade de NPCs e multidão, distância de visão, sombras e simulação). Baixar a resolução NÃO ajuda quando o processador é o limite.");
        }

        // 4) Placa de vídeo.
        var gpuBound = !capped && (gpuAvg is >= 90 || gpuPct >= 50);
        if (gpuBound)
        {
            findings.Add($"A placa de vídeo foi o limite: uso médio {N(gpuAvg ?? 0)}%" + (gpuPct > 0 ? $", gargalo em {N(gpuPct)}% do tempo." : "."));
            causes.Add("a placa de vídeo");
            actions.Add("Ligue DLSS ou FSR em Qualidade (ou baixe a resolução / sombras / efeitos). É o jeito de ganhar FPS quando a placa está no máximo.");
        }

        // 5) Memória de vídeo.
        var vramMax = Max("VramUsedMb");
        var vramTotalMb = inv?.Gpus.Select(g => g.VramBytes ?? 0).DefaultIfEmpty(0).Max() / (1024.0 * 1024);
        var vramEstimated = false;
        // O Windows às vezes informa a memória de vídeo errada (trava em 4 GB). Se o total não bate com o que foi usado, vale o teto
        // que as suas partidas sempre batem: se vários jogos param no mesmo valor, é a capacidade da placa.
        if (vramMax is { } seen && (vramTotalMb is null or < 2048 || seen > vramTotalMb * 1.02))
        {
            var maxes = others.Select(o => o.Metrics.FirstOrDefault(m => m.Metric == "VramUsedMb")?.Max ?? 0).Append(seen).ToList();
            var top = maxes.Max();
            if (top >= 3000 && maxes.Count(m => m >= top * 0.97) >= 3)
            {
                vramTotalMb = top;
                vramEstimated = true;
            }
        }

        var vramFull = vramMax is { } used && vramTotalMb is >= 2048 && used <= vramTotalMb * 1.02 && used / vramTotalMb >= 0.95;
        if (vramFull)
        {
            findings.Add($"A memória de vídeo encheu: usou até {N(vramMax!.Value)} MB de {N(vramTotalMb!.Value)} MB{(vramEstimated ? " (total estimado pelo teto das suas partidas)" : "")} (média {N(Avg("VramUsedMb") ?? 0)} MB). Quando ela enche, o jogo troca dados com a memória do PC e dá travadas.");
            causes.Add("a memória de vídeo cheia");
            actions.Add("Baixe a qualidade das texturas um nível (é a opção que mais usa memória de vídeo) ou use DLSS/FSR em desempenho.");
        }

        // 6) Memória RAM.
        var ramMax = Max("RamLoad");
        var ramPressure = ramMax is >= 90;
        if (ramPressure)
        {
            findings.Add($"A memória RAM chegou a {N(ramMax!.Value)}% de uso (média {N(Avg("RamLoad") ?? 0)}%). Com pouca folga o Windows passa a usar o disco e o jogo engasga.");
            causes.Add("a memória RAM quase cheia");
            RamPrograms.Explain(r.RamHogs, findings, actions, keepOpen);
        }

        // 7) Temperatura.
        if (Max("CpuTemp") is { } ct && ct >= 90)
        {
            findings.Add($"O processador chegou a {N(ct)} °C (média {N(Avg("CpuTemp") ?? 0)} °C): muito quente, pode estar reduzindo o clock sozinho.");
            causes.Insert(0, "a temperatura do processador");
            actions.Add("Veja o cooler do processador, a pasta térmica e o ar dentro do gabinete.");
        }

        if (Max("GpuTemp") is { } gt && gt >= 83)
        {
            findings.Add($"A placa de vídeo chegou a {N(gt)} °C (média {N(Avg("GpuTemp") ?? 0)} °C): perto do limite, pode estar reduzindo o clock.");
            causes.Insert(0, "a temperatura da placa de vídeo");
            actions.Add("Melhore a ventilação do gabinete ou ajuste a curva das ventoinhas da placa.");
        }

        // Descartes: o que NÃO está atrapalhando, para a pessoa não perder tempo com isso.
        if (stutter || hardStutter || cpuBound || gpuBound)
        {
            var ok = new List<string>();
            if (Max("CpuTemp") is { } c2 && Max("GpuTemp") is { } g2 && c2 < 85 && g2 < 80)
                ok.Add($"calor (processador no máximo {N(c2)} °C, placa {N(g2)} °C)");
            if (vramMax is not null && !vramFull && vramTotalMb is >= 2048)
                ok.Add($"memória de vídeo (pico {N(vramMax.Value)} de {N(vramTotalMb.Value)} MB)");
            if (ramMax is { } rm && !ramPressure)
                ok.Add($"memória RAM (pico {N(rm)}%)");
            if (ok.Count >= 1)
                findings.Add("O que NÃO é o problema: " + string.Join("; ", ok) + ".");
        }

        // 8) Comparação com as outras partidas do mesmo jogo.
        var past = others.Where(o => o.Fps.Measured.TotalMinutes >= 3 && o.Fps.Average > 0).ToList();
        if (past.Count >= 2)
        {
            var mean = past.Average(o => o.Fps.Average);
            var delta = (f.Average - mean) / mean;
            if (Math.Abs(delta) >= 0.12)
                findings.Add($"Comparando com as suas outras {past.Count} partidas neste jogo (média {N(mean)} FPS), esta ficou {N(Math.Abs(delta) * 100)}% {(delta > 0 ? "acima" : "abaixo")} ({N(f.Average)} FPS).");
        }

        // 9) Peças que explicam o resultado (só as que têm a ver com o que aconteceu).
        var hardwareTips = PcAdvisor.Advise(inv);
        var memoryRelevant = cpuBound || ramPressure || stutter;
        foreach (var tip in hardwareTips.Where(t =>
                     (memoryRelevant && Regex.IsMatch(t, "XMP|EXPO|canal único|dual channel|3 pentes|4 pentes|pentes de memória são diferentes", RegexOptions.IgnoreCase))
                     ).Take(1))
            actions.Add((cpuBound ? "Como o processador é o limite, a memória pesa mais: " : "") + tip);

        // Processador e placa no limite ao mesmo tempo: o PC está bem aproveitado, o limite é o conjunto.
        if (cpuBound && gpuBound)
        {
            causes.Remove("o processador");
            causes.Remove("a placa de vídeo");
            causes.Insert(0, "o processador e a placa de vídeo juntos (os dois perto do máximo)");
        }

        // A dica de capacidade de memória só entra quando a RAM não encheu (se encheu, a ação acima já cobre).
        var headline = causes.Count == 0
            ? (stutter || hardStutter ? "A média está boa, mas houve travadas e os números não apontam uma causa clara." : "Nada limitou esta partida de forma clara: ela rodou bem.")
            : $"O que mais limitou esta partida: {string.Join(", e depois ", causes.Take(2))}.";
        return new GameDiagnosis(headline, [.. findings.Take(8)], [.. actions.Distinct().Take(5)]);
    }
}

/// <summary>Quem ocupava a memória no pico da RAM: o que dá para fechar e o que é do sistema.</summary>
public static class RamPrograms
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly HashSet<string> System = new(StringComparer.OrdinalIgnoreCase)
    {
        "svchost", "dwm", "csrss", "explorer", "MsMpEng", "MemCompression", "Memory Compression", "Registry", "services", "lsass", "winlogon",
        "fontdrvhost", "SearchHost", "SearchIndexer", "StartMenuExperienceHost", "ShellExperienceHost", "RuntimeBroker", "sihost", "taskhostw",
        "audiodg", "WmiPrvSE", "spoolsv", "ctfmon", "dasHost", "smss", "TextInputHost", "SecurityHealthService", "NisSrv", "conhost", "System",
        "Idle", "vmmem", "nvcontainer", "NVDisplay.Container", "RtkAudUService64", "AggregatorHost", "WUDFHost", "dllhost", "unsecapp", "lsm",
    };

    private static readonly Dictionary<string, string> Friendly = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chrome"] = "Google Chrome", ["msedge"] = "Microsoft Edge", ["firefox"] = "Firefox", ["brave"] = "Brave", ["opera"] = "Opera",
        ["discord"] = "Discord", ["spotify"] = "Spotify", ["steamwebhelper"] = "Steam", ["steam"] = "Steam", ["EpicGamesLauncher"] = "Epic Games",
        ["obs64"] = "OBS Studio", ["ms-teams"] = "Microsoft Teams", ["Teams"] = "Microsoft Teams", ["WhatsApp"] = "WhatsApp", ["Telegram"] = "Telegram",
        ["OneDrive"] = "OneDrive", ["Code"] = "VS Code", ["slack"] = "Slack", ["Zoom"] = "Zoom", ["vlc"] = "VLC", ["msedgewebview2"] = "componentes de web dos programas",
    };

    public static bool IsSystem(string name) => System.Contains(name);

    /// <summary>Por que este programa NÃO deve ser sugerido para fechar (do Windows, programa de IA, live, acesso remoto ou marcado pelo usuário); null = pode fechar.</summary>
    public static string? KeepReason(string name, IReadOnlyList<string>? keepOpen)
    {
        if (IsSystem(name))
            return "do sistema";
        if (keepOpen?.Any(k => string.Equals(RamModeRules.Normalize(k), RamModeRules.Normalize(name), StringComparison.OrdinalIgnoreCase)) == true)
            return "você marcou para deixar aberto";
        return RamModeRules.KeepReason(name) is { } why ? "protegido: " + why.TrimEnd('.') : null;
    }

    private static string Show(string name) => Friendly.TryGetValue(name, out var f) ? f : name;

    private static string Gb(int mb) => (mb / 1024.0).ToString("0.0", Pt) + " GB";

    public static void Explain(IReadOnlyList<ProcessMemory>? hogs, List<string> findings, List<string> actions, IReadOnlyList<string>? keepOpen = null)
    {
        if (hogs is not { Count: > 0 })
        {
            actions.Add("Mantenha o arquivo de paginação (pagefile) grande em SSD e, se puder, vá para 32 GB de RAM. Na próxima partida o AfsBench vai anotar quais programas ocupam a memória, e a análise passa a dizer quais fechar.");
            return;
        }

        var shown = hogs.Take(5).Select(h => $"{Show(h.Name)} {Gb(h.Mb)}" + (h.Count > 1 ? $" ({h.Count} processos)" : "")).ToList();
        findings.Add("No pico da RAM, quem mais ocupava memória (fora o jogo): " + string.Join(", ", shown) + ".");
        var closable = hogs.Where(h => KeepReason(h.Name, keepOpen) is null && h.Mb >= 200).Take(3).ToList();
        if (closable.Count > 0)
        {
            var total = closable.Sum(h => h.Mb);
            actions.Add($"Feche {string.Join(", ", closable.Select(h => Show(h.Name)))} antes de jogar: libera cerca de {Gb(total)} de RAM.");
        }
        else
            actions.Add("O que ocupa a memória é do Windows, do que você marcou para deixar aberto ou de componentes pequenos: fechar programas não vai ajudar muito. O caminho é mais RAM (32 GB) e o arquivo de paginação grande em SSD.");
    }

    /// <summary>Linhas para mostrar à pessoa: cada programa com o tamanho e se pode ser fechado.</summary>
    public static IEnumerable<string> Lines(IReadOnlyList<ProcessMemory> hogs, IReadOnlyList<string>? keepOpen = null) =>
        hogs.Take(8).Select(h => $"{Show(h.Name)}: {Gb(h.Mb)}" + (h.Count > 1 ? $" ({h.Count} processos)" : "") + (KeepReason(h.Name, keepOpen) is { } why ? $" - NÃO feche ({why})" : " - pode fechar"));

    /// <summary>A lista inteira em texto, para a IA decidir o que vale fechar e o que é do sistema.</summary>
    public static string ForAi(IReadOnlyList<ProcessMemory>? hogs, IReadOnlyList<string>? keepOpen = null) =>
        hogs is not { Count: > 0 } ? "" :
            "PROGRAMAS QUE MAIS OCUPAVAM MEMÓRIA NO PICO DA RAM (nome, memória, e se NÃO deve ser fechado; o que está marcado NÃO FECHAR nunca deve ser sugerido): " +
            string.Join("; ", hogs.Select(h => $"{Show(h.Name)} {Gb(h.Mb)}{(h.Count > 1 ? $" em {h.Count} processos" : "")}{(KeepReason(h.Name, keepOpen) is { } why ? $" [NÃO FECHAR: {why}]" : "")}")) + ".";
}
