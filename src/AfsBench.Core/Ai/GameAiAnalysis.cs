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

    /// <param name="extra">O que o programa já calculou e sabe do PC (diagnóstico por regra, peças, histórico do jogo), para a IA analisar com base nisso.</param>
    public Task<AiReply> AnalyzeAsync(GameSessionRecord r, string displayName, string? extra = null, CancellationToken ct = default) =>
        AskAsync(GameAiAnalysis.System, GameAiAnalysis.BuildPrompt(r, displayName) + (string.IsNullOrWhiteSpace(extra) ? "" : "\n" + extra), ct);

    public Task<AiReply> AnalyzeBenchmarkAsync(AfsBench.Core.Benchmarks.BenchmarkResult r, IReadOnlyList<string> hints, string testName, string? extra = null, CancellationToken ct = default) =>
        AskAsync(AiPersona.Analysis, AfsBench.Core.Benchmarks.BenchmarkHints.BuildPrompt(r, hints, testName) + (string.IsNullOrWhiteSpace(extra) ? "" : "\n" + extra), ct);

    /// <summary>Conversa: contexto do PC + últimas falas + a pergunta. Só texto; a resposta pode trazer [[acao:id]] (ver <see cref="AiActions"/>).</summary>
    public Task<AiReply> ChatAsync(IReadOnlyList<(bool FromUser, string Text)> history, string question, string context, CancellationToken ct = default)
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
        return AskAsync(AiPersona.Chat + AiActions.Catalog + "\n\n" + AiKnowledge.For(question), sb.ToString(), ct);
    }

    /// <summary>Botão "Testar conexão": uma pergunta curta e barata.</summary>
    public Task<AiReply> TestAsync(CancellationToken ct = default) =>
        AskAsync("Responda em português, em uma frase curta.", "Diga apenas: conexão funcionando.", ct);

    /// <summary>A IA está ligada e o provedor escolhido pesquisa na internet (só o Google Gemini).</summary>
    public bool CanSearchWeb => Enabled && AiClient.CanSearchWeb(load().Ai.Provider);

    /// <summary>Pergunta o FPS esperado de um jogo à IA, com pesquisa na internet. Devolve a estimativa ou a mensagem de erro (nunca os dois).</summary>
    public async Task<(AiFpsEstimate? Estimate, string? Error)> EstimateFpsAsync(string game, string? cpu, string? gpu, double? ramGb,
        string resolution, string preset, string upscaling, CancellationToken ct = default)
    {
        var reply = await AskAsync(AiFps.System, AiFps.Prompt(game, cpu, gpu, ramGb, resolution, preset, upscaling), ct, searchWeb: true);
        if (!reply.Ok)
            return (null, reply.Error);
        return AiFps.Parse(reply.Text, reply.Sources) is { } est
            ? (est, null)
            : (null, "A IA não achou dados suficientes na internet para estimar esse jogo. Tente outro nome ou confira a escrita.");
    }

    public Task<AiReply> AskAsync(string system, string user, CancellationToken ct, bool searchWeb = false)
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

        return client.AskAsync(provider, ai.EffectiveModel, key, system, user, ct, searchWeb);
    }
}
