using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

public sealed class OverlayCostTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 20, 0, 0, TimeSpan.Zero);

    /// <summary>Roda as 4 rodadas de 10 s com o FPS de cada estado; devolve o resultado.</summary>
    private static OverlayCostResult? Run(Func<int, double> fpsOfRound)
    {
        var m = new OverlayCostMeter(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(2));
        m.Start(T0);
        for (var s = 0; !m.Done && s < 100; s++)
            m.Add(T0.AddSeconds(s), fpsOfRound(Math.Min(m.Round, 3)));
        return m.Result();
    }

    [Fact]
    public void Overlay_Costing_2Percent_IsMeasured()
    {
        var r = Run(round => round % 2 == 0 ? 98 : 100)!;
        Assert.Equal(2, r.CostFps, 3);
        Assert.Equal(2, r.CostPct, 3);
        Assert.False(r.Unreliable);
    }

    [Fact]
    public void GameVaryingAlone_IsUnreliable()
    {
        var r = Run(round => round switch { 0 => 100, 1 => 100, 2 => 80, _ => 80 })!;
        Assert.True(r.Unreliable); // 20% de variação sozinho
    }

    [Fact]
    public void RoundWithoutReadings_HasNoResult()
    {
        Assert.Null(Run(round => round == 1 ? 0 : 100));
    }
}
