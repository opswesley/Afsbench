using System.Globalization;

namespace AfsBench.Core.Network;

/// <summary>As partes do veredito: se aguenta, o título curto, a frase principal e a observação sobre a internet cheia.</summary>
public sealed record VerdictParts(bool Ok, string Title, string Headline, string? Note)
{
    /// <summary>Frase principal e observação juntas.</summary>
    public string Detail => Note is null ? Headline : Headline + " " + Note;
}

/// <summary>
/// Diz em uma frase se a conexão aguenta jogar e fazer live ao mesmo tempo.
/// Aguenta: ping até 40 ms, nenhuma perda de pacotes e upload de 8 Mb/s ou mais (a live em 1080p usa 6 a 8).
/// </summary>
public static class NetworkVerdict
{
    public const double MaxPingMs = 40;
    public const double MinUploadMbps = 8;
    /// <summary>Acima disso o ping com a internet cheia entra no detalhe.</summary>
    public const double BufferbloatMs = 30;

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static (bool Ok, string Title, string Detail) From(ConnectionResult r)
    {
        var p = Parts(r);
        return (p.Ok, p.Title, p.Detail);
    }

    public static VerdictParts Parts(ConnectionResult r)
    {
        var note = r.BufferbloatMs is > BufferbloatMs and var extra
            ? $"O único ponto: o ping sobe {extra.ToString("0", PtBr)} ms quando alguém baixa algo pesado na mesma rede."
            : null;

        if (r.PingMs is null)
            return new(false, "Sem resposta da internet",
                "Nenhum servidor da internet respondeu ao teste. Confira a conexão e teste de novo.", note);

        var problems = new List<(string Title, string Text)>();
        if (r.UploadMbps is { } up && up < MinUploadMbps)
            problems.Add(("A live pode travar: o upload é baixo",
                $"O upload é de {up.ToString("0.#", PtBr)} Mb/s e a live em 1080p usa 6 a 8. Em live, prefira 720p ou um bitrate menor."));
        else if (r.UploadMbps is null)
            problems.Add(("Não deu para medir o upload",
                "O teste não conseguiu medir o envio, que é o que a live usa. Teste de novo."));
        if (r.LossPct > 0)
            problems.Add(("A conexão perde pacotes",
                $"{r.LossPct.ToString("0.#", PtBr)}% dos pacotes se perderam: isso causa engasgos no jogo e na live."));
        if (r.PingMs > MaxPingMs)
            problems.Add(("O ping está alto para jogar",
                $"O ping é de {r.PingMs.Value.ToString("0", PtBr)} ms, acima dos 40 ms que um jogo online pede."));

        if (problems.Count == 0)
            return new(true, "Aguenta jogo e live juntos", "Ping baixo e estável, sem perda, e upload de sobra para a live.", note);
        return new(false, problems[0].Title, string.Join(" ", problems.Select(x => x.Text)), note);
    }
}
