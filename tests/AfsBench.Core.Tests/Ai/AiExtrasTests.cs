using AfsBench.Core.Ai;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Ai;

/// <summary>Voz do AfsBench, ações seguras, avisos de benchmark e resumo sem dado pessoal.</summary>
public class AiExtrasTests
{
    [Fact]
    public void Acoes_SoDaListaFechada_SemRepetir_EComLimite()
    {
        var (text, acts) = AiActions.Extract("Veja a temperatura. [[acao:abrir_sensores]] [[acao:abrir_sensores]] [[acao:apagar_tudo]] [[acao:abrir_testes]] [[acao:abrir_overlay]] [[acao:abrir_hardware]] [[acao:abrir_jogos]] [[acao:abrir_resultados]] [[acao:abrir_benchmarks]]");
        Assert.Equal(AiActions.MaxPerAnswer, acts.Count);
        Assert.Equal(["abrir_sensores", "abrir_testes", "abrir_overlay", "abrir_hardware", "abrir_jogos", "abrir_resultados"], acts.Select(a => a.Id));
        Assert.DoesNotContain("[[", text);
        Assert.Equal("Veja a temperatura.", text);
    }

    [Fact]
    public void Acoes_TextoSemMarca_NaoMuda()
    {
        var (text, acts) = AiActions.Extract("Tudo certo.");
        Assert.Equal("Tudo certo.", text);
        Assert.Empty(acts);
    }

    [Fact]
    public void Voz_FalaComoOAfsBench_SemTravessao()
    {
        Assert.Contains("AfsBench", AiPersona.Voice);
        Assert.Contains("primeira pessoa", AiPersona.Voice);
        Assert.DoesNotContain("—", AiPersona.Chat + AiActions.Catalog);
        Assert.Contains("abrir_jogos", AiActions.Catalog);
    }

    private static BenchmarkResult R(string id, double? score, double? variation = 1, IReadOnlyList<double>? passes = null, double? cpuMax = 60,
        string outcome = "Concluido", string? reason = null, int day = 1) =>
        new(id, "cpu-single", "CPU", "cfg", new DateTimeOffset(2026, 12, day, 10, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, day, 10, 5, 0, TimeSpan.Zero),
            outcome, reason, passes ?? [1, 1, 1], score, variation, cpuMax, 50, null, "Ryzen", "RTX");

    [Fact]
    public void Avisos_Calor_Variacao_EParadaPorSeguranca()
    {
        Assert.Contains(BenchmarkHints.For(R("a", 100, cpuMax: 95)), h => h.Contains("95°C"));
        Assert.Contains(BenchmarkHints.For(R("a", 100, variation: 8)), h => h.Contains("variaram"));
        Assert.Contains(BenchmarkHints.For(R("a", 100, passes: [1])), h => h.Contains("menos de 3"));
        var stop = BenchmarkHints.For(R("a", null, outcome: nameof(TestOutcome.Abortado), reason: "CPU quente"));
        Assert.Contains(stop, h => h.Contains("por segurança") && h.Contains("CPU quente"));
    }

    [Fact]
    public void Avisos_NotaMuitoPiorQueAMelhor()
    {
        var best = R("b", 1000, day: 1);
        var now = R("c", 800, day: 2);
        Assert.Contains(BenchmarkHints.For(now, [best, now]), h => h.Contains("pior"));
        Assert.Empty(BenchmarkHints.For(R("c", 990, day: 2), [best]));
    }

    [Fact]
    public void VariacaoComVirgula() => Assert.Contains(BenchmarkHints.For(R("a", 100, variation: 8.4)), h => h.Contains("8,4%"));

    [Fact]
    public void ResultadoBom_SemAvisos() => Assert.Empty(BenchmarkHints.For(R("a", 100)));

    [Fact]
    public void PromptDeBenchmark_TemNumeros_SemCaminhos()
    {
        var p = BenchmarkHints.BuildPrompt(R("a", 123.4, cpuMax: 91), ["aviso x"], "CPU 1 núcleo");
        Assert.Contains("123,4", p.Replace('.', ','));
        Assert.Contains("91°C", p);
        Assert.Contains("aviso x", p);
    }

    [Fact]
    public async Task Chat_LevaContexto_HistoricoEPergunta_EAcoesNoCatalogo()
    {
        string? sent = null;
        var http = new CapturingHttp(j => sent = j);
        var s = new AfsBench.Core.Settings.AppSettings { Ai = new AiSettings(true, "ollama") };
        var svc = new AiService(new AiClient(http), () => s, new NoProt());
        var r = await svc.ChatAsync([(true, "oi"), (false, "olá")], "por que caiu?", "Processador: Ryzen");
        Assert.True(r.Ok);
        Assert.Contains("Ryzen", sent);
        Assert.Contains("por que caiu?", sent);
        Assert.Contains("abrir_sensores", sent);
    }

    private sealed class NoProt : IKeyProtector
    {
        public string Protect(string plain) => plain;
        public string? Unprotect(string stored) => stored;
    }

    private sealed class CapturingHttp(Action<string> cap) : IAiHttp
    {
        public Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
        {
            cap(json);
            return Task.FromResult(new AiHttpReply(200, """{"choices":[{"message":{"content":"ok"}}]}"""));
        }
    }
}

/// <summary>Mensagens de erro certas (o Gemini usa 400 para chave inválida).</summary>
public class AiErrorMessageTests
{
    private sealed class H(int status, string body) : IAiHttp
    {
        public Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default) =>
            Task.FromResult(new AiHttpReply(status, body));
    }

    [Fact]
    public async Task Gemini400_ChaveInvalida_DizQueAChaveNaoFoiAceita()
    {
        var r = await new AiClient(new H(400, """{"error":{"code":400,"message":"API key not valid. Please pass a valid API key.","details":[{"reason":"API_KEY_INVALID"}]}}"""))
            .AskAsync(AiProviders.Find("gemini"), "m", "k", "s", "u");
        Assert.Contains("chave", r.Error, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("nome do modelo", r.Error);
    }

    [Fact]
    public async Task Gemini400_PlanoGratisIndisponivel_AvisaAoUsuario()
    {
        var r = await new AiClient(new H(400, """{"error":{"status":"FAILED_PRECONDITION","message":"Gemini API free tier is not available in your country."}}"""))
            .AskAsync(AiProviders.Find("gemini"), "m", "k", "s", "u");
        Assert.Contains("país", r.Error);
    }

    [Fact]
    public void Ollama_ChamaLocal() => Assert.Contains("local", AiProviders.Find("ollama").Name);
}
