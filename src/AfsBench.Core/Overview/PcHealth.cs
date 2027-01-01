using AfsBench.Core.Presentation;
using System.Globalization;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Overview;

public enum HealthLevel { Ok, Atencao, Problema, SemDado }

/// <summary>Uma linha da "saúde do PC": o que está bom ou o que vale olhar, em palavras simples.</summary>
public sealed record HealthItem(HealthLevel Level, string Title, string Detail);

/// <summary>
/// Checagem rápida do PC para a tela inicial, só com o que o AfsBench já leu (inventário, sensores, testes salvos).
/// Nada é medido de novo e nada é inventado: sem leitura, a linha diz "sem dado".
/// </summary>
public static class PcHealth
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Driver de vídeo mais velho que isso ganha a dica de atualizar.</summary>
    public static readonly TimeSpan OldDriver = TimeSpan.FromDays(365);

    public static IReadOnlyList<HealthItem> Check(HardwareInventory? inv, SensorSnapshot? snap, double cpuLimitC, double gpuLimitC,
        IReadOnlyList<TestRecord> tests, DateTimeOffset now)
    {
        var items = new List<HealthItem>
        {
            Temperature("Temperatura do processador", snap is null ? null : SensorPicker.CpuTemp(snap), cpuLimitC,
                "Sem leitura da temperatura do processador. Instale o PawnIO (aviso no topo do AfsBench) para ver."),
            Temperature("Temperatura da placa de vídeo", snap is null ? null : SensorPicker.GpuTemp(snap), gpuLimitC,
                "Sem leitura da temperatura da placa de vídeo."),
        };

        items.Add(HardwareErrors(tests));

        if (inv is not null)
        {
            items.AddRange(Disks(inv));
            // A placa dedicada vale mais que a integrada; o driver básico da Microsoft (de 2006) não conta.
            var main = MachineArtSpec.Dedicated(inv) is { DriverDate: not null } dedicated
                ? dedicated
                : inv.Gpus.Where(g => g.DriverDate is not null && !g.Name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase))
                    .MaxBy(g => g.DriverDate);
            if (main is { DriverDate: { } date } gpu)
            {
                var age = now - new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                items.Add(age > OldDriver
                    ? new(HealthLevel.Atencao, "Driver de vídeo", $"O driver da {gpu.Name} é de {date.ToString("dd/MM/yyyy", PtBr)}. Vale atualizar: driver novo costuma corrigir travadas e ganhar FPS em jogo recente.")
                    : new(HealthLevel.Ok, "Driver de vídeo", $"Driver de {date.ToString("dd/MM/yyyy", PtBr)}, recente."));
            }
            foreach (var m in inv.Monitors.Where(m => m.CanRaiseRefresh()))
                items.Add(new(HealthLevel.Atencao, "Monitor", $"O monitor está em {m.CurrentRefreshHz} Hz, mas aceita {m.MaxRefreshHz} Hz. Dá para subir nas configurações de vídeo do Windows, sem gastar nada."));
            if (inv.Memory.FirstOrDefault(m => m.SpeedMts is { } rated && m.ConfiguredSpeedMts is { } now2 && now2 < rated) is { } slow)
                items.Add(new(HealthLevel.Atencao, "Memória RAM",
                    $"Os pentes aceitam {slow.SpeedMts} MT/s, mas estão rodando a {slow.ConfiguredSpeedMts}. Pode ser o XMP/EXPO desligado na BIOS, ou o limite do processador e da placa-mãe (alguns só vão até essa velocidade)."));
        }
        return items;
    }

    // Parado pela pessoa antes disto não prova nada.
    private static readonly TimeSpan MinStoppedTest = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Vale o teste mais recente que diz alguma coisa: erro, fim normal (ou parado depois de um tempo de carga) ou parada
    /// por calor. Recusado, com falha ou parado logo no começo não conta: o verde seria mentira.
    /// </summary>
    private static HealthItem HardwareErrors(IReadOnlyList<TestRecord> tests)
    {
        const string title = "Erros de hardware";
        foreach (var t in tests.OrderByDescending(t => t.StartedAt))
        {
            if (t.CpuErrors + t.MemoryErrors + t.HardwareErrors is var errors && errors > 0)
                return new(HealthLevel.Problema, title, $"O último teste de estresse ({Date(t.StartedAt)}) teve {errors} erro(s). Veja a aba Testes ao vivo.");
            var stopped = t.Outcome == nameof(TestOutcome.Interrompido) || t.Reason == SafetyGuard.GpuWindowClosedMessage;
            if (t.Outcome == nameof(TestOutcome.Concluido) || (stopped && t.EndedAt - t.StartedAt >= MinStoppedTest))
                return new(HealthLevel.Ok, title, $"Nenhum erro no último teste de estresse ({Date(t.StartedAt)}).");
            // "chegou a": o texto da parada por calor do SafetyGuard (a recusa por peça quente é outra frase).
            if (t.Outcome == nameof(TestOutcome.Abortado) && t.Reason?.Contains(" chegou a ", StringComparison.Ordinal) == true)
                return new(HealthLevel.Atencao, title, $"O último teste de estresse ({Date(t.StartedAt)}) parou por calor: {t.Reason}");
        }
        return new(HealthLevel.SemDado, title, "Nenhum teste de estresse completo ainda. Rode um na aba Testes ao vivo para saber se o PC aguenta firme.");
    }

    private static HealthItem Temperature(string title, double? temp, double limit, string missing)
    {
        if (temp is not { } t)
            return new(HealthLevel.SemDado, title, missing);
        var text = $"{Math.Round(t).ToString("0", PtBr)} °C agora (limite de segurança {Math.Round(limit).ToString("0", PtBr)} °C).";
        return t >= limit - ThermalLimits.WarningBandC
            ? new(HealthLevel.Problema, title, text + " Muito quente: confira o cooler e a ventilação.")
            : t >= limit - 20
                ? new(HealthLevel.Atencao, title, text + " Quente para quem está quase parado; se estiver jogando, é normal.")
                : new(HealthLevel.Ok, title, text + " Tranquilo.");
    }

    private static IEnumerable<HealthItem> Disks(HardwareInventory inv)
    {
        // O inventário traduz o aviso do Windows: "Saudável", "Atenção" ou "Crítico" (null = não informou).
        var bad = inv.Disks.Where(d => d.HealthStatus is "Atenção" or "Crítico").ToList();
        foreach (var d in bad)
            yield return new(HealthLevel.Problema, "Disco", $"O disco {d.Model} avisa problema ({d.HealthStatus}). Faça backup do que importa.");
        foreach (var d in inv.Disks.Where(d => d.LifePercent is <= DiskHealth.AttentionLifePercent && !bad.Contains(d)))
            yield return new(HealthLevel.Atencao, "Disco", $"O SSD {d.Model} está com {d.LifePercent}% de vida. Ainda funciona, mas vale planejar a troca e manter backup.");
        if (bad.Count == 0 && inv.Disks.All(d => d.LifePercent is null or > DiskHealth.AttentionLifePercent) && inv.Disks.Count > 0)
        {
            var ssd = inv.Disks.Where(d => d.LifePercent is not null).Select(d => $"SSD com {d.LifePercent}% de vida");
            yield return new(HealthLevel.Ok, "Discos", string.Join(", ", new[] { $"{inv.Disks.Count} disco(s) sem aviso de problema" }.Concat(ssd)) + ".");
        }
    }

    private static string Date(DateTimeOffset t) => t.ToLocalTime().ToString("dd/MM", PtBr);
}
