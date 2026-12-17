using Avalonia;
using Avalonia.Media;

namespace AfsBench.App.Theme;

/// <summary>
/// Aplica uma skin (Theme/Skins.cs) na hora: troca os recursos "Skin.*" no nível do aplicativo, então toda tela que usa
/// DynamicResource se refaz sozinha. É independente do ambiente de cor e do modo claro/escuro. O modo leve continua sem
/// sombras em qualquer skin (<see cref="ApplyShadows"/>).
/// </summary>
public static class SkinManager
{
    /// <summary>A skin em uso agora.</summary>
    public static SkinSpec Current { get; private set; } = Skins.Padrao;

    /// <summary>Aplica a skin pelo id (desconhecido vira "Padrão"). Sem aplicativo aberto (testes), só guarda.</summary>
    public static void Apply(string? id)
    {
        var s = Skins.Get(id);
        Current = s;
        if (Application.Current is not { } app)
            return;
        var r = app.Resources;
        r["Skin.RadiusHero"] = new CornerRadius(s.Hero);
        r["Skin.RadiusCard"] = new CornerRadius(s.Card);
        r["Skin.RadiusCardM"] = new CornerRadius(s.CardM);
        r["Skin.RadiusBox"] = new CornerRadius(s.Box);
        r["Skin.RadiusControl"] = new CornerRadius(s.Control);
        r["Skin.RadiusControlS"] = new CornerRadius(s.ControlS);
        r["Skin.RadiusInner"] = new CornerRadius(s.Inner);
        r["Skin.CardBorderWidth"] = new Thickness(s.BorderWidth);
        r["Skin.PadCard"] = s.PadCard;
        r["Skin.PadCardM"] = s.PadCardM;
        r["Skin.PadCardS"] = s.PadCardS;
        r["Skin.PadBig"] = s.PadBig;
        r["Skin.TitleWeight"] = s.TitleWeight;
        RefreshColors(app);
        ApplyShadows(app);
    }

    /// <summary>Repinta o fundo e o contorno dos cartões com as cores do ambiente (o ThemeManager chama ao trocar de ambiente).</summary>
    public static void RefreshColors(Application app)
    {
        var s = Current;
        if (app.TryGetResource("Skin.CardBg", null, out var bg) && bg is SolidColorBrush bgBrush)
            bgBrush.Color = s.CardFilled && Color(app, "Afs.Card") is { } card ? card : Colors.Transparent;
        if (app.TryGetResource("Skin.CardBorder", null, out var bd) && bd is SolidColorBrush bdBrush)
            bdBrush.Color = s.BorderIsLine && Color(app, "Afs.Line") is { } line ? line : Colors.Transparent;
    }

    private static Color? Color(Application app, string key) =>
        app.TryGetResource(key, null, out var r) && r is SolidColorBrush b ? b.Color : null;

    /// <summary>
    /// Sombras da skin; no modo leve nenhuma sombra, em qualquer skin. Na "Padrão" fora do modo leve os recursos voltam
    /// aos de Theme/Sombras.axaml.
    /// </summary>
    public static void ApplyShadows(Application app)
    {
        var s = Current;
        var off = LightMode.IsOn;
        Set(app, "Afs.Sombra.Capa", s.ShadowCapa, off, s == Skins.Padrao);
        Set(app, "Afs.Sombra.Gaveta", s.ShadowGaveta, off, s == Skins.Padrao);
        Set(app, "Afs.Sombra.Dock", s.ShadowDock, off, s == Skins.Padrao);
        Set(app, "Afs.Sombra.Painel", s.ShadowPainel, off, s == Skins.Padrao);
        Set(app, "Skin.CardShadow", s.ShadowCard, off, false);
    }

    private static void Set(Application app, string key, string shadow, bool off, bool useDefault)
    {
        if (off)
            app.Resources[key] = default(BoxShadows);
        else if (useDefault)
            app.Resources.Remove(key);
        else
            app.Resources[key] = shadow == Skins.None ? default : BoxShadows.Parse(shadow);
    }
}
