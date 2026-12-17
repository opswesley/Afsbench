using Avalonia;
using Avalonia.Media;

namespace AfsBench.App.Theme;

/// <summary>
/// Uma skin: a forma e o jeito do visual (cantos, linhas, sombras, folga dos cartões, peso dos títulos), separada da cor
/// (ambiente). Os raios seguem a escala usada nas telas: Hero (cartões grandes), Card, CardM, Box, Control, ControlS e Inner.
/// </summary>
public sealed record SkinSpec(string Id, string Name, string Description,
    double Hero, double Card, double CardM, double Box, double Control, double ControlS, double Inner,
    double BorderWidth, bool BorderIsLine, bool CardFilled,
    Thickness PadCard, Thickness PadCardM, Thickness PadCardS, Thickness PadBig,
    string ShadowCapa, string ShadowGaveta, string ShadowDock, string ShadowPainel, string ShadowCard,
    FontWeight TitleWeight, bool Glass = false);

/// <summary>As skins do AfsBench. A "Padrão" tem exatamente os valores de Theme/Skin.axaml (o visual de antes das skins).</summary>
public static class Skins
{
    /// <summary>Sombra nenhuma.</summary>
    public const string None = "none";

    public static readonly SkinSpec Padrao = new("padrao", "Padrão", "O visual de sempre: cantos redondos e sombras leves.",
        22, 18, 16, 14, 12, 10, 9, 0, false, true,
        new(18, 16), new(16, 14), new(16, 12), new(26, 22),
        "0 8 20 0 #66000000", "0 20 60 0 #99000000", "0 10 30 0 #88000000", "0 10 30 0 #66000000", None,
        FontWeight.Bold);

    public static readonly SkinSpec Reto = new("reto", "Reto", "Cantos quase retos, linhas finas, sem sombras e mais compacto.",
        4, 4, 3, 3, 3, 2, 2, 1, true, true,
        new(14, 11), new(12, 10), new(12, 9), new(20, 16),
        None, None, None, None, None,
        FontWeight.Bold);

    public static readonly SkinSpec Macio = new("macio", "Macio", "Cartões bem redondos, sombras grandes e suaves, mais respiro.",
        28, 26, 24, 22, 18, 14, 12, 3, false, true,
        new(18, 16), new(16, 14), new(16, 12), new(26, 22),
        "0 14 36 0 #55000000", "0 28 80 0 #99000000", "0 16 44 0 #66000000", "0 16 44 0 #55000000", "0 14 40 0 #40000000",
        FontWeight.Bold);

    public static readonly SkinSpec Contorno = new("contorno", "Contorno", "Cartões sem preenchimento, só um contorno de 2 px, e títulos em negrito forte.",
        12, 12, 10, 10, 8, 8, 6, 2, true, false,
        new(18, 16), new(16, 14), new(16, 12), new(26, 22),
        None, None, None, None, None,
        FontWeight.ExtraBold);

    /// <summary>Opacidade (0 a 1) da película de cor da janela na skin Vidro. 0,60 é o menor valor em que o texto passa no teste de contraste do pior caso (desktop todo branco ou todo preto) nos 13 ambientes; os cartões (0,80) é que seguram o texto fraco.</summary>
    public const double VidroJanelaAlpha = 0.60;
    /// <summary>Opacidade (0 a 1) dos cartões da skin Vidro, por cima da película da janela.</summary>
    public const double VidroCartaoAlpha = 0.80;

    public static readonly SkinSpec Vidro = new("vidro", "Vidro",
        "Janela transparente com um leve desfoque e cartões de vidro. Precisa de Windows 11. Com o Modo leve ligado fica sem transparência.",
        26, 20, 20, 18, 14, 12, 10, 1, true, true,
        new(18, 16), new(16, 14), new(16, 12), new(26, 22),
        None, None, None, None, None,
        FontWeight.Bold, Glass: true);

    public static IReadOnlyList<SkinSpec> All { get; } = [Padrao, Reto, Macio, Contorno, Vidro];

    /// <summary>A skin do id; id desconhecido cai na "Padrão".</summary>
    public static SkinSpec Get(string? id) => All.FirstOrDefault(s => s.Id == id) ?? Padrao;
}
