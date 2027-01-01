using System.Globalization;
using System.Text;
using AfsBench.Core.Ai;
using AfsBench.Core.Hardware;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Benchmarks;

/// <summary>Avisos por regra (sem IA) sobre um resultado de benchmark: o que pode ter atrapalhado a nota.</summary>
public static class BenchmarkHints
{
    public const double CpuHotC = 90;
    public const double GpuHotC = 83;
    public const double WorseThanBestPct = 10;

    /// <param name="sameTest">Todas as execuções do mesmo teste (para comparar com a melhor nota).</param>
    /// <param name="inventory">As peças do PC: ligam a nota ao que pode explicá-la (memória em 1 pente, XMP desligado, HD, driver antigo).</param>
    public static IReadOnlyList<string> For(BenchmarkResult r, IReadOnlyList<BenchmarkResult>? sameTest = null, HardwareInventory? inventory = null)
    {
        var ptBr = CultureInfo.GetCultureInfo("pt-BR"); // texto mostrado na tela: decimal com vírgula
        var hints = new List<string>();
        if (r.Outcome == nameof(TestOutcome.Abortado))
            hints.Add("Eu parei este teste por segurança" + (string.IsNullOrWhiteSpace(r.Reason) ? "." : ": " + r.Reason));
        else if (r.Outcome == nameof(TestOutcome.Erro))
            hints.Add("O teste não rodou" + (string.IsNullOrWhiteSpace(r.Reason) ? "." : ": " + r.Reason));
        else if (r.Outcome == nameof(TestOutcome.Interrompido))
            hints.Add("Você parou o teste antes do fim, então a nota não vale.");

        if (r.Score is null)
            return hints;

        if (r.Passes.Count < 3)
            hints.Add("Rodaram menos de 3 passadas, então a nota é menos confiável.");
        else if (r.VariationPct is { } v && v >= BenchmarkRunner.ReliableVariationPct)
            hints.Add(string.Create(ptBr, $"As passadas variaram {v:0.#}%. Feche navegador e outros programas e rode de novo."));

        if (r.CpuMaxC is { } c && c >= CpuHotC)
            hints.Add(string.Create(ptBr, $"O processador chegou a {c:0}°C: ele pode ter baixado o clock para esfriar e puxado a nota para baixo."));
        if (r.GpuMaxC is { } g && r.Gpu is not null && g >= GpuHotC)
            hints.Add(string.Create(ptBr, $"A placa de vídeo chegou a {g:0}°C: ela pode ter reduzido a velocidade para esfriar."));

        var lowerIsBetter = BenchmarkCatalog.Find(r.TestId)?.LowerIsBetter ?? false;
        var others = (sameTest ?? []).Where(x => x.Id != r.Id && x.Score is { } s && s > 0 && x.StartedAt < r.StartedAt).ToList();
        if (others.Count > 0 && r.Score is { } now && now > 0)
        {
            var best = lowerIsBetter ? others.Min(x => x.Score!.Value) : others.Max(x => x.Score!.Value);
            var worsePct = lowerIsBetter ? (now - best) / best * 100 : (best - now) / best * 100;
            if (worsePct >= WorseThanBestPct)
                hints.Add(string.Create(ptBr, $"Esta nota ficou {worsePct:0}% pior que a sua melhor. Pode ter sido calor, programa aberto em segundo plano ou driver."));
        }

        // O que nas peças pode explicar a nota deste tipo de teste.
        if (inventory is not null && BenchmarkCatalog.Find(r.TestId) is { } def)
            hints.AddRange(PartHints(def.Part, inventory, r));
        return hints;
    }

    private static IEnumerable<string> PartHints(BenchmarkPart part, HardwareInventory inv, BenchmarkResult r)
    {
        var tips = PcAdvisor.Advise(inv);
        switch (part)
        {
            case BenchmarkPart.Memoria:
                foreach (var t in tips.Where(t => System.Text.RegularExpressions.Regex.IsMatch(t, "XMP|EXPO|canal único|dual channel|3 pentes|4 pentes|pentes de memória são diferentes|MT/s", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).Take(2))
                    yield return "Pode explicar a nota da memória: " + t;
                break;
            case BenchmarkPart.Disco:
                foreach (var t in tips.Where(t => t.Contains("é HD", StringComparison.Ordinal)).Take(1))
                    yield return "Pode explicar a nota do disco: " + t;
                break;
            case BenchmarkPart.Gpu:
                if (inv.Gpus.Select(g => g.DriverDate).Where(d => d is not null).Max() is { } date && date.AddMonths(9) < DateOnly.FromDateTime(r.StartedAt.LocalDateTime))
                    yield return $"O driver da placa de vídeo é de {date:dd/MM/yyyy} (mais de 9 meses). Vale ver se há um novo na aba Drivers e rodar de novo para comparar.";
                break;
            case BenchmarkPart.Cpu:
                if (inv.Cpus.FirstOrDefault() is { Cores: > 0 and < 6 } cpu)
                    yield return $"O processador tem {cpu.Cores} núcleos: em notas de todos os núcleos ele fica atrás de modelos com 6 ou mais.";
                break;
        }
    }

    /// <summary>Texto que vai para a IA: só números do resultado e os avisos acima. Nada pessoal.</summary>
    public static string BuildPrompt(BenchmarkResult r, IReadOnlyList<string> hints, string testName)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("Explique este resultado de benchmark.");
        sb.AppendLine("Teste: " + Clip(testName, 80));
        sb.AppendLine("Como terminou: " + r.Outcome);
        if (r.Score is { } s)
            sb.AppendLine(string.Create(inv, $"Nota: {s:0.##} (passadas: {r.Passes.Count}, variação {r.VariationPct?.ToString("0.#", inv) ?? "-"}%)"));
        if (!string.IsNullOrWhiteSpace(r.Cpu))
            sb.AppendLine("Processador: " + Clip(r.Cpu, 80));
        if (!string.IsNullOrWhiteSpace(r.Gpu))
            sb.AppendLine("Placa de vídeo: " + Clip(r.Gpu, 80));
        if (r.CpuMaxC is { } c)
            sb.AppendLine(string.Create(inv, $"Temperatura máxima do processador: {c:0}°C"));
        if (r.GpuMaxC is { } g)
            sb.AppendLine(string.Create(inv, $"Temperatura máxima da placa: {g:0}°C"));
        if (!string.IsNullOrWhiteSpace(r.Reason))
            sb.AppendLine("Motivo informado: " + Clip(r.Reason, 160));
        foreach (var h in hints.Take(6))
            sb.AppendLine("Aviso do programa: " + Clip(h, 200));
        return sb.ToString();
    }

    private static string Clip(string s, int max) =>
        new string(s.Where(ch => !char.IsControl(ch)).ToArray()) is var t && t.Length > max ? t[..max] : t;
}
