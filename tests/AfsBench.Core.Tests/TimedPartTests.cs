using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests;

public class TimedPartTests
{
    [Fact]
    public async Task ParteTravada_DuasVezes_SoComecaUmaLeitura()
    {
        var calls = 0;
        using var release = new ManualResetEventSlim();
        var part = new TimedPart<int>("usb", () => { Interlocked.Increment(ref calls); release.Wait(); return 1; });
        var ct = TestContext.Current.CancellationToken;

        var first = await part.RunAsync(TimeSpan.FromMilliseconds(50), ct);
        var second = await part.RunAsync(TimeSpan.FromMilliseconds(50), ct);
        release.Set();

        Assert.Equal(TimedPartStatus.TimedOut, first.Status);
        Assert.Equal(TimedPartStatus.Skipped, second.Status);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task DepoisDeTerminar_LeDeNovo()
    {
        var calls = 0;
        var part = new TimedPart<int>("rede", () => Interlocked.Increment(ref calls));
        var ct = TestContext.Current.CancellationToken;
        var a = await part.RunAsync(TimeSpan.FromSeconds(5), ct);
        var b = await part.RunAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal((TimedPartStatus.Ok, 1), (a.Status, a.Value));
        Assert.Equal((TimedPartStatus.Ok, 2), (b.Status, b.Value));
    }

    [Fact]
    public async Task Excecao_ViraFalha()
    {
        var part = new TimedPart<int>("tpm", () => throw new InvalidOperationException());
        var r = await part.RunAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(TimedPartStatus.Failed, r.Status);
        Assert.False(r.Ok);
    }
}
