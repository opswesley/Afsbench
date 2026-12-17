using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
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
        ApplyShadows(app);
        RefreshWindows(app);
    }

    /// <summary>
    /// A transparência do Vidro vale agora: skin Vidro escolhida, modo leve desligado e o sistema aceitando transparência
    /// (<see cref="VidroJanela.Suportado"/>). Fora disso a skin fica opaca.
    /// </summary>
    public static bool VidroAtivo => Current.Glass && !LightMode.IsOn && VidroJanela.Suportado;

    /// <summary>Repinta o fundo e o contorno dos cartões e o fundo da janela com as cores do ambiente (o ThemeManager chama ao trocar de ambiente).</summary>
    public static void RefreshColors(Application app)
    {
        var s = Current;
        var bgCor = Cor(app, "Afs.Bg");
        if (app.TryGetResource("Skin.WindowBg", null, out var wb) && wb is SolidColorBrush wbBrush && bgCor is { } b0)
            wbBrush.Color = VidroAtivo ? Com(b0, Skins.VidroJanelaAlpha) : Opaco(b0);
        if (app.TryGetResource("Skin.CardBg", null, out var bg) && bg is SolidColorBrush bgBrush)
        {
            if (s.Glass)
            {
                // Vidro: o cartão sem transparência do ambiente, mais ralo por cima da janela; sem transparência fica firme.
                var solido = Cor(app, "Afs.CardSolid") ?? Colors.Black;
                bgBrush.Color = VidroAtivo ? Com(solido, Skins.VidroCartaoAlpha) : Opaco(solido);
            }
            else
                bgBrush.Color = s.CardFilled && Cor(app, "Afs.Card") is { } card ? card : Colors.Transparent;
        }
        if (app.TryGetResource("Skin.CardBorder", null, out var bd) && bd is SolidColorBrush bdBrush)
        {
            if (s.Glass && VidroAtivo)
            {
                // Fio de luz: branco fraco nos temas escuros, preto fraco nos claros.
                var claro = bgCor is { } c && (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 140;
                bdBrush.Color = claro ? Color.FromArgb(26, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255);
            }
            else
                bdBrush.Color = s.BorderIsLine && Cor(app, "Afs.Line") is { } line ? line : Colors.Transparent;
        }
    }

    private static Color Com(Color c, double alpha) => Color.FromArgb((byte)Math.Round(alpha * 255), c.R, c.G, c.B);
    private static Color Opaco(Color c) => Color.FromRgb(c.R, c.G, c.B);

    /// <summary>Põe (ou tira) a transparência da janela principal e repinta as cores; chamado ao trocar de skin e ao ligar o modo leve.</summary>
    public static void RefreshWindows(Application app)
    {
        if (app.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            foreach (var w in desktop.Windows.OfType<Views.ShellView>()) // só a janela principal (o overlay e o aviso têm transparência própria)
                VidroJanela.Aplicar(w);
        RefreshColors(app);
    }

    private static Color? Cor(Application app, string key) =>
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
