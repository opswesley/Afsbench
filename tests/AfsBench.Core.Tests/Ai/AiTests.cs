using AfsBench.Core.Ai;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using AfsBench.Core.Testing;
using System.Text.Json;

namespace AfsBench.Core.Tests.Ai;

/// <summary>Assistente de IA: pedido certo para cada provedor, erros em português, chave nunca em texto aberto e sem dado pessoal.</summary>
public class AiTests
{
    private sealed class FakeHttp(int status, string? body) : IAiHttp
    {
        public string? Url, Json;
        public IReadOnlyDictionary<string, string>? Headers;

        public Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
        {
            (Url, Json, Headers) = (url, json, headers);
            return Task.FromResult(new AiHttpReply(status, body));
        }
    }

    private sealed class FakeProtector : IKeyProtector
    {
        public string Protect(string plain) => "dpapi:" + new string(plain.Reverse().ToArray());
        public string? Unprotect(string stored) => stored.StartsWith("dpapi:") ? new string(stored[6..].Reverse().ToArray()) : null;
    }

    private const string GeminiOk = """{"candidates":[{"content":{"parts":[{"text":"Sua GPU "},{"text":"esquentou."}]}}]}""";
    private const string ChatOk = """{"choices":[{"message":{"content":"Tudo certo."}}]}""";

    [Fact]
    public async Task Gemini_ChaveVaiNoCabecalho_NaoNoEndereco()
    {
        var http = new FakeHttp(200, GeminiOk);
        var r = await new AiClient(http).AskAsync(AiProviders.Find("gemini"), "gemini-x", "SEGREDO", "sys", "oi");
        Assert.True(r.Ok);
        Assert.Equal("Sua GPU esquentou.", r.Text);
        Assert.DoesNotContain("SEGREDO", http.Url);
        Assert.Equal("SEGREDO", http.Headers!["x-goog-api-key"]);
        Assert.Contains(":generateContent", http.Url);
    }

    [Fact]
    public async Task OpenAiCompativel_UsaBearer()
    {
        var http = new FakeHttp(200, ChatOk);
        var r = await new AiClient(http).AskAsync(AiProviders.Find("groq"), "m", "K1", "sys", "oi");
        Assert.Equal("Tudo certo.", r.Text);
        Assert.Equal("Bearer K1", http.Headers!["Authorization"]);
        Assert.EndsWith("/chat/completions", http.Url);
    }

    [Fact]
    public async Task Ollama_SemChave_NaoPedeChave()
    {
        var http = new FakeHttp(200, ChatOk);
        var r = await new AiClient(http).AskAsync(AiProviders.Find("ollama"), "llama3.2", null, "s", "u");
        Assert.True(r.Ok);
        Assert.False(http.Headers!.ContainsKey("Authorization"));
    }

    [Fact]
    public async Task SemChave_NemChamaARede()
    {
        var http = new FakeHttp(200, ChatOk);
        var r = await new AiClient(http).AskAsync(AiProviders.Find("gemini"), "m", "  ", "s", "u");
        Assert.False(r.Ok);
        Assert.Null(http.Url);
    }

    [Theory]
    [InlineData(0, "internet")]
    [InlineData(401, "chave")]
    [InlineData(403, "chave")]
    [InlineData(404, "modelo")]
    [InlineData(429, "limite")]
    [InlineData(503, "problema")]
    public async Task Erros_ViramMensagemEmPortugues_SemAChave(int status, string palavra)
    {
        var r = await new AiClient(new FakeHttp(status, "{\"error\":\"SEGREDO\"}")).AskAsync(AiProviders.Find("gemini"), "m", "SEGREDO", "s", "u");
        Assert.False(r.Ok);
        Assert.Contains(palavra, r.Error, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SEGREDO", r.Error);
    }

    [Theory]
    [InlineData("não é json")]
    [InlineData("{}")]
    [InlineData("""{"candidates":[]}""")]
    public async Task RespostaEstranha_ViraErroSemQuebrar(string body)
    {
        var r = await new AiClient(new FakeHttp(200, body)).AskAsync(AiProviders.Find("gemini"), "m", "k", "s", "u");
        Assert.False(r.Ok);
        Assert.False(string.IsNullOrEmpty(r.Error));
    }

    [Fact]
    public void Config_VemDesligada_ENormalizaLixo()
    {
        Assert.False(new AppSettings().Ai.Enabled);
        var n = new AiSettings(true, "inexistente", "modelo\nruim", new string('x', 5000)).Normalize();
        Assert.Equal("gemini", n.ProviderId);
        Assert.Equal("", n.Model);
        Assert.Equal("", n.ProtectedKey);
        Assert.Equal(AiProviders.Find("gemini").DefaultModel, n.EffectiveModel);
    }

    [Fact]
    public void Config_IdaEVolta_NoJson()
    {
        var s = new AppSettings { Ai = new AiSettings(true, "groq", "m1", "dpapi:abc") };
        var back = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(s))!;
        Assert.Equal(new AiSettings(true, "groq", "m1", "dpapi:abc"), back.Ai);
    }

    private static GameSessionRecord Session() => new("id-secreto-123",
        new GameInfo("c:\\Users\\Fulano\\jogo", "Jogo X", 1920, 1080, 144, 240), "RTX 5060", "Ryzen 5 5600",
        DateTimeOffset.Now.AddMinutes(-42), DateTimeOffset.Now, new FpsSummary(40, 92.4, 140, 55, 30, TimeSpan.FromMinutes(40)),
        [new MetricRecord("GPU temp", 50, 78, 87)], ["A placa de vídeo está esquentando"]);

    [Fact]
    public void Prompt_TemOsNumeros_ENadaPessoal()
    {
        var p = GameAiAnalysis.BuildPrompt(Session(), "Jogo X");
        Assert.Contains("Jogo X", p);
        Assert.Contains("1920x1080", p);
        Assert.Contains("RTX 5060", p);
        Assert.Contains("médio 92", p);
        Assert.Contains("GPU temp", p);
        Assert.Contains("esquentando", p);
        Assert.DoesNotContain("Fulano", p);
        Assert.DoesNotContain("id-secreto", p);
        Assert.DoesNotContain("—", GameAiAnalysis.System);
    }

    private static AiService Service(AppSettings s, FakeHttp http) => new(new AiClient(http), () => s, new FakeProtector());

    [Fact]
    public async Task Servico_AbreAChaveProtegida_EManda()
    {
        var http = new FakeHttp(200, GeminiOk);
        var s = new AppSettings { Ai = new AiSettings(true, "gemini", "", new FakeProtector().Protect("MINHA-CHAVE")) };
        var r = await Service(s, http).AnalyzeAsync(Session(), "Jogo X");
        Assert.True(r.Ok);
        Assert.Equal("MINHA-CHAVE", http.Headers!["x-goog-api-key"]);
    }

    [Fact]
    public async Task Servico_ChaveIlegivel_PedeParaColarDeNovo()
    {
        var http = new FakeHttp(200, GeminiOk);
        var s = new AppSettings { Ai = new AiSettings(true, "gemini", "", "lixo") };
        var r = await Service(s, http).TestAsync();
        Assert.False(r.Ok);
        Assert.Contains("de novo", r.Error);
        Assert.Null(http.Url);
    }
}
