using System.Globalization;
using System.Text;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;

namespace AfsBench.Core.Ai;

/// <summary>Resumo do PC e do uso que vai para a IA no chat. Só peças, números e nomes de jogos: nada pessoal (sem serial, usuário ou caminhos).</summary>
public static class AiContext
{
    public static string Build(HardwareInventory? inv, GameSessionRecord? lastSession, string? lastSessionName,
        IReadOnlyList<BenchmarkResult> benchmarks)
    {
        var sb = new StringBuilder();
        if (inv is null)
            sb.AppendLine("Peças: ainda não li o hardware.");
        else
        {
            foreach (var c in inv.Cpus.Take(2))
                sb.AppendLine($"Processador: {Clip(c.Name, 80)} ({c.Cores} núcleos, {c.Threads} threads)");
            foreach (var g in inv.Gpus.Take(3))
                sb.AppendLine($"Placa de vídeo: {Clip(g.Name, 80)}" + (g.VramBytes is > 0 ? $" ({g.VramBytes / (1024 * 1024 * 1024.0):0.#} GB)" : ""));
            var gb = inv.Memory.Sum(m => m.CapacityBytes) / (1024.0 * 1024 * 1024);
            if (gb > 0)
            {
                var speed = inv.Memory.Select(m => m.ConfiguredSpeedMts ?? m.SpeedMts).FirstOrDefault(s => s is > 0);
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Memória: {gb:0} GB") + (speed is { } s ? $" a {s} MT/s" : ""));
            }

            foreach (var d in inv.Disks.Take(4))
                sb.AppendLine($"Disco: {Clip(d.Model ?? "disco", 60)}");
            foreach (var m in inv.Monitors.Take(2))
                sb.AppendLine($"Monitor: {m.Width}x{m.Height}");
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
        return sb.ToString().Trim();
    }

    private static string Clip(string s, int max) =>
        new string(s.Where(ch => !char.IsControl(ch)).ToArray()) is var t && t.Length > max ? t[..max] : t;
}
