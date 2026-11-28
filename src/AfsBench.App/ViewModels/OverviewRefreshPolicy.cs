namespace AfsBench.App.ViewModels;

/// <summary>Quando o Início relê o que é pesado: só com a tela aberta, e o que quase não muda só de tempos em tempos.</summary>
public static class OverviewRefreshPolicy
{
    /// <summary>Intervalo das leituras que quase nunca mudam (plano de energia, HAGS, PawnIO).</summary>
    public static readonly TimeSpan RareEvery = TimeSpan.FromMinutes(5);

    /// <summary>Leituras de sensores entre duas releituras das partes paradas.</summary>
    public const int StaticEvery = 30;

    /// <summary>
    /// Conta uma leitura de sensores e diz se é hora de reler as partes paradas. Com a tela escondida não conta
    /// nem lê: ao reaparecer o Início refaz tudo na hora.
    /// </summary>
    public static bool StaticDue(bool shown, ref int tick)
    {
        if (!shown)
            return false;
        return tick++ % StaticEvery == 0;
    }

    /// <summary>As leituras raras já passaram do prazo (ou nunca foram feitas)?</summary>
    public static bool RareDue(DateTimeOffset? last, DateTimeOffset now) => last is not { } l || now - l >= RareEvery;
}
