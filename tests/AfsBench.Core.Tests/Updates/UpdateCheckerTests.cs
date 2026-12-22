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
    public async Task ListaComVersaoBeta_PegaAMaior_EIgnoraRascunho()
    {
        var lista = """[{"tag_name":"v0.0.2-b","prerelease":true},{"tag_name":"v0.0.3-beta","prerelease":true,"html_url":"https://github.com/opswesley/AfsBench/releases/tag/v0.0.3-beta"},{"tag_name":"v9.0.0","draft":true}]""";
        var r = await UpdateChecker.CheckAsync(Rede(lista), new Version(0, 0, 2));
        Assert.Equal(UpdateState.Available, r.State);
        Assert.Equal("0.0.3", r.Version);
        var vazia = await UpdateChecker.CheckAsync(Rede("[]"), new Version(0, 0, 2));
        Assert.Equal(UpdateState.Failed, vazia.State);
    }

    [Fact]
    public async Task NotasDaRelease_ChegamLimpas_ParaMostrarNoApp()
    {
        var json = """{"tag_name":"v0.0.4-beta","body":"## O que mudou\r\n\r\n**Modo RAM**\r\n- Barra de [carregamento](https://x.com) com `etapa`\r\n\r\n**Full Changelog**: https://github.com/a/b"}""";
        var r = await UpdateChecker.CheckAsync(Rede(json), new Version(0, 0, 3));
        Assert.Equal(UpdateState.Available, r.State);
        Assert.NotNull(r.Notes);
        Assert.Contains("• Barra de carregamento com etapa", r.Notes);
        Assert.Contains("O QUE MUDOU", r.Notes);
        Assert.DoesNotContain("**", r.Notes);
        Assert.DoesNotContain("Full Changelog", r.Notes);
        Assert.Null((await UpdateChecker.CheckAsync(Rede("""{"tag_name":"v0.0.4"}"""), new Version(0, 0, 3))).Notes);
    }

    [Fact]
    public async Task VersaoComQuartoNumero_EComparadaEMostrada_EOZipVemDosAnexos()
    {
        var json = """{"tag_name":"v0.0.4.2-beta","assets":[{"browser_download_url":"https://evil.com/x.zip"},{"browser_download_url":"https://github.com/opswesley/Afsbench/releases/download/v0.0.4.2-beta/AfsBench-0.0.4.2-beta.zip"}]}""";
        var r = await UpdateChecker.CheckAsync(Rede(json), new Version(0, 0, 4));
        Assert.Equal(UpdateState.Available, r.State);
        Assert.Equal("0.0.4.2", r.Version);
        Assert.EndsWith("AfsBench-0.0.4.2-beta.zip", r.AssetUrl);
        Assert.Equal("0.0.4.2", UpdateChecker.Format(new Version(0, 0, 4, 2)));
        Assert.Equal("0.0.4", UpdateChecker.Format(new Version(0, 0, 4, 0)));
        Assert.Equal(UpdateState.UpToDate, (await UpdateChecker.CheckAsync(Rede(json), new Version(0, 0, 4, 2))).State);
        Assert.Null((await UpdateChecker.CheckAsync(Rede("""{"tag_name":"v0.0.5"}"""), new Version(0, 0, 4))).AssetUrl);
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
        Assert.Equal(UpdateChecker.ReleasesPage, r.Url);
        Assert.False(UpdateChecker.IsAllowedUrl("https://github.com/outro/repo/releases"));
        Assert.False(UpdateChecker.IsAllowedUrl("http://github.com/opswesley/AfsBench/releases"));
    }
}
