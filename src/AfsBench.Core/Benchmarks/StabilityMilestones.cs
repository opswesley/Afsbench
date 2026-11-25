using System.Globalization;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Benchmarks;

/// <summary>
/// Marcos da Estabilidade sem limite de tempo (Benchmarks): quanto tempo a peça aguentou sem nenhum problema
/// e o que isso quer dizer, em palavras simples.
/// </summary>
public static class StabilityMilestones
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Os marcos, em minutos.</summary>
    public static IReadOnlyList<int> Marks { get; } = [10, 30, 60];

    public const string Note = "30 minutos sem nenhum problema = peça estável. Para peça usada, vale deixar 1 hora.";

    /// <summary>O maior marco alcançado (0 se nenhum) e o que ele quer dizer.</summary>
    public static (int Reached, string Label) Level(TimeSpan ran)
    {
        var minutes = ran.TotalMinutes;
        return minutes >= 60 ? (60, "peça usada confirmada")
            : minutes >= 30 ? (30, "estável")
            : minutes >= 10 ? (10, "o básico passou")
            : (0, "pouco tempo");
    }

    /// <summary>
    /// A frase do último resultado de uma Estabilidade: "42 min sem problema", "Parou aos 12 min: motivo" ou, na
    /// memória, "Nenhum erro em 3 passadas (12 min)".
    /// </summary>
    public static string Summary(BenchmarkResult r)
    {
        var minutes = Detail(r, StabilityRunner.MinutesKey) ?? r.Score ?? 0;
        var whole = Math.Max(0, (int)Math.Floor(minutes));
        var errors = (long)(Detail(r, StabilityRunner.ErrorsKey) ?? 0);

        if (r.TestId == BenchmarkCatalog.RamStability.Id)
        {
            if (errors > 0)
                return $"{errors.ToString("N0", PtBr)} erro{(errors == 1 ? "" : "s")} de memória: a memória tem defeito ou está instável";
            if (r.Outcome == nameof(TestOutcome.Concluido))
            {
                var passes = (int)(Detail(r, StabilityRunner.PassesKey) ?? 0);
                return $"Nenhum erro em {passes} passada{(passes == 1 ? "" : "s")} ({whole} min)";
            }
            if (r.Outcome == nameof(TestOutcome.Interrompido))
                return $"Parado por você aos {whole} min, sem erro até ali";
            return r.Reason ?? "O teste não rodou";
        }

        return r.Outcome switch
        {
            nameof(TestOutcome.Concluido) => $"{whole} min sem problema",
            nameof(TestOutcome.Abortado) when whole >= 1 => $"Parou aos {whole} min: {r.Reason}",
            nameof(TestOutcome.Abortado) => $"Parou: {r.Reason}",
            _ => r.Reason ?? "O teste não rodou",
        };
    }

    private static double? Detail(BenchmarkResult r, string key) =>
        r.Details is { } d && d.TryGetValue(key, out var v) && double.IsFinite(v) ? v : null;
}
