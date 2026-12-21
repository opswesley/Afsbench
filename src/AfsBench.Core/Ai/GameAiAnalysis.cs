using System.Globalization;
using System.Text;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;

namespace AfsBench.Core.Ai;

/// <summary>Monta o texto que vai para a IA a partir de uma partida. Só números e nomes de peças: nada do usuário.</summary>
public static class GameAiAnalysis
{
    public const string System = AiPersona.Analysis;

    /// <summary>Resumo da partida em texto. Fica fora o caminho do .exe, o id e qualquer dado pessoal.</summary>
    public static string BuildPrompt(GameSessionRecord r, string displayName)
    {
        var inv = CultureInfo.InvariantCulture;
        var d = r.EndedAt - r.StartedAt;
        var sb = new StringBuilder();
        sb.AppendLine("Analise esta partida de jogo no PC.");
        sb.AppendLine($"Jogo: {Clip(displayName, 80)}");
        sb.AppendLine($"Duração: {(int)d.TotalMinutes} min");
        if (r.Game.Width is { } w && r.Game.Height is { } h)
            sb.AppendLine($"Resolução: {w}x{h}");
        if (r.Game.RefreshHz is { } hz)
            sb.AppendLine($"Hz do jogo: {hz}" + (r.Game.MaxRefreshHz is { } mx && mx > hz ? $" (o monitor aceita até {mx})" : ""));
        if (!string.IsNullOrWhiteSpace(r.Cpu))
            sb.AppendLine($"Processador: {Clip(r.Cpu, 80)}");
        if (!string.IsNullOrWhiteSpace(r.Gpu))
            sb.AppendLine($"Placa de vídeo: {Clip(r.Gpu, 80)}");
        var f = r.Fps;
        sb.AppendLine(string.Create(inv, $"FPS: mínimo {f.Min:0}, médio {f.Average:0}, máximo {f.Max:0}, 1% baixo {f.OnePercentLow:0}, 0,1% baixo {f.PointOnePercentLow:0}"));
        foreach (var m in r.Metrics.Take(24))
            sb.AppendLine(string.Create(inv, $"{Clip(m.Metric, 40)}: mín {Num(m.Min)}, média {Num(m.Average)}, máx {Num(m.Max)}"));
        if (r.Bottlenecks is { Count: > 0 } b)
            sb.AppendLine("Gargalos que o programa apontou: " + string.Join("; ", b.Take(6).Select(x => Clip(x, 80))));
        else
            sb.AppendLine("O programa não apontou gargalo claro.");
        return sb.ToString();
    }

    private static string Num(double? v) => v is { } x && double.IsFinite(x) ? x.ToString("0.#", CultureInfo.InvariantCulture) : "-";

    private static string Clip(string s, int max) =>
        new string(s.Where(c => !char.IsControl(c)).ToArray()) is var t && t.Length > max ? t[..max] : t;
}

/// <summary>Liga as configurações, a chave protegida e o cliente. Tudo opcional: desligado, não faz nada.</summary>
public sealed class AiService(AiClient client, Func<AppSettings> load, IKeyProtector protector)
{
    public bool Enabled => load().Ai.Enabled;

    /// <summary>Contador de chamadas de hoje (o programa liga; sem ele nada é contado).</summary>
    public AiUsage? Usage { get; init; }

    private AiProvider CurrentProvider => load().Ai.Provider;

    /// <summary>"Chamadas à IA hoje: 37 · restam 12 de 30" (vazio se ainda não usou).</summary>
    public string UsageText() => Usage?.Text(CurrentProvider.Id) ?? "";

    /// <summary>Aviso de limite perto ou acabando, quando o provedor informa; null se está tudo certo.</summary>
    public string? UsageWarning() => Usage?.Warning(CurrentProvider.Id, CurrentProvider.Name.Replace(" (recomendado)", ""), load().Ai.DailyLimit);

    /// <summary>Quanto do limite do dia já foi usado, de 0 a 1 (null quando o limite não é conhecido).</summary>
    public double? UsageFraction() => Usage?.Fraction(CurrentProvider.Id, load().Ai.DailyLimit);

    /// <param name="extra">O que o programa já calculou e sabe do PC (diagnóstico por regra, peças, histórico do jogo), para a IA analisar com base nisso.</param>
    public Task<AiReply> AnalyzeAsync(GameSessionRecord r, string displayName, string? extra = null, CancellationToken ct = default) =>
        AskAsync(GameAiAnalysis.System, GameAiAnalysis.BuildPrompt(r, displayName) + (string.IsNullOrWhiteSpace(extra) ? "" : "\n" + extra), ct, deep: true);

    public Task<AiReply> AnalyzeBenchmarkAsync(AfsBench.Core.Benchmarks.BenchmarkResult r, IReadOnlyList<string> hints, string testName, string? extra = null, CancellationToken ct = default) =>
        AskAsync(AiPersona.Analysis, AfsBench.Core.Benchmarks.BenchmarkHints.BuildPrompt(r, hints, testName) + (string.IsNullOrWhiteSpace(extra) ? "" : "\n" + extra), ct, deep: true);

    /// <summary>Conversa: contexto do PC + últimas falas + a pergunta. Só texto; a resposta pode trazer [[acao:id]] (ver <see cref="AiActions"/>).</summary>
    /// <summary>Análise da memória RAM (o que o Modo RAM vai fechar, ou o que ocupa a RAM agora). Pede mais raciocínio ao modelo.</summary>
    public Task<AiReply> AdviseMemoryAsync(string prompt, CancellationToken ct = default) =>
        AskAsync(AiMemoryAdvice.System, prompt, ct, deep: true);

    public Task<AiReply> ChatAsync(IReadOnlyList<(bool FromUser, string Text)> history, string question, string context, CancellationToken ct = default, bool deep = false)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Dados do PC e do uso (use só isto):");
        sb.AppendLine(context);
        sb.AppendLine();
        sb.AppendLine("Conversa até agora:");
        foreach (var (fromUser, text) in history.TakeLast(6))
            sb.AppendLine((fromUser ? "Pessoa: " : "AfsBench: ") + (text.Length > 600 ? text[..600] : text));
        sb.AppendLine("Pessoa: " + (question.Length > 600 ? question[..600] : question));
        sb.AppendLine();
        sb.AppendLine(history.Count == 0
            ? "(Esta é a primeira resposta da conversa: pode cumprimentar em uma frase curta e já responder.)"
            : "(A conversa já começou: sem cumprimento e sem se reapresentar, vá direto ao ponto.)");
        return AskAsync(AiPersona.Chat + AiActions.Catalog + "\n\n" + AiKnowledge.For(question), sb.ToString(), ct, deep);
    }

    /// <summary>Botão "Testar conexão": uma pergunta curta e barata.</summary>
    public Task<AiReply> TestAsync(CancellationToken ct = default) =>
        SendToProvider("Responda em português, em uma frase curta.", "Diga apenas: conexão funcionando.", ct, false);

    /// <param name="deep">Análise de verdade (partida, benchmark): pede mais raciocínio ao modelo. Custa alguns segundos e um pouco mais da cota, e responde melhor do que a resposta quase instantânea.</param>
    public Task<AiReply> AskAsync(string system, string user, CancellationToken ct, bool deep = false) =>
        // Última barreira: com a IA desligada nos Ajustes nada sai do PC, mesmo que um botão antigo ainda esteja na tela.
        Enabled ? SendToProvider(system, user, ct, deep) : Task.FromResult(AiReply.Fail("A IA está desligada nos Ajustes."));

    private async Task<AiReply> SendToProvider(string system, string user, CancellationToken ct, bool deep)
    {
        var provider = load().Ai.Provider;
        var reply = await SendCore(system, user, ct, deep).ConfigureAwait(false);
        if (reply.Sent && provider.NeedsKey)
            Usage?.Record(provider.Id, reply.Rate);
        return reply;
    }

    private Task<AiReply> SendCore(string system, string user, CancellationToken ct, bool deep)
    {
        var ai = load().Ai;
        var provider = ai.Provider;
        string? key = null;
        if (provider.NeedsKey)
        {
            key = ai.ProtectedKey.Length == 0 ? null : protector.Unprotect(ai.ProtectedKey);
            if (string.IsNullOrWhiteSpace(key))
                return Task.FromResult(AiReply.Fail(ai.ProtectedKey.Length == 0
                    ? "Cole a chave do " + provider.Name + " nos Ajustes."
                    : "Não consegui abrir a chave salva. Cole a chave de novo nos Ajustes."));
        }

        return client.AskAsync(provider, ai.EffectiveModel, key, system, user, ct, deep ? "medium" : null);
    }
}
