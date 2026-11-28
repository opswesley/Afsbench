using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

public sealed class FpsAccumulatorTests
{
    private static void Feed(FpsAccumulator acc, ref double t, double fps, double seconds)
    {
        var frames = (int)Math.Round(fps * seconds);
        for (var i = 0; i < frames; i++)
        {
            t += 1000 / fps;
            acc.AddPresent(t);
        }
    }

    [Fact]
    public void Constant60Fps_GivesSixtyEverywhere()
    {
        var acc = new FpsAccumulator(TimeSpan.Zero);
        for (var i = 0; i <= 600; i++)
            acc.AddPresent(i * 1000.0 / 60);

        var s = acc.Summary()!;
        Assert.Equal(60, s.Average, 0.5);
        Assert.Equal(60, s.Min, 0.5);
        Assert.Equal(60, s.Max, 0.5);
        Assert.Equal(60, s.OnePercentLow, 0.5);
        Assert.Equal(10, s.Measured.TotalSeconds, 0.1);
    }

    [Fact]
    public void MinIsWorstOneSecondAverage_NotASingleHitch()
    {
        var acc = new FpsAccumulator(TimeSpan.Zero);
        var t = 0.0;
        acc.AddPresent(t);
        Feed(acc, ref t, 100, 5);
        t += 200;
        acc.AddPresent(t);
        Feed(acc, ref t, 100, 5);

        var s = acc.Summary()!;
        Assert.InRange(s.Min, 75, 85);
        Assert.Equal(100, s.Max, 1);
    }

    [Fact]
    public void IgnoresFramesInsideTheFirstWindow()
    {
        var acc = new FpsAccumulator(TimeSpan.FromSeconds(15));
        var t = 0.0;
        acc.AddPresent(t);
        Feed(acc, ref t, 10, 15);
        Feed(acc, ref t, 120, 10);

        var s = acc.Summary()!;
        Assert.True(s.Min >= 119, $"Min {s.Min}");
        Assert.Equal(10, s.Measured.TotalSeconds, 0.1);
    }

    [Fact]
    public void PausesInBackground_AreNotCounted()
    {
        // Alt+Tab ou tela de carregamento parada: o jogo para de desenhar por 5 s. Isso não é travada de jogo.
        var acc = new FpsAccumulator(TimeSpan.Zero);
        var t = 0.0;
        acc.AddPresent(t);
        Feed(acc, ref t, 60, 5);
        acc.NoteBackground();
        t += 5000;
        acc.AddPresent(t);
        Feed(acc, ref t, 60, 5);
        var s = acc.Summary()!;
        Assert.Equal(60, s.Min, 1);
        Assert.Equal(60, s.Average, 1);
        Assert.Equal(60, s.PointOnePercentLow, 2);
        Assert.Equal(10, s.Measured.TotalSeconds, 0.2);
    }

    [Fact]
    public void MenusAndLoadingScreens_AreLeftOut()
    {
        // Caso real (007 First Light): menu a ~1000 FPS, carregamento a 5 FPS e o jogo a 60 com quedas para 45.
        var acc = new FpsAccumulator(TimeSpan.Zero);
        var t = 0.0;
        acc.AddPresent(t);
        Feed(acc, ref t, 1000, 20);
        Feed(acc, ref t, 5, 10);
        for (var i = 0; i < 10; i++)
        {
            Feed(acc, ref t, 60, 9);
            Feed(acc, ref t, 45, 1);
        }

        var s = acc.Summary()!;
        Assert.InRange(s.Average, 57, 60);
        Assert.InRange(s.Max, 59, 61);
        Assert.InRange(s.Min, 44, 46);
        Assert.InRange(s.OnePercentLow, 44, 46);
        Assert.Equal(100, s.Measured.TotalSeconds, 1);
        Assert.Equal(30, s.Excluded!.Value.TotalSeconds, 1);
    }

    [Fact]
    public void RealStutterInsideNormalSeconds_StillCounts()
    {
        // Um quadro de 150 ms a cada 2 s num jogo a 60: o segundo continua normal, a travada aparece no 1% low.
        var acc = new FpsAccumulator(TimeSpan.Zero);
        var t = 0.0;
        acc.AddPresent(t);
        for (var i = 0; i < 30; i++)
        {
            Feed(acc, ref t, 60, 2);
            t += 150;
            acc.AddPresent(t);
        }
        var s = acc.Summary()!;
        Assert.Equal(TimeSpan.Zero, s.Excluded);
        Assert.True(s.OnePercentLow < 20, $"1% low {s.OnePercentLow}");
    }

    [Fact]
    public void LessThanOneSecond_ReturnsNull()
    {
        var acc = new FpsAccumulator(TimeSpan.Zero);
        var t = 0.0;
        acc.AddPresent(t);
        Feed(acc, ref t, 60, 0.5);
        Assert.Null(acc.Summary());
    }

    [Fact]
    public void CurrentFps_UsesLastHalfSecond()
    {
        var stamps = new List<double>();
        var t = 0.0;
        for (var i = 0; i < 100; i++) stamps.Add(t += 1000.0 / 50);
        for (var i = 0; i < 144; i++) stamps.Add(t += 1000.0 / 144);

        Assert.Equal(144, FpsAccumulator.CurrentFps(stamps, t)!.Value, 3);
    }

    [Fact]
    public void CurrentFps_TooFewFrames_IsNull() =>
        Assert.Null(FpsAccumulator.CurrentFps([1000], 1000));

    [Fact]
    public void ForegroundFreeze_CountsAsStutter()
    {
        var acc = new FpsAccumulator(TimeSpan.Zero);
        var t = 0.0;
        acc.AddPresent(t);
        Feed(acc, ref t, 60, 5);
        t += 3000;
        acc.AddPresent(t);
        Feed(acc, ref t, 60, 5);
        var s = acc.Summary()!;
        Assert.Equal(0, s.Min);
        Assert.True(s.OnePercentLow < 30, $"1% low {s.OnePercentLow}");
        Assert.Equal(13, s.Measured.TotalSeconds, 0.5);
    }

    [Fact]
    public void VeryLongGap_IsPauseEvenInForeground()
    {
        var acc = new FpsAccumulator(TimeSpan.Zero);
        var t = 0.0;
        acc.AddPresent(t);
        Feed(acc, ref t, 60, 5);
        t += 20000;
        acc.AddPresent(t);
        Feed(acc, ref t, 60, 5);
        var s = acc.Summary()!;
        Assert.Equal(60, s.Min, 1);
        Assert.Equal(10, s.Measured.TotalSeconds, 0.2);
    }

    [Fact]
    public void DropsAfterLoadingWindow_AreNotHidden()
    {
        var acc = new FpsAccumulator(TimeSpan.Zero);
        var t = 0.0;
        acc.AddPresent(t);
        Feed(acc, ref t, 60, 70);
        Feed(acc, ref t, 10, 3);
        Feed(acc, ref t, 60, 10);
        var s = acc.Summary()!;
        Assert.InRange(s.Min, 9, 11);
    }

    [Fact]
    public void OutOfOrderFrame_IsAcceptedAndSplitsTheLastInterval()
    {
        var acc = new FpsAccumulator(TimeSpan.Zero);
        for (var i = 0; i <= 2000; i += 10)
            acc.AddPresent(i);
        var before = acc.Summary()!;
        acc.AddPresent(1995); // atrasado, dentro do último intervalo (1990..2000)
        var after = acc.Summary();
        Assert.Equal(TimeSpan.FromSeconds(2), acc.Measured);
        Assert.NotNull(before);
        Assert.NotNull(after);
        Assert.Equal(before.Min, after.Min, 1);
    }

    // Partida longa: a tela recebe o resumo de tempos em tempos (não refaz a partida inteira a cada segundo), mas o
    // resumo para salvar é sempre o de agora.
    [Fact]
    public void LongSession_LiveSummaryRefreshesLessOften_ButSavingIsExact()
    {
        var acc = new FpsAccumulator(TimeSpan.Zero);
        double t = 0;
        Feed(acc, ref t, 60, 3000);
        var live = acc.Summary()!;
        Feed(acc, ref t, 120, 3);
        Assert.Same(live, acc.Summary()); // 3 s depois, numa partida de 50 min: ainda o mesmo
        var exact = acc.Summary(exact: true)!;
        Assert.True(exact.Max > live.Max);
        Assert.True(exact.Measured > live.Measured);
    }
}
