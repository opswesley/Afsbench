using AfsBench.Windows.Inventory;

namespace AfsBench.Windows.Tests.Inventory;

public class BatteryEstimateTests
{
    [Fact]
    public void NotebookDoLucas_11_5Wh_99PorCento_5_4W_DaQuaseDuasHoras()
    {
        // 11500 mWh x 99% / 5400 mW = 2,1 h.
        Assert.Equal(126, BatteryInfo.EstimateRunMinutes(11_500, 99, 5_400));
    }

    [Theory]
    [InlineData(null, 50L, 5000L)]
    [InlineData(10000L, null, 5000L)]
    [InlineData(10000L, 50L, null)]
    [InlineData(10000L, 50L, 0L)]
    [InlineData(10000L, 0L, 5000L)]
    public void SemDado_NaoEstima(long? full, long? pct, long? rate) => Assert.Null(BatteryInfo.EstimateRunMinutes(full, pct, rate));

    [Fact]
    public void ResultadoSemSentido_NaoEstima()
    {
        Assert.Null(BatteryInfo.EstimateRunMinutes(50_000, 100, 10));          // mais de 3 dias
        Assert.Null(BatteryInfo.EstimateRunMinutes(1, 1, 50_000_000));         // menos de 1 minuto
        Assert.Equal(60, BatteryInfo.EstimateRunMinutes(10_000, 150, 10_000)); // carga acima de 100% vale 100%
    }
}
