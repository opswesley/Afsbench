namespace AfsBench.App.Tests;

public sealed class ShutdownSequenceTests
{
    // Um passo com erro no meio não pode pular a limpeza que vem depois (ex.: voltar o plano de energia).
    [Fact]
    public void FailingStep_DoesNotSkipTheNextSteps()
    {
        var ran = new List<string>();
        var problems = new ShutdownSequence(null)
            .Step("a", () => ran.Add("a"))
            .Step("quebra", () => throw new InvalidOperationException("falhou"))
            .Step("quebra com tempo", () => throw new IOException("disco"), TimeSpan.FromSeconds(2))
            .Step("b", () => ran.Add("b"))
            .Run();

        Assert.Equal(["a", "b"], ran);
        Assert.Equal(["quebra", "quebra com tempo"], problems);
    }

    // Um passo que trava (ex.: driver de sensor) é deixado para trás depois do tempo limite e o fechamento segue.
    [Fact]
    public void HangingStep_IsLeftBehindAfterItsTimeout()
    {
        using var never = new ManualResetEventSlim();
        var ranAfter = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var problems = new ShutdownSequence(null)
            .Step("trava", () => never.Wait(TimeSpan.FromSeconds(30)), TimeSpan.FromMilliseconds(200))
            .Step("depois", () => ranAfter = true)
            .Run();

        never.Set();
        Assert.True(ranAfter);
        Assert.Equal(["trava"], problems);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void AllStepsOk_ReportsNoProblems() =>
        Assert.Empty(new ShutdownSequence(null).Step("a", () => { }).Step("b", () => { }, TimeSpan.FromSeconds(1)).Run());
}
