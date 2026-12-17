using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace AfsBench.App.Theme;

/// <summary>
/// Ambiente de cor e modo claro/escuro sem reabrir o programa: as telas usam as "tintas" (Afs.*) do dicionário de
/// cores, então basta trocar a cor de cada uma e tudo se pinta de novo na hora. Os controles do Avalonia (caixas,
/// botões) seguem a variante clara ou escura. O overlay do jogo tem cores próprias e não muda.
/// </summary>
public static class ThemeManager
{
    // Cores fixas: iguais em todos os ambientes e modos.
    private static readonly (string Key, string Hex)[] Fixed =
    [
        ("Afs.Ok", "#5FE0A2"), ("Afs.Warn", "#FFB347"), ("Afs.Bad", "#FF6B86"), ("Afs.Cpu", "#9B7BFF"),
        ("Afs.Ram", "#3FD6C6"), ("Afs.Gpu", "#FF9A52"), ("Afs.Disk", "#5C9DFF"), ("Afs.Game", "#FFD166"),
    ];

    /// <summary>Cores das etiquetas (fundo suave e texto) por situação, fixas em cada modo.</summary>
    public static IReadOnlyList<(string Key, string Hex)> TagColors(bool light) => light
        ?
        [
            ("Afs.OkSoft", "#E3F6EA"), ("Afs.WarnSoft", "#FFF1DD"), ("Afs.BadSoft", "#FDE4E8"),
            ("Afs.OkInk", "#15803D"), ("Afs.WarnInk", "#8A5300"), ("Afs.BadInk", "#C2262E"),
        ]
        :
        [
            ("Afs.OkSoft", "#0F2E22"), ("Afs.WarnSoft", "#2A2210"), ("Afs.BadSoft", "#3A1420"),
            ("Afs.OkInk", "#5FE0A2"), ("Afs.WarnInk", "#FFB347"), ("Afs.BadInk", "#FF6B86"),
        ];

    /// <summary>"claro" e "escuro" são fixos; "sistema" segue o Windows (systemIsLight).</summary>
    public static bool IsLight(string modo, bool systemIsLight) =>
        modo == "sistema" ? systemIsLight : modo == "claro";

    /// <summary>Claro ou escuro de verdade: o ambiente "personalizado" usa a base que o usuário escolheu, os outros seguem o modo.</summary>
    public static bool IsLight(string ambiente, string modo, bool systemIsLight) =>
        Ambientes.IsCustom(ambiente) ? Ambientes.Custom.Light : IsLight(modo, systemIsLight);

    private static (string Ambiente, string Modo, bool Sistema)? ultimo;

    /// <summary>Repete a última aplicação (a skin ou a transparência mudou e o claro/escuro pode ter mudado). Falso se nada foi aplicado ainda.</summary>
    public static bool Reapply()
    {
        if (ultimo is not { } u || Application.Current is null)
            return false;
        Apply(u.Ambiente, u.Modo, u.Sistema);
        return true;
    }

    /// <summary>Aplica o ambiente e o modo. Sem aplicativo aberto (testes), não faz nada.</summary>
    public static void Apply(string ambiente, string modo, bool systemIsLight)
    {
        if (Application.Current is not { } app)
            return;
        ultimo = (ambiente, modo, systemIsLight);
        var light = IsLight(ambiente, modo, systemIsLight);
        var p = Ambientes.Get(ambiente, light);

        var bg = Ambientes.ParseHex(p.Bg);
        var card = Ambientes.ParseHex(p.Card);
        var field = Ambientes.ParseHex(p.Field);
        var line = Ambientes.ParseHex(p.Line);
        var muted = Ambientes.ParseHex(p.Muted);
        var text = Ambientes.ParseHex(p.Text);
        var a = Ambientes.ParseHex(p.A);

        Set(app, "Afs.Bg", bg);
        Set(app, "Afs.Card", card);
        // Fundo das gavetas: o cartão sem transparência (no Vidro o cartão é quase todo transparente).
        Set(app, "Afs.CardSolid", Opaque(card, bg));
        Set(app, "Afs.Field", field);
        Set(app, "Afs.Line", line);
        Set(app, "Afs.Muted", muted);
        Set(app, "Afs.Text", text);
        Set(app, "Afs.AccentA", a);
        Set(app, "Afs.AccentB", Ambientes.ParseHex(p.B));
        Set(app, "Afs.AccentC", Ambientes.ParseHex(p.C));
        foreach (var (key, hex) in Fixed)
            Set(app, key, Color.Parse(hex));
        foreach (var (key, hex) in TagColors(light))
            Set(app, key, Color.Parse(hex));

        if (SkinManager.VidroEscuro(bg))
        {
            // Vidro escuro: peças e campos viram branco bem fraco (o vidro aparece por baixo); o cartão das gavetas continua opaco.
            Set(app, "Afs.Card", Color.FromArgb(Skins.VidroCampo, 255, 255, 255));
            Set(app, "Afs.Field", Color.FromArgb(Skins.VidroCampo, 255, 255, 255));
            Set(app, "Afs.Line", Color.FromArgb(Skins.VidroLinhaInterna, 255, 255, 255));
            Set(app, "Afs.Text", Skins.VidroTexto(text));
            Set(app, "Afs.Muted", Skins.VidroFraco(muted, text));
        }
        else if (SkinManager.VidroClaro(bg))
        {
            // Vidro claro: peças e campos viram branco fraco com fio preto fraco; o texto e os destaques do tema claro ficam como são.
            Set(app, "Afs.Card", Color.FromArgb(Skins.VidroCampoClaro, 255, 255, 255));
            Set(app, "Afs.Field", Color.FromArgb(Skins.VidroCampoClaro, 255, 255, 255));
            Set(app, "Afs.Line", Color.FromArgb(Skins.VidroLinhaInternaClaro, 0, 0, 0));
        }

        SkinManager.RefreshColors(app);

        app.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
        SkinManager.AjustarBotoes(app, light);
    }

    private static void Set(Application app, string key, Color color)
    {
        if (app.TryGetResource(key, null, out var r) && r is SolidColorBrush brush)
            brush.Color = color;
    }

    /// <summary>A cor "top" pintada sobre "under" (que é opaca): o resultado não tem transparência.</summary>
    public static Color Opaque(Color top, Color under)
    {
        var a = top.A / 255.0;
        return Color.FromRgb(
            (byte)Math.Round(top.R * a + under.R * (1 - a)),
            (byte)Math.Round(top.G * a + under.G * (1 - a)),
            (byte)Math.Round(top.B * a + under.B * (1 - a)));
    }
}
