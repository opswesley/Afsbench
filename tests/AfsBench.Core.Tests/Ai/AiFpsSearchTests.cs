using AfsBench.Core.Ai;
using AfsBench.Core.Settings;
using Xunit;

namespace AfsBench.Core.Tests.Ai;

/// <summary>Estimativa de FPS pela IA com pesquisa na internet: só Gemini, resposta lida com cuidado e sempre com aviso de que não é oficial.</summary>
public class AiFpsSearchTests
{
    private sealed class FakeHttp(int status, string? body) : IAiHttp
    {
        public string? Json;

        public Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
        {
            Json = json;
            return Task.FromResult(new AiHttpReply(status, body));
        }
    }

    private sealed class NoProt : IKeyProtector
    {
        public string Protect(string plain) => plain;
        public string? Unprotect(string stored) => stored;
    }

    private static string Reply(string text, bool withSources = true) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new
                {
                    content = new { parts = new[] { new { text } } },
                    groundingMetadata = withSources ? new { groundingChunks = new[] { new { web = new { uri = "https://exemplo.com/a", title = "Benchmark RTX 5060" } } } } : null,
                },
            },
        });

    [Fact]
    public async Task PedidoComPesquisa_LigaAFerramentaDoGoogle_ESemPesquisaNaoLiga()
    {
        var com = new FakeHttp(200, Reply("{}"));
        await new AiClient(com).AskAsync(AiProviders.Find("gemini"), "m", "k", "s", "u", searchWeb: true);
        var sem = new FakeHttp(200, Reply("oi", withSources: false));
        await new AiClient(sem).AskAsync(AiProviders.Find("gemini"), "m", "k", "s", "u");
        Assert.Contains("google_search", com.Json);
        Assert.DoesNotContain("google_search", sem.Json);
    }

    [Fact]
    public async Task OutrosProvedores_NaoPesquisamNaInternet_ENaoMandamNada()
    {
        var http = new FakeHttp(200, "{}");
        var r = await new AiClient(http).AskAsync(AiProviders.Find("groq"), "m", "k", "s", "u", searchWeb: true);
        Assert.False(r.Ok);
        Assert.Contains("Google Gemini", r.Error);
        Assert.Null(http.Json);
        Assert.False(AiClient.CanSearchWeb(AiProviders.Find("groq")));
        Assert.True(AiClient.CanSearchWeb(AiProviders.Find("gemini")));
    }

    [Fact]
    public async Task EstimativaValida_TrazNumeros_Fontes_EAvisoDeQueNaoEOficial()
    {
        var json = """Claro! {"avg": 92.4, "low1": 70, "confianca": "media", "motivo": "Testes da RTX 5060 em 1080p alto mostram cerca de 90 FPS."} """;
        var s = new AppSettings { Ai = new AiSettings(true, "gemini", "", "chave") };
        var svc = new AiService(new AiClient(new FakeHttp(200, Reply(json))), () => s, new NoProt());
        Assert.True(svc.CanSearchWeb);
        var (est, error) = await svc.EstimateFpsAsync("Black Myth Wukong", "Ryzen 7 5700X", "RTX 5060", 24, "1920x1080", "Alto", "Desligado");
        Assert.Null(error);
        Assert.Equal(92, est!.Avg);
        Assert.Equal(70, est.Low1);
        Assert.Equal("média", est.Confidence);
        Assert.Equal(["Benchmark RTX 5060"], est.Sources);
        var text = est.Describe("Black Myth Wukong");
        Assert.Contains("cerca de 92 FPS", text);
        Assert.Contains("Fontes consultadas: Benchmark RTX 5060", text);
        Assert.Contains("não é uma nota oficial", text);
    }

    [Fact]
    public void RespostaRuim_NaoViraNumero()
    {
        Assert.Null(AiFps.Parse("não achei", null));
        Assert.Null(AiFps.Parse("""{"avg": null, "motivo": "sem dados"}""", null));
        Assert.Null(AiFps.Parse("""{"avg": 99999}""", null));
        Assert.Null(AiFps.Parse("""{"avg": 2}""", null));
        Assert.Equal(0, AiFps.Parse("""{"avg": 60, "low1": 200}""", null)!.Low1); // 1% baixo maior que a média não faz sentido
    }

    [Fact]
    public async Task IaDesligadaOuOutroProvedor_NaoOferecePesquisa()
    {
        var off = new AppSettings { Ai = new AiSettings(false, "gemini", "", "k") };
        Assert.False(new AiService(new AiClient(new FakeHttp(200, "{}")), () => off, new NoProt()).CanSearchWeb);
        var groq = new AppSettings { Ai = new AiSettings(true, "groq", "", "k") };
        var svc = new AiService(new AiClient(new FakeHttp(200, "{}")), () => groq, new NoProt());
        Assert.False(svc.CanSearchWeb);
        var (est, error) = await svc.EstimateFpsAsync("X", null, null, null, "1920x1080", "Alto", "Desligado");
        Assert.Null(est);
        Assert.Contains("Gemini", error);
    }
}
