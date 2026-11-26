namespace AfsBench.Core.Network;

/// <summary>Acha na rota o salto do pulo: aquele em que o tempo mais aumenta em relação ao salto anterior.</summary>
public static class RouteJump
{
    /// <summary>Aumento mínimo, em ms, para valer como pulo (abaixo disso o tempo só cresce de forma regular).</summary>
    public const double MinIncreaseMs = 10;

    /// <summary>
    /// O número do salto do pulo e o aumento em ms, ou null quando nenhum salto passa do mínimo. Saltos sem resposta
    /// são pulados: o aumento é contado a partir do último salto que respondeu.
    /// </summary>
    public static (int Number, double Increase)? Find(IReadOnlyList<RouteHop> hops)
    {
        (int Number, double Increase)? best = null;
        double? previous = null;
        foreach (var h in hops)
        {
            if (h.Ms is not { } ms)
                continue;
            if (previous is { } before && ms - before >= MinIncreaseMs && (best is null || ms - before > best.Value.Increase))
                best = (h.Number, ms - before);
            previous = ms;
        }
        return best;
    }
}
