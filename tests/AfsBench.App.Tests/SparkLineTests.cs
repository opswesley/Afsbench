using Avalonia;
using AfsBench.App.Controls;

namespace AfsBench.App.Tests;

public class SparkLineTests
{
    [Fact]
    public void Points_EscalaFixa_NaoEstica()
    {
        // Dois valores iguais a 50 numa escala de 0 a 100 ficam no meio, não esticam até o topo.
        var pts = SparkLine.Points([50, 50], 0, 100, new Size(200, 60));
        Assert.Equal(2, pts.Count);
        Assert.All(pts, p => Assert.InRange(p.Y, 30 - 6, 30 + 6));
    }

    [Fact]
    public void Points_ValorNulo_NaoViraZero()
    {
        var pts = SparkLine.Points([10, null, 10], 0, 100, new Size(200, 60));
        Assert.Equal(2, pts.Count);
        // O ponto do meio (x = 100) não existe: nada de 0 no lugar.
        Assert.DoesNotContain(pts, p => Math.Abs(p.X - 100) < 0.001);
    }

    [Fact]
    public void Points_Vazio_DevolveVazio()
    {
        Assert.Empty(SparkLine.Points([], 0, 100, new Size(200, 60)));
        Assert.Empty(SparkLine.Points([null, null], 0, 100, new Size(200, 60)));
    }

    [Fact]
    public void Points_NaN_TrataComoSemLeitura()
    {
        var pts = SparkLine.Points([10, double.NaN, double.PositiveInfinity, 10], 0, 100, new Size(300, 60));
        Assert.Equal(2, pts.Count);
        Assert.All(pts, p => Assert.True(double.IsFinite(p.Y)));
    }
}
