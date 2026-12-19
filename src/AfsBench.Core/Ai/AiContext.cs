using System.Globalization;
using System.Text;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;

namespace AfsBench.Core.Ai;

/// <summary>Resumo do PC e do uso que vai para a IA no chat. Só peças, números e nomes de jogos: nada pessoal (sem serial, usuário ou caminhos).</summary>
public static class AiContext
{
    public static string Build(HardwareInventory? inv, GameSessionRecord? lastSession, string? lastSessionName,
        IReadOnlyList<BenchmarkResult> benchmarks, SensorSnapshot? live = null)
    {
        var sb = new StringBuilder();
        if (inv is null)
            sb.AppendLine("Peças: ainda não li o hardware.");
        else
        {
            if (inv.Os is { } os)
                sb.AppendLine($"Windows: {Clip(os.Name ?? "", 60)} {Clip(os.Version ?? "", 20)} (build {Clip(os.Build ?? "", 20)}), {Clip(os.Architecture ?? "", 10)}");
            if (inv.Board is { } b)
                sb.AppendLine($"Placa-mãe: {Clip($"{b.Manufacturer} {b.Model}".Trim(), 80)}" + (b.BiosVersion is { Length: > 0 } bv ? $", BIOS {Clip(bv, 30)}" : "") + (b.BiosDate is { } bd ? $" de {bd:dd/MM/yyyy}" : ""));
            foreach (var c in inv.Cpus.Take(2))
                sb.AppendLine($"Processador: {Clip(c.Name, 80)} ({c.Cores} núcleos, {c.Threads} threads" + (c.MaxClockMhz is > 0 ? $", até {c.MaxClockMhz} MHz" : "") +
                              (c.L3CacheKb is > 0 ? $", cache L3 {c.L3CacheKb / 1024} MB" : "") + (c.Socket is { Length: > 0 } sk ? $", soquete {Clip(sk, 20)}" : "") +
                              (c.InstructionSets.Count > 0 ? ", " + string.Join(" ", c.InstructionSets.Take(8)) : "") + ")");
            foreach (var g in inv.Gpus.Take(3))
                sb.AppendLine($"Placa de vídeo: {Clip(g.Name, 80)}" + (g.VramBytes is > 0 ? $" ({g.VramBytes / (1024 * 1024 * 1024.0):0.#} GB)" : "") +
                              (g.DriverVersion is { Length: > 0 } dv ? $", driver {Clip(dv, 30)}" + (g.DriverDate is { } dd ? $" de {dd:dd/MM/yyyy}" : "") : ""));
            var gb = inv.Memory.Sum(m => m.CapacityBytes) / (1024.0 * 1024 * 1024);
            if (gb > 0)
            {
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Memória total: {gb:0} GB em {inv.Memory.Count(m => m.CapacityBytes > 0)} pente(s)"));
                foreach (var m in inv.Memory.Where(m => m.CapacityBytes > 0).Take(8))
                {
                    var running = m.ConfiguredSpeedMts is > 0 ? $", rodando a {m.ConfiguredSpeedMts} MT/s" : "";
                    var rated = m.SpeedMts is > 0 ? $" de {m.SpeedMts} MT/s" : "";
                    sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Pente de memória: {m.CapacityBytes / (1024.0 * 1024 * 1024):0} GB {Clip(m.Type ?? "", 10)}{rated}{running}") +
                                  (m.Manufacturer is { Length: > 0 } mk && !mk.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase) ? $", marca {Clip(mk, 30)}" : "") +
                                  (m.PartNumber is { Length: > 0 } pn ? $", modelo {Clip(pn.Trim(), 30)}" : ""));
                }
            }

            foreach (var d in inv.Disks.Take(4))
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Disco: {Clip(d.Model ?? "disco", 60)}, {d.SizeBytes / 1_000_000_000d:0} GB") +
                              (d.MediaType is { Length: > 0 } mt ? $", {Clip(mt, 12)}" : "") + (d.BusType is { Length: > 0 } bt ? $" {Clip(bt, 12)}" : "") +
                              (d.HealthStatus is { Length: > 0 } hs ? $", saúde {Clip(hs, 20)}" : "") + (d.TemperatureC is > 0 ? $", {d.TemperatureC} °C" : ""));
            foreach (var m in inv.Monitors.Take(2))
                sb.AppendLine($"Monitor: {Clip(m.Model ?? "", 30)} {m.Width}x{m.Height} a {m.CurrentRefreshHz} Hz (aceita até {m.MaxRefreshHz} Hz)".Replace("Monitor:  ", "Monitor: "));
        }

        if (lastSession is { } r)
        {
            var d = r.EndedAt - r.StartedAt;
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"Última partida: {Clip(lastSessionName ?? r.Game.Name, 60)}, {(int)d.TotalMinutes} min, FPS médio {r.Fps.Average:0}, 1% baixo {r.Fps.OnePercentLow:0}") +
                (r.Bottlenecks is { Count: > 0 } b ? ". Gargalos: " + string.Join("; ", b.Take(4).Select(x => Clip(x, 60))) : ""));
        }

        foreach (var x in benchmarks.Where(b => b.Score is not null).OrderByDescending(b => b.StartedAt).Take(5))
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Benchmark: {Clip(x.Name, 50)}, nota {x.Score:0.##}"));
        if (Live(live) is { Length: > 0 } now)
            sb.AppendLine(now);
        return sb.ToString().Trim();
    }

    /// <summary>Dados extras só quando a pergunta pede: a conferência dos ports de GTA VI e as observações de upgrade (assim a IA não puxa esses assuntos sozinha).</summary>
    public static string Extra(HardwareInventory? inv, string question)
    {
        var sb = new StringBuilder();
        if (AiKnowledge.IsPortsQuestion(question) && PcAdvisor.PortsLine(inv) is { Length: > 0 } ports)
            sb.AppendLine(ports);
        if (AiKnowledge.IsAdviceQuestion(question))
            foreach (var tip in PcAdvisor.Advise(inv).Take(4))
                sb.AppendLine("Observação do AfsBench: " + Clip(tip, 220));
        return sb.ToString().Trim();
    }

    /// <summary>Leitura de agora dos sensores (CPU, placa de vídeo e memória), para a IA poder falar de temperatura e uso.</summary>
    public static string Live(SensorSnapshot? s)
    {
        if (s is null || s.Readings.Count == 0)
            return "";
        double? Max(string type, SensorKind kind, Func<SensorReading, bool>? only = null) =>
            s.Readings.Where(r => r.ComponentType == type && r.Kind == kind && r.Value is { } v && v is > 0 and < 5000 && (only?.Invoke(r) ?? true))
                .Select(r => r.Value).DefaultIfEmpty(null).Max();
        var parts = new List<string>();
        void Add(string label, double? v, string unit) { if (v is { } x) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{label} {x:0}{unit}")); }
        Add("CPU temperatura", Max("CPU", SensorKind.Temperature, r => r.Value < 125), " °C");
        Add("CPU uso", Max("CPU", SensorKind.Load, r => r.Name.Contains("Total", StringComparison.OrdinalIgnoreCase)) ?? Max("CPU", SensorKind.Load, r => r.Value <= 100), "%");
        Add("CPU clock", Max("CPU", SensorKind.Clock), " MHz");
        Add("CPU consumo", Max("CPU", SensorKind.Power), " W");
        Add("Placa de vídeo temperatura", Max("GPU", SensorKind.Temperature, r => r.Value < 125), " °C");
        Add("Placa de vídeo uso", Max("GPU", SensorKind.Load, r => r.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) && r.Value <= 100), "%");
        Add("Placa de vídeo clock", Max("GPU", SensorKind.Clock, r => r.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)), " MHz");
        Add("Placa de vídeo consumo", Max("GPU", SensorKind.Power), " W");
        Add("Memória em uso", Max("Memória", SensorKind.Load, r => r.Value <= 100), "%");
        return parts.Count == 0 ? "" : "Agora, ao vivo: " + string.Join("; ", parts) + ".";
    }

    private static string Clip(string s, int max) =>
        new string(s.Where(ch => !char.IsControl(ch)).ToArray()) is var t && t.Length > max ? t[..max] : t;
}
