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
    public void Gpu_UsesMedian_AndNinetyPercent()
    {
        // Jogo limitado pela GPU com quedas rápidas (OBS gravando): média 88, mediana 93.
        var a = new BottleneckAnalyzer(144, null);
        double[] loads = [93, 94, 60, 93, 92, 94, 61, 93, 95, 93];
        foreach (var l in loads) a.Add(S(fps: 70 + l % 7, gpu: l));
        Assert.Equal(Bottleneck.Gpu, a.Current!.Kind);
    }

    [Fact]
    public void Gpu_AtThePowerLimit_SaysSo()
    {
        var a = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 10; i++) a.Add(S(gpu: 98) with { GpuPowerLimited = true });
        Assert.Equal("NO LIMITE DE ENERGIA", a.Current!.Detail);
        var b = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 10; i++) b.Add(S(gpu: 98) with { GpuPowerLimited = false });
        Assert.Equal("A PLACA ESTÁ NO MÁXIMO", b.Current!.Detail);
    }

    [Fact]
    public void Cpu_NamesTheBusiestCore()
    {
        var a = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 10; i++) a.Add(S(gpu: 50, core: 98) with { BusiestCore = "NÚCLEO 3" });
        Assert.Equal("NÚCLEO 3 NO MÁXIMO", a.Current!.Detail);
    }

    [Fact]
    public void Cpu_WholeProcessorBusy()
    {
        var a = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 10; i++) a.Add(S(fps: 40 + i % 3 * 6, gpu: 30, core: 70) with { CpuLoad = 70 });
        Assert.Equal("PROCESSADOR TODO OCUPADO", a.Current!.Detail);
    }

    [Fact]
    public void Thermal_UsesRealThrottleWhenTheDriverTellsIt()
    {
        // 80 °C mas a NVIDIA diz que não está cortando clock: não é gargalo térmico.
        var a = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 10; i++) a.Add(S(gpu: 97, gpuTemp: 80) with { GpuThermalThrottle = false });
        Assert.Equal(Bottleneck.Gpu, a.Current!.Kind);

        var b = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 10; i++) b.Add(S(gpu: 97, gpuTemp: 70) with { GpuThermalThrottle = true });
        Assert.Equal(Bottleneck.TermicoGpu, b.Current!.Kind);
        Assert.Equal("CORTANDO CLOCK · CONFIRA O COOLER", b.Current.Detail);
    }

    [Theory]
    [InlineData(Bottleneck.Gpu)]
    [InlineData(Bottleneck.Cpu)]
    [InlineData(Bottleneck.Vram)]
    [InlineData(Bottleneck.FpsTravado)]
    public void Advice_IsThere(Bottleneck kind) => Assert.True(BottleneckAnalyzer.Advice(kind).Length > 40);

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
    public void Window_IsInSeconds_NotReadings()
    {
        // Sensores a cada meio segundo: 4 s de leituras são 9 leituras, não 5.
        var t0 = DateTimeOffset.UnixEpoch;
        var a = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 8; i++) a.Add(S(gpu: 99) with { At = t0.AddMilliseconds(500 * i) });
        Assert.Null(a.Current);
        a.Add(S(gpu: 99) with { At = t0.AddSeconds(4) });
        Assert.Equal(Bottleneck.Gpu, a.Current!.Kind);
    }

    [Fact]
    public void Summary_CountsTime_AndSkipsPauses()
    {
        // 20 s de GPU no limite, um buraco de 5 min (jogo pausado) e 10 s sem gargalo: a GPU fica com mais de 30%.
        var t0 = DateTimeOffset.UnixEpoch;
        var a = new BottleneckAnalyzer(144, null);
        for (var i = 0; i < 20; i++) a.Add(S(gpu: 99) with { At = t0.AddSeconds(i) });
        for (var i = 0; i < 10; i++) a.Add(S(fps: 80 + i % 5 * 6, gpu: 70, core: 60) with { At = t0.AddSeconds(320 + i) });
        Assert.Contains(a.Summary(), l => l.StartsWith("Limitado pela GPU em", StringComparison.Ordinal));
    }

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
    public void Summary_NoHzTip_WhenTheGameLoweredTheHz()
    {
        // Windows em 75 Hz (o máximo), jogo em tela cheia exclusiva a 60 Hz: não é para mexer no Windows.
        var a = new BottleneckAnalyzer(60, 75, 75);
        for (var i = 0; i < 20; i++) a.Add(S(gpu: 98));
        Assert.DoesNotContain(a.Summary(), l => l.StartsWith("Monitor em", StringComparison.Ordinal));
    }

    [Fact]
    public void Summary_NothingClear()
    {
        var a = new BottleneckAnalyzer(144, 144);
        for (var i = 0; i < 20; i++) a.Add(S(fps: 80 + i % 5 * 6, gpu: 70, core: 60));
        Assert.Equal(["Sem gargalo claro"], a.Summary());
    }

    [Fact]
    public void Cpu_WithoutGpuReading_SaysSoHonestly()
    {
        var a = new BottleneckAnalyzer(60, 60);
        for (var i = 0; i < 10; i++)
            a.Add(new BottleneckSample(30, null, 98, 50, 50, null, 55, 83, 85));
        Assert.Equal(Bottleneck.Cpu, a.Current!.Kind);
        Assert.Contains("SEM LEITURA DA PLACA", a.Current!.Detail);
    }

    [Fact]
    public void Cpu_WithoutGpuReading_HighFps_IsNotCpu()
    {
        var a = new BottleneckAnalyzer(144, 144);
        for (var i = 0; i < 10; i++)
            a.Add(new BottleneckSample(100 + i % 3 * 8, null, 98, 50, 50, null, 55, 83, 85));
        Assert.NotEqual(Bottleneck.Cpu, a.Current?.Kind);
    }
}
