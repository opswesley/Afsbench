using AfsBench.Core.Ai;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Xunit;

namespace AfsBench.Core.Tests.Ai;

/// <summary>A análise de partida e de benchmark pede mais raciocínio ao modelo (a resposta instantânea analisa menos) e leva a anotação do usuário.</summary>
public class AiAnalysisDepthTests
{
    private const string GeminiOk = """{"candidates":[{"content":{"parts":[{"text":"Análise."}]}}]}""";

    private sealed class SeqHttp(params AiHttpReply[] replies) : IAiHttp
    {
        public List<string> Jsons { get; } = [];

        public Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
        {
            Jsons.Add(json);
            return Task.FromResult(replies[Math.Min(Jsons.Count - 1, replies.Length - 1)]);
        }
    }

    private sealed class NoProt : IKeyProtector
    {
        public string Protect(string plain) => plain;
        public string? Unprotect(string stored) => stored;
    }

    private static GameSessionRecord Session(string name = "Americas", string exe = "larp") =>
        new("id", new GameInfo(exe, name, 1920, 1080, 60, 75), "RTX 5060", "5700X", DateTimeOffset.Now.AddHours(-1), DateTimeOffset.Now,
            new FpsSummary(20, 60, 90, 30, 20, TimeSpan.FromMinutes(30)), [], null);

    [Fact]
    public async Task Gemini3_ComAnalise_PedeRaciocinioMedio_ESemAnaliseNaoPede()
    {
        var provider = AiProviders.Find("gemini");
        var deep = new SeqHttp(new AiHttpReply(200, GeminiOk));
        await new AiClient(deep).AskAsync(provider, "gemini-3.5-flash-lite", "k", "s", "u", thinking: "medium");
        Assert.Contains("\"thinkingLevel\":\"medium\"", deep.Jsons[0]);

        var quick = new SeqHttp(new AiHttpReply(200, GeminiOk));
        await new AiClient(quick).AskAsync(provider, "gemini-3.5-flash-lite", "k", "s", "u");
        Assert.DoesNotContain("thinking", quick.Jsons[0]);

        var old = new SeqHttp(new AiHttpReply(200, GeminiOk));
        await new AiClient(old).AskAsync(provider, "gemini-2.5-flash", "k", "s", "u", thinking: "medium");
        Assert.DoesNotContain("thinking", old.Jsons[0]); // modelos que não são da família 3 nunca recebem o campo
    }

    [Fact]
    public async Task SeOModeloRecusarOCampoDeRaciocinio_RefazSemEleEResponde()
    {
        var http = new SeqHttp(new AiHttpReply(400, """{"error":{"message":"Unknown name thinkingLevel"}}"""), new AiHttpReply(200, GeminiOk));
        var r = await new AiClient(http).AskAsync(AiProviders.Find("gemini"), "gemini-3.9-x", "k", "s", "u", thinking: "medium");
        Assert.True(r.Ok);
        Assert.Equal(2, http.Jsons.Count);
        Assert.DoesNotContain("thinking", http.Jsons[1]);
    }

    [Fact]
    public async Task AnalisarPartida_UsaRaciocinioMedio_ComAAnotacaoNoPedido()
    {
        var http = new SeqHttp(new AiHttpReply(200, GeminiOk));
        var s = new AppSettings { Ai = new AiSettings(true, "gemini", "gemini-3.5-flash-lite", "k") };
        var svc = new AiService(new AiClient(http), () => s, new NoProt());
        await svc.AnalyzeAsync(Session(), "Americas", "NOTA-TESTE-X");
        Assert.Contains("thinkingLevel", http.Jsons[0]);
        Assert.Contains("NOTA-TESTE-X", http.Jsons[0]);
    }

    [Fact]
    public async Task IaDesligada_NaoEnviaNada()
    {
        var http = new SeqHttp(new AiHttpReply(200, GeminiOk));
        var s = new AppSettings { Ai = new AiSettings(false, "gemini", "gemini-3.5-flash-lite", "k") };
        var svc = new AiService(new AiClient(http), () => s, new NoProt());
        var r = await svc.AnalyzeAsync(Session(), "Americas");
        Assert.False(r.Ok);
        Assert.Empty(http.Jsons);
    }

    [Fact]
    public void ContextoDaPartida_LevaAAnotacao_ESoJuntaOsRequisitosDeGtaQuandoDiz()
    {
        var r = Session();
        var gta = GameAiContext.Build(r, [], null, null, "Port GTA VI - 2K DLSS Qualidade");
        Assert.Contains("ANOTAÇÃO DO USUÁRIO", gta);
        Assert.Contains("Port GTA VI - 2K DLSS Qualidade", gta);
        Assert.Contains("requisitos dos ports de GTA VI", gta);
        var normal = GameAiContext.Build(Session("Cyberpunk 2077", "cyberpunk"), [], null, null, "Ultra, RT desligado");
        Assert.Contains("Ultra, RT desligado", normal);
        Assert.DoesNotContain("requisitos dos ports de GTA VI", normal);
        Assert.DoesNotContain("ANOTAÇÃO DO USUÁRIO", GameAiContext.Build(Session("Cyberpunk 2077", "cyberpunk"), [], null, null, null));
    }

    [Fact]
    public void RegraDaIa_DizQueAAnotacaoDefineOJogo()
    {
        Assert.Contains("ANOTAÇÃO DO USUÁRIO", AiPersona.Analysis);
    }
}
