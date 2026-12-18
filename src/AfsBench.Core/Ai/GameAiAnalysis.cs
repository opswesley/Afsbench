using System.Globalization;
using System.Text;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;

namespace AfsBench.Core.Ai;

/// <summary>Monta o texto que vai para a IA a partir de uma partida. Só números e nomes de peças: nada do usuário.</summary>
public static class GameAiAnalysis
{
    public const string System =
        "Você é o assistente de um programa de monitoramento de PC para jogos. Responda em português do Brasil, simples, " +
        "para quem não é técnico, em no máximo 7 linhas. Use SOMENTE os dados enviados e não invente números. " +
        "Diga o que provavelmente limitou o desempenho e dê 2 ou 3 sugestões práticas e seguras (configurações do jogo, " +
        "limpeza, temperatura). Se os dados forem insuficientes, diga isso. Não use travessão e não se apresente.";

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

    public Task<AiReply> AnalyzeAsync(GameSessionRecord r, string displayName, CancellationToken ct = default) =>
        AskAsync(GameAiAnalysis.System, GameAiAnalysis.BuildPrompt(r, displayName), ct);

    /// <summary>Botão "Testar conexão": uma pergunta curta e barata.</summary>
    public Task<AiReply> TestAsync(CancellationToken ct = default) =>
        AskAsync("Responda em português, em uma frase curta.", "Diga apenas: conexão funcionando.", ct);

    private Task<AiReply> AskAsync(string system, string user, CancellationToken ct)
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

        return client.AskAsync(provider, ai.EffectiveModel, key, system, user, ct);
    }
}
