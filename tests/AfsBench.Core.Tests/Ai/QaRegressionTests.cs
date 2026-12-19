using AfsBench.Core.Ai;
using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Ai;

/// <summary>Erros achados na revisão de QA de dezembro de 2026, para não voltarem.</summary>
public class QaRegressionTests
{
    [Fact]
    public void TodaAcaoDaLista_ComNumeroNoId_ApareceNaResposta()
    {
        foreach (var a in AiActions.All)
        {
            var (text, acoes) = AiActions.Extract($"Posso fazer isso. [[acao:{a.Id}]]");
            Assert.Contains(acoes, x => x.Id == a.Id);
            Assert.DoesNotContain("[[", text);
        }
    }

    [Fact]
    public void TodaAcaoQueMudaOPc_TemTextoDeConfirmacao()
    {
        Assert.All(AiActions.All.Where(a => a.ChangesPc), a => Assert.False(string.IsNullOrWhiteSpace(a.Confirm), a.Id));
    }

    [Fact]
    public void ArgumentoExtra_ComQuebraDeLinhaNoFim_ERecusado()
    {
        Assert.Null(LaunchProfile.SafeExtra("-novid\n"));
        Assert.Equal("-novid -high", LaunchProfile.SafeExtra("-novid  -high"));
    }

    [Fact]
    public void FpsMedio_NaoEstouraEmTransmissaoMuitoLonga()
    {
        // 3 milhões de quadros (mais de 5 horas a 144 fps) passavam de 2,1 bilhões ao multiplicar por 1000.
        var acc = new FpsAccumulator(TimeSpan.Zero);
        var t = 0.0;
        for (var i = 0; i < 3_000_000; i++) { t += 1000.0 / 144; acc.AddPresent(t); }
        var s = acc.Summary(exact: true);
        Assert.NotNull(s);
        Assert.InRange(s!.Average, 130, 150);
    }
}
