using AfsBench.Core.Updates;

namespace AfsBench.Core.Tests.Updates;

public class UpdateCheckerTests
{
    private static Func<string, CancellationToken, Task<string?>> Rede(string? corpo) => (_, _) => Task.FromResult(corpo);

    [Fact]
    public async Task VersaoMaisNova_AvisaEGuardaOEndereco()
    {
        var r = await UpdateChecker.CheckAsync(Rede("""{"tag_name":"v1.2.0","html_url":"https://github.com/opswesley/AfsBench/releases/tag/v1.2.0"}"""), new Version(1, 0, 0));
        Assert.Equal(UpdateState.Available, r.State);
        Assert.Equal("https://github.com/opswesley/AfsBench/releases/tag/v1.2.0", r.Url);
        Assert.Contains("1.2.0", r.Message);
    }

    [Fact]
    public async Task MesmaVersao_OuMaisAntiga_DizQueEstaEmDia()
    {
        var igual = await UpdateChecker.CheckAsync(Rede("""{"tag_name":"v1.0.0"}"""), new Version(1, 0, 0));
        var antiga = await UpdateChecker.CheckAsync(Rede("""{"tag_name":"0.8"}"""), new Version(1, 0, 0));
        Assert.Equal(UpdateState.UpToDate, igual.State);
        Assert.Equal(UpdateState.UpToDate, antiga.State);
        Assert.Null(igual.Url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("""{"message":"Not Found"}""")]
    [InlineData("""{"tag_name":"beta"}""")]
    public async Task RespostaRuim_NuncaQuebra_EViraFalha(string? corpo)
    {
        var r = await UpdateChecker.CheckAsync(Rede(corpo), new Version(1, 0, 0));
        Assert.Equal(UpdateState.Failed, r.State);
    }

    [Fact]
    public async Task RedeQueLancaExcecao_ViraFalha()
    {
        var r = await UpdateChecker.CheckAsync((_, _) => throw new HttpRequestException("sem internet"), new Version(1, 0, 0));
        Assert.Equal(UpdateState.Failed, r.State);
    }

    [Fact]
    public async Task EnderecoDeFora_NaoVira_OBotao()
    {
        var r = await UpdateChecker.CheckAsync(Rede("""{"tag_name":"v2.0.0","html_url":"https://site-malicioso.com/baixar"}"""), new Version(1, 0, 0));
        Assert.Equal(UpdateState.Available, r.State);
        Assert.Equal(UpdateChecker.ReleasesPage + "/latest", r.Url);
        Assert.False(UpdateChecker.IsAllowedUrl("https://github.com/outro/repo/releases"));
        Assert.False(UpdateChecker.IsAllowedUrl("http://github.com/opswesley/AfsBench/releases"));
    }
}
