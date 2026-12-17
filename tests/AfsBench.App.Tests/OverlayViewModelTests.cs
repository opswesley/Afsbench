using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Avalonia.Media;

namespace AfsBench.App.Tests;

public sealed class OverlayViewModelTests
{
    private static readonly OverlaySettings Defaults = new();

    private static OverlayViewModel Vm(OverlayData d, OverlaySettings? s = null)
    {
        var vm = new OverlayViewModel();
        vm.Apply(d, s ?? Defaults);
        return vm;
    }

    [Fact]
    public void Formats_LikeTheMockup()
    {
        var vm = Vm(OverlayDataBuilder.Sample);
        Assert.Equal("142", vm.Fps);
        Assert.Equal("97", vm.Min);
        Assert.Equal("131", vm.Average);
        Assert.Equal("168", vm.Max);
        Assert.Equal("88", vm.Low);
        Assert.Equal("74", vm.GpuTemp);
        Assert.Equal("98", vm.GpuLoad);
        Assert.Equal("145", vm.GpuPower);
        Assert.Equal("2580", vm.GpuClock);
        Assert.Equal("7,0 ms", vm.FrameTime);
        Assert.Equal("9,8", vm.Ram);
        Assert.Equal("5,1", vm.Vram);
        Assert.Equal("3,6", vm.CpuClock);
        Assert.Equal("RTX 5060", vm.GpuName);
        Assert.Equal(0.98, vm.GpuLoadFraction, 3);
        Assert.Null(vm.RecordingText);
        Assert.Equal(" / 8 GB", vm.VramUnit);
        Assert.Equal("86", vm.GpuHotspot);
    }

    [Fact]
    public void NoHotspotOrVramTotal_FallsBackToPlainLabels()
    {
        var vm = Vm(OverlayDataBuilder.Sample with { GpuHotspot = null, VramTotalGb = null });
        Assert.Equal(" GB", vm.VramUnit);
        Assert.Null(vm.GpuHotspot);
    }

    [Fact]
    public void Missing_ShowsDash()
    {
        var vm = Vm(OverlayDataBuilder.Sample with { GpuTemp = null, Fps = null, Stats = null, RamUsedGb = null });
        Assert.Equal("-", vm.GpuTemp);
        Assert.Equal("-", vm.Fps);
        Assert.Equal("-", vm.Min);
        Assert.Equal("-", vm.Ram);
        Assert.Equal(0, vm.GpuTempFraction);
    }

    [Fact]
    public void Recording_ShowsTimer() =>
        Assert.Equal("● Gravando 00:42", Vm(OverlayDataBuilder.Sample with { Recording = TimeSpan.FromSeconds(42) }).RecordingText);

    [Fact]
    public void FanText_ZeroRpm_IsParada() => Assert.Equal("PARADA", Vm(OverlayDataBuilder.Sample with { FanRpm = 0 }).FanText);

    [Fact]
    public void FanText_Manual_IsGirando() =>
        Assert.Equal("GIRANDO", Vm(OverlayDataBuilder.Sample, Defaults with { Fans = FanMode.Manual }).FanText);

    [Fact]
    public void FanText_NoSensor_FallsBackToManual() =>
        Assert.Equal("GIRANDO", Vm(OverlayDataBuilder.Sample with { FanRpm = null, FanPercent = null }).FanText);

    [Fact]
    public void FanText_PercentOnly() => Assert.Equal("45%", Vm(OverlayDataBuilder.Sample with { FanRpm = null, FanPercent = 45 }).FanText);

    [Fact]
    public void FanOff_HidesFansAndStops()
    {
        var vm = Vm(OverlayDataBuilder.Sample, Defaults with { Fans = FanMode.Desligado });
        Assert.Equal("PARADA", vm.FanText);
        Assert.Equal(0, vm.FanTargetRpm);
    }

    [Fact]
    public void Accent_FromSettings()
    {
        var vm = Vm(OverlayDataBuilder.Sample, Defaults with { Accent = "#2CF58E", Scale = 1.5, Style = "grande" });
        Assert.Equal(Color.Parse("#2CF58E"), ((ISolidColorBrush)vm.Accent).Color);
        Assert.Equal(1.5, vm.Scale);
        Assert.Equal("grande", vm.Style);
    }

    // Mini gráficos dos modelos: os últimos 30 s (60 pontos), sem leitura ausente virar zero, e o 0,1% low.
    [Fact]
    public void History_KeepsTheLast60_SkipsMissing_AndShowsPointOneLow()
    {
        var vm = new OverlayViewModel();
        for (var i = 0; i < 70; i++)
            vm.Apply(OverlayDataBuilder.Sample with { Fps = i }, Defaults);
        Assert.Equal(OverlayViewModel.HistoryLength, vm.FpsHistory.Count);
        Assert.Equal(69, vm.FpsHistory[^1]);
        Assert.Equal(10, vm.FpsHistory[0]);
        vm.Apply(OverlayDataBuilder.Sample with { Fps = null, GpuTemp = null }, Defaults);
        Assert.Equal(OverlayViewModel.HistoryLength, vm.FpsHistory.Count);
        Assert.Equal(69, vm.FpsHistory[^1]);
        Assert.Equal("70", vm.PointOneLow);
        Assert.NotEmpty(vm.GpuLoadHistory);
    }

    // Os dois botões do Overlay valem para os modelos novos: nome do jogo e logo, ligados de fábrica.
    [Fact]
    public void GameNameAndLogo_FollowTheSettings()
    {
        Assert.True(Vm(OverlayDataBuilder.Sample).ShowGameName);
        var off = Vm(OverlayDataBuilder.Sample, new OverlaySettings { ShowGameName = false, ShowLogo = false });
        Assert.False(off.ShowGameName);
        Assert.False(off.ShowLogo);
    }}
