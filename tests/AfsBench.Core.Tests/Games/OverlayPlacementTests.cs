using AfsBench.Core.Games;
using AfsBench.Core.Settings;

namespace AfsBench.Core.Tests.Games;

public sealed class OverlayPlacementTests
{
    private static readonly PixelRect Area = new(0, 0, 1920, 1040);

    [Theory]
    [InlineData(OverlayCorner.SuperiorEsquerdo, 24, 24)]
    [InlineData(OverlayCorner.SuperiorDireito, 1496, 24)]
    [InlineData(OverlayCorner.InferiorEsquerdo, 24, 716)]
    [InlineData(OverlayCorner.InferiorDireito, 1496, 716)]
    [InlineData(OverlayCorner.TopoCentro, 760, 24)]
    [InlineData(OverlayCorner.BaseCentro, 760, 716)]
    [InlineData(OverlayCorner.MeioEsquerdo, 24, 370)]
    [InlineData(OverlayCorner.MeioDireito, 1496, 370)]
    public void Corners(OverlayCorner corner, int x, int y) =>
        Assert.Equal((x, y), OverlayPlacement.Position(Area, 400, 300, corner));

    [Fact]
    public void SecondMonitor_UsesItsOffset() =>
        Assert.Equal((1944, 24), OverlayPlacement.Position(new PixelRect(1920, 0, 1920, 1040), 400, 300, OverlayCorner.SuperiorEsquerdo));

    [Fact]
    public void TooBig_StaysInside() =>
        Assert.Equal((0, 0), OverlayPlacement.Position(Area, 2000, 1200, OverlayCorner.InferiorDireito));

    [Fact]
    public void AlmostTooBig_HugsTheEdge() =>
        Assert.Equal((0, 0), OverlayPlacement.Position(Area, 1900, 1030, OverlayCorner.InferiorDireito));
}

public sealed class OverlayPlacementMarginTests
{
    [Fact]
    public void Margin_FollowsTheGivenValue() =>
        Assert.Equal((36, 36), OverlayPlacement.Position(new PixelRect(0, 0, 3840, 2160), 400, 300,
            AfsBench.Core.Settings.OverlayCorner.SuperiorEsquerdo, margin: 36));
}
