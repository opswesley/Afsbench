using AfsBench.Core.Ai;

namespace AfsBench.Core.Tests.Ai;

public class AiLimiteTests
{
    private sealed class FixoHttp(int status, string body, AiRateInfo? rate = null) : IAiHttp
    {
        public Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default) =>
            Task.FromResult(new AiHttpReply(status, body, rate));
    }

    [Fact]
    public async Task Limite429_ComTempoNoCorpoDoGemini_DizQuantoEsperar()
    {
        var r = await new AiClient(new FixoHttp(429, """{"error":{"details":[{"@type":"type.googleapis.com/google.rpc.RetryInfo","retryDelay":"40s"}]}}"""))
            .AskAsync(AiProviders.Find("gemini"), "m", "k", "s", "u");
        Assert.Contains("em cerca de 40 segundos", r.Error);
    }

    [Fact]
    public async Task Limite429_ComRetryAfterDoCabecalho_VenceOCorpo_EEmMinutosQuandoLongo()
    {
        var r = await new AiClient(new FixoHttp(429, "{}", new AiRateInfo(RetryAfterSeconds: 600))).AskAsync(AiProviders.Find("groq"), "m", "k", "s", "u");
        Assert.Contains("em cerca de 10 minutos", r.Error);
        var semTempo = await new AiClient(new FixoHttp(429, "{}")).AskAsync(AiProviders.Find("groq"), "m", "k", "s", "u");
        Assert.Contains("Tente mais tarde", semTempo.Error);
    }

    [Theory]
    [InlineData("{\"retryDelay\":\"2.5s\"}", 3)]
    [InlineData("Please retry in 40.2s.", 41)]
    [InlineData("nada", null)]
    [InlineData(null, null)]
    public void LeOTempoDeEspera(string? corpo, int? esperado) => Assert.Equal(esperado, AiUsage.ParseRetrySeconds(corpo));

    [Fact]
    public void Contador_ContaPorDia_AvisaQuandoPoucoRestaEZeraNoDiaSeguinte()
    {
        var dia = new DateTime(2026, 12, 21, 10, 0, 0);
        var uso = new AiUsage(null, () => dia);
        Assert.Equal("", uso.Text("groq"));
        uso.Record("groq", new AiRateInfo(Remaining: 20, Limit: 30));
        Assert.Equal("Chamadas à IA hoje: 1 · restam 20 de 30", uso.Text("groq"));
        Assert.Null(uso.Warning("groq", "Groq"));
        uso.Record("groq", new AiRateInfo(Remaining: 2, Limit: 30));
        Assert.Contains("restam só 2", uso.Warning("groq", "Groq"));
        uso.Record("groq", new AiRateInfo(Remaining: 0, Limit: 30));
        Assert.Contains("acabou", uso.Warning("groq", "Groq"));
        dia = dia.AddDays(1);
        Assert.Equal("", uso.Text("groq"));
        Assert.Null(uso.Warning("groq", "Groq"));
    }

    [Fact]
    public void Gemini_SemInformarLimite_SoMostraAContagem_SemAviso()
    {
        var uso = new AiUsage();
        uso.Record("gemini", null);
        uso.Record("gemini", null);
        Assert.Equal("Chamadas à IA hoje: 2", uso.Text("gemini"));
        Assert.Null(uso.Warning("gemini", "Google Gemini"));
    }

    [Fact]
    public void ContadorSalvoEmArquivo_VoltaDepoisDeReabrir()
    {
        var arquivo = Path.Combine(Path.GetTempPath(), "afs-uso-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var dia = new DateTime(2026, 12, 21);
            new AiUsage(arquivo, () => dia).Record("groq", new AiRateInfo(Remaining: 9, Limit: 30));
            Assert.Equal("Chamadas à IA hoje: 1 · restam 9 de 30", new AiUsage(arquivo, () => dia).Text("groq"));
        }
        finally { File.Delete(arquivo); }
    }

    [Fact]
    public void Barrinha_UsaOLimiteDoProvedor_OuODaPessoa_EAvisaNosUltimos10Porcento()
    {
        var uso = new AiUsage();
        Assert.Null(uso.Fraction("gemini"));            // sem limite conhecido: só a contagem
        for (var i = 0; i < 9; i++) uso.Record("gemini", null);
        Assert.Equal(0.9, uso.Fraction("gemini", 10)!.Value, 3);   // limite que a pessoa escreveu
        Assert.Contains("Chegando no limite", uso.Warning("gemini", "Google Gemini", 10));
        uso.Record("gemini", null);
        Assert.Equal(1.0, uso.Fraction("gemini", 10)!.Value, 3);
        Assert.Contains("chegou ao limite", uso.Warning("gemini", "Google Gemini", 10));
        Assert.Null(uso.Warning("gemini", "Google Gemini", 100));

        uso.Record("groq", new AiRateInfo(Remaining: 15, Limit: 30));      // o provedor informa: vale o dele
        Assert.Equal(0.5, uso.Fraction("groq", 999)!.Value, 3);
    }

    [Fact]
    public void LimiteDiarioDaPessoa_FicaEntre0eOMaximo()
    {
        Assert.Equal(0, new AiSettings { DailyLimit = -5 }.Normalize().DailyLimit);
        Assert.Equal(AiSettings.MaxDailyLimit, new AiSettings { DailyLimit = int.MaxValue }.Normalize().DailyLimit);
    }
}
