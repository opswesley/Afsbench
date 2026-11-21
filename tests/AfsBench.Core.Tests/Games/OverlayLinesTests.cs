using AfsBench.Core.Games;
using AfsBench.Core.Settings;

namespace AfsBench.Core.Tests.Games;

public sealed class OverlayLinesTests
{
    private static readonly DateTime Now = new(2026, 11, 21, 21, 7, 0);

    [Fact]
    public void Defaults_GiveOneLinePerPart()
    {
        var lines = OverlayLines.Build(OverlayDataBuilder.Sample, OverlayLines.Defaults, Now);
        Assert.Equal("142   7,0 ms   1% 88", lines.Single(l => l.Label == "FPS").Value);
        Assert.Equal("98%   74 °C   2580 MHz   145 W", lines.Single(l => l.Label == "GPU").Value);
        Assert.Equal("5,1 / 8 GB", lines.Single(l => l.Label == "VRAM").Value);
        Assert.Contains(lines, l => l.Label == "!" && l.Value.StartsWith("LIMITADO PELA GPU"));
        Assert.DoesNotContain(lines, l => l.Label == "HORA");
    }

    [Fact]
    public void OnlyChosenItems_AndMissingReadingsDisappear()
    {
        var lines = OverlayLines.Build(OverlayDataBuilder.Sample with { GpuTemp = null }, ["gpu_temp", "gpu_load", "clock"], Now);
        Assert.Equal("98%", lines.Single(l => l.Label == "GPU").Value);
        Assert.Equal("21:07", lines.Single(l => l.Label == "HORA").Value);
        Assert.DoesNotContain(lines, l => l.Label == "FPS");
    }

    [Fact]
    public void Settings_KeepOnlyKnownItems()
    {
        var s = new OverlaySettings { CustomItems = ["fps", "nao-existe", "fps"] }.Normalize();
        Assert.Equal(["fps"], s.CustomItems);
        Assert.Equal(OverlayLines.Defaults, new OverlaySettings().Normalize().CustomItems);
        Assert.Contains("personalizado", OverlaySettings.Styles);
    }
}
