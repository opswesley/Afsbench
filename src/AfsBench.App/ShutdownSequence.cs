using Microsoft.Extensions.Logging;

namespace AfsBench.App;

/// <summary>
/// Passos do fechamento do programa. Cada passo roda sozinho: um erro ou um travamento num passo não impede os
/// seguintes (desfazer o modo jogo, voltar o perfil da placa, parar cargas e sensores). Passos que podem travar
/// (driver, sensores) têm tempo limite; se passar, o fechamento segue e o passo fica anotado no log.
/// </summary>
public sealed class ShutdownSequence(ILogger? log)
{
    private readonly List<(string Name, Action Run, TimeSpan? Timeout)> steps = [];

    /// <summary>Passo rápido, rodado aqui mesmo; só o erro é contido.</summary>
    public ShutdownSequence Step(string name, Action run)
    {
        steps.Add((name, run, null));
        return this;
    }

    /// <summary>Passo que pode travar: roda à parte e o fechamento espera no máximo <paramref name="timeout"/>.</summary>
    public ShutdownSequence Step(string name, Action run, TimeSpan timeout)
    {
        steps.Add((name, run, timeout));
        return this;
    }

    /// <summary>Roda todos os passos em ordem. Devolve os nomes dos que falharam ou passaram do tempo.</summary>
    public IReadOnlyList<string> Run()
    {
        var problems = new List<string>();
        foreach (var (name, run, timeout) in steps)
        {
            try
            {
                if (timeout is not { } limit)
                {
                    run();
                    continue;
                }
                var task = Task.Run(run);
                if (!task.Wait(limit))
                {
                    log?.LogWarning("Fechamento: \"{Step}\" passou de {Seconds} s e foi deixado para trás", name, limit.TotalSeconds);
                    problems.Add(name);
                }
            }
            catch (Exception ex)
            {
                var error = ex is AggregateException { InnerExceptions.Count: 1 } agg ? agg.InnerException! : ex;
                log?.LogWarning(error, "Fechamento: \"{Step}\" deu erro; os próximos passos continuam", name);
                problems.Add(name);
            }
        }
        return problems;
    }
}
