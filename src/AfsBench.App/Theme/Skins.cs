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

    /// <summary>Opacidade (0 a 1) da película escura da janela na skin Vidro (0,55: o menor valor em que, com o texto levantado abaixo, o contraste passa nos 12 ambientes com um desktop claro de 210/255 atrás; desktop todo branco não dá com no máximo 0,60, ver VidroTests).</summary>
    public const double VidroJanelaAlpha = 0.55;
    /// <summary>Quanto a cor de fundo do ambiente escuro é escurecida para virar a película da janela (0,70 = 70% em direção ao preto).</summary>
    public const double VidroEscurecer = 0.70;
    /// <summary>Branco por cima da película nos cartões de vidro: topo e base do degradê (alpha 0 a 255).</summary>
    public const byte VidroCartaoTopo = 26, VidroCartaoBase = 10;
    /// <summary>Branco dos campos, pílulas e peças dentro dos cartões, e o contorno deles (alpha 0 a 255).</summary>
    public const byte VidroCampo = 15, VidroLinhaInterna = 26;
    /// <summary>Fio de luz de 1 px em volta dos cartões de vidro (alpha 0 a 255).</summary>
    public const byte VidroBordaCartao = 36;

    /// <summary>Brilho redondo atrás da peça nos cartões herói: no máximo 11% (alpha 28) da cor de destaque no centro, sumindo em 55% do raio. Nunca branco nem opaco, para não estourar o texto em tema nenhum.</summary>
    public const byte BrilhoCentroAlpha = 28;
    public const double BrilhoRaio = 0.55;

    /// <summary>O brilho do herói: só uma tinta fraca da cor da peça, transparente na borda (não mistura com a cor do cartão).</summary>
    public static IBrush BrilhoHeroi(Color destaque) => new Avalonia.Media.Immutable.ImmutableRadialGradientBrush(
        [new Avalonia.Media.Immutable.ImmutableGradientStop(0, Color.FromArgb(BrilhoCentroAlpha, destaque.R, destaque.G, destaque.B)),
         new Avalonia.Media.Immutable.ImmutableGradientStop(1, Color.FromArgb(0, destaque.R, destaque.G, destaque.B))],
        center: new RelativePoint(0.5, 0.36, RelativeUnit.Relative),
        radiusX: new RelativeScalar(BrilhoRaio, RelativeUnit.Relative), radiusY: new RelativeScalar(BrilhoRaio, RelativeUnit.Relative));

    /// <summary>Vidro claro: opacidade da película da janela (a cor de fundo clara do ambiente). Pedido era ~50%, mas com desktop preto atrás o texto fraco só passa de 3:1 nos cartões com 65% (limite de 70%).</summary>
    public const double VidroJanelaAlphaClaro = 0.65;
    /// <summary>Vidro claro: branco do cartão (topo e base do degradê), das peças e campos e fio preto de 1 px (cartão e peças), alpha 0 a 255.</summary>
    public const byte VidroCartaoTopoClaro = 153, VidroCartaoBaseClaro = 110, VidroCampoClaro = 97, VidroBordaCartaoClaro = 23, VidroLinhaInternaClaro = 15;
    /// <summary>Barra de título do Vidro: preto com 58% de opacidade (sempre escura, nos temas claro e escuro).</summary>
    public const byte VidroBarraAlpha = 148;

    /// <summary>Destaque do título sobre a barra escura do Vidro: clareado em passos até passar de 4,5:1 mesmo com um desktop branco atrás (a barra vira um cinza de ~107).</summary>
    public static Color AcentoNaBarra(Color destaque)
    {
        var pior = Misturar(Colors.White, Colors.Black, VidroBarraAlpha / 255.0);
        var c = destaque;
        for (var t = 0.0; t <= 1.0 && Contraste(c, pior) < 4.5; t += 0.05)
            c = Misturar(destaque, Colors.White, t);
        return c;
    }

    private static double LuzWcag(Color c)
    {
        static double L(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }

    private static double Contraste(Color a, Color b)
    {
        var (x, y) = (LuzWcag(a), LuzWcag(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    /// <summary>Texto no Vidro: a cor do ambiente puxada 75% para o branco (o fundo atrás pode ser claro).</summary>
    public static Color VidroTexto(Color texto) => Misturar(texto, Colors.White, 0.75);

    /// <summary>Texto fraco no Vidro: a cor do ambiente puxada 70% para o texto levantado, para passar de 3:1 em desktops claros.</summary>
    public static Color VidroFraco(Color fraco, Color texto) => Misturar(fraco, VidroTexto(texto), 0.7);

    public static Color Misturar(Color a, Color b, double t) => Color.FromRgb(
        (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));

    /// <summary>A película da janela: a cor de fundo do ambiente escuro puxada para o preto.</summary>
    public static Color VidroTinta(Color bg) => Color.FromRgb(
        (byte)Math.Round(bg.R * (1 - VidroEscurecer)), (byte)Math.Round(bg.G * (1 - VidroEscurecer)), (byte)Math.Round(bg.B * (1 - VidroEscurecer)));

    public static readonly SkinSpec Vidro = new("vidro", "Vidro",
        "Janela transparente com desfoque, nas versões clara e escura (a barra de cima é sempre escura). Precisa de Windows 11. Com o Modo leve ligado fica sem transparência.",
        26, 20, 20, 18, 14, 12, 10, 1, true, true,
        new(18, 16), new(16, 14), new(16, 12), new(26, 22),
        None, None, None, None, None,
        FontWeight.Bold, Glass: true);

    public static IReadOnlyList<SkinSpec> All { get; } = [Padrao, Reto, Macio, Contorno, Vidro];

    /// <summary>A skin do id; id desconhecido cai na "Padrão".</summary>
    public static SkinSpec Get(string? id) => All.FirstOrDefault(s => s.Id == id) ?? Padrao;
}
