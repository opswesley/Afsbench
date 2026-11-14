using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

public sealed class BottleneckAnalyzerTests
{
    private static BottleneckSample S(double fps = 100, double gpu = 70, double core = 60, double vram = 50, double ram = 50,
        double gpuTemp = 60, double cpuTemp = 55) => new(fps, gpu, core, vram, ram, gpuTemp, cpuTemp, 83, 85);

    private static BottleneckAnalyzer Feed(BottleneckSample s, int times = 10, int? hz = 144, int? maxHz = null)
    {
        var a = new BottleneckAnalyzer(hz, maxHz);
        for (var i = 0; i < times; i++) a.Add(s);
        return a;
    }

    [Theory]
    [InlineData(Bottleneck.TermicoGpu, "GPU ESQUENTANDO")]
    [InlineData(Bottleneck.TermicoCpu, "CPU ESQUENTANDO")]
    [InlineData(Bottleneck.Vram, "VRAM CHEIA")]
    [InlineData(Bottleneck.Gpu, "LIMITADO PELA GPU")]
    [InlineData(Bottleneck.Cpu, "LIMITADO PELA CPU")]
    [InlineData(Bottleneck.Ram, "RAM CHEIA")]
    public void EachRule(Bottleneck kind, string title)
    {
        var s = kind switch
        {
            Bottleneck.TermicoGpu => S(gpuTemp: 80),
            Bottleneck.TermicoCpu => S(cpuTemp: 81),
            Bottleneck.Vram => S(vram: 98),
            Bottleneck.Gpu => S(gpu: 97),
            Bottleneck.Cpu => S(gpu: 60, core: 99),
            _ => S(ram: 95),
        };
        var v = Feed(s).Current!;
        Assert.Equal(kind, v.Kind);
        Assert.Equal(title, v.Title);
    }

    [Fact]
    public void CpuBound_SpreadOverManyThreads()
    {
        // Caso real (Driveclub no Xeon): GPU em 28%, CPU total em 67%, nenhum núcleo fixo em 95%.
        var a = new BottleneckAnalyzer(60, 75);
        for (var i = 0; i < 10; i++)
            a.Add(new BottleneckSample(30 + i % 3 * 8, 28, 80, 70, 83, 53, 56, 83, 85, CpuLoad: 67));
        Assert.Equal(Bottleneck.Cpu, a.Current!.Kind);
    }

    [Fact]
    public void Order_ThermalWinsOverGpu() => Assert.Equal(Bottleneck.TermicoGpu, Feed(S(gpu: 99, gpuTemp: 82)).Current!.Kind);

    [Fact]
    public void CappedAtMonitorRate()
    {
        var v = Feed(S(fps: 60, gpu: 50, core: 40), hz: 60).Current!;
        Assert.Equal(Bottleneck.FpsTravado, v.Kind);
        Assert.Equal("FPS TRAVADO EM 60", v.Title);
        Assert.Equal("IGUAL AO MONITOR (V-SYNC)", v.Detail);
    }

    [Fact]
    public void CappedByGameLimit()
    {
        var v = Feed(S(fps: 30, gpu: 40, core: 40), hz: 144).Current!;
        Assert.Equal("FPS TRAVADO EM 30", v.Title);
        Assert.Equal("LIMITE DE FPS OU V-SYNC", v.Detail);
    }

    [Fact]
    public void FarAboveMonitor()
    {
        var a = new BottleneckAnalyzer(60, null);
        for (var i = 0; i < 10; i++) a.Add(S(fps: 140 + i % 2 * 20, gpu: 70, core: 60));
        Assert.Equal(Bottleneck.AcimaDoMonitor, a.Current!.Kind);
        Assert.Equal("MONITOR MOSTRA SÓ 60", a.Current.Title);
    }

    [Fact]
    public void NothingClear_NoWarning()
    {
        var a = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 10; i++) a.Add(S(fps: 80 + i * 4, gpu: 70, core: 60));
        Assert.Null(a.Current);
    }

    [Fact]
    public void NeedsFiveReadings() => Assert.Null(Feed(S(gpu: 99), times: 4).Current);

    [Fact]
    public void Hysteresis_NeedsThreeEqualVerdictsToChange()
    {
        var a = Feed(S(gpu: 99));
        Assert.Equal(Bottleneck.Gpu, a.Current!.Kind);
        // Muda a situação: a janela de 10 s ainda tem leituras velhas, então leva algumas avaliações.
        for (var i = 0; i < 2; i++) a.Add(S(ram: 95, gpu: 50, core: 40, fps: 80 + i * 9));
        Assert.Equal(Bottleneck.Gpu, a.Current!.Kind);
    }

    [Fact]
    public void MissingReadings_AreIgnored()
    {
        var a = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 10; i++) a.Add(new BottleneckSample(100 + i * 5, null, null, null, null, null, null, 83, 85));
        Assert.Null(a.Current);
    }

    [Fact]
    public void Summary_ListsRulesThatHeldMostOfTheTime()
    {
        var a = Feed(S(gpu: 98), times: 30, hz: 60, maxHz: 75);
        var lines = a.Summary();
        Assert.Contains(lines, l => l.StartsWith("Limitado pela GPU em", StringComparison.Ordinal));
        Assert.Contains("Monitor em 60 Hz, aceita 75 Hz: dá para subir nas configurações de vídeo do Windows", lines);
    }

    [Fact]
    public void Summary_NothingClear()
    {
        var a = new BottleneckAnalyzer(144, 144);
        for (var i = 0; i < 20; i++) a.Add(S(fps: 80 + i % 5 * 6, gpu: 70, core: 60));
        Assert.Equal(["Sem gargalo claro"], a.Summary());
    }
}
