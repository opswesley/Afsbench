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

    /// <summary>Vidro com transparência valendo e fundo escuro (versão escura do tema).</summary>
    public static bool VidroEscuro(Color bg) => VidroAtivo && Luz(bg) <= 140;

    /// <summary>Vidro com transparência valendo e fundo claro (versão clara do tema).</summary>
    public static bool VidroClaro(Color bg) => VidroAtivo && Luz(bg) > 140;

    private static double Luz(Color c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;

    /// <summary>Repinta tudo que depende do claro/escuro: reaplica o tema (a skin ou a transparência mudou) ou, sem tema aplicado ainda, só as cores da skin.</summary>
    public static void Repintar(Application app)
    {
        if (!ThemeManager.Reapply())
            RefreshColors(app);
    }

    /// <summary>Repinta o fundo e o contorno dos cartões e o fundo da janela com as cores do ambiente (o ThemeManager chama ao trocar de ambiente).</summary>
    public static void RefreshColors(Application app)
    {
        var s = Current;
        var bgCor = Cor(app, "Afs.Bg");
        var escuro = bgCor is { } bc && VidroEscuro(bc);
        var vidro = s.Glass && VidroAtivo;
        if (app.TryGetResource("Skin.WindowBg", null, out var wb) && wb is SolidColorBrush wbBrush && bgCor is { } b0)
            wbBrush.Color = !VidroAtivo ? Opaco(b0) : escuro ? Com(Skins.VidroTinta(b0), Skins.VidroJanelaAlpha) : Com(b0, Skins.VidroJanelaAlphaClaro);
        if (vidro)
            app.Resources["Skin.CardBg"] = CartaoVidro(app.Resources["Skin.CardBg"] as LinearGradientBrush, escuro);
        else
        {
            var bgBrush = app.TryGetResource("Skin.CardBg", null, out var bg) && bg is SolidColorBrush sb ? sb : null;
            if (bgBrush is null)
                app.Resources["Skin.CardBg"] = bgBrush = new SolidColorBrush();
            if (s.Glass)
            {
                // Vidro sem transparência (modo leve ou sistema sem suporte): o cartão do ambiente, firme.
                var solido = Cor(app, "Afs.CardSolid") ?? Colors.Black;
                bgBrush.Color = Opaco(solido);
            }
            else
                bgBrush.Color = s.CardFilled && Cor(app, "Afs.Card") is { } card ? card : Colors.Transparent;
        }
        if (app.TryGetResource("Skin.CardBorder", null, out var bd) && bd is SolidColorBrush bdBrush)
        {
            if (vidro)
                bdBrush.Color = escuro ? Color.FromArgb(Skins.VidroBordaCartao, 255, 255, 255) : Color.FromArgb(Skins.VidroBordaCartaoClaro, 0, 0, 0);
            else
                bdBrush.Color = s.BorderIsLine && Cor(app, "Afs.Line") is { } line ? line : Colors.Transparent;
        }
        // Barra de título: só no Vidro ela é escura (nos dois temas), com texto claro; fora dele fica como a janela.
        if (app.TryGetResource("Skin.TitleBarBg", null, out var tb) && tb is SolidColorBrush tbBrush)
            tbBrush.Color = vidro ? Color.FromArgb(Skins.VidroBarraAlpha, 0, 0, 0) : Colors.Transparent;
        if (app.TryGetResource("Skin.TitleBarFg", null, out var tf) && tf is SolidColorBrush tfBrush)
            tfBrush.Color = vidro ? Colors.White : Cor(app, "Afs.Text") ?? Colors.White;
        if (app.TryGetResource("Skin.TitleBarAccent", null, out var ta) && ta is SolidColorBrush taBrush && Cor(app, "Afs.AccentA") is { } acento)
            taBrush.Color = vidro ? Skins.AcentoNaBarra(acento) : acento; // sobre a barra escura o destaque é clareado até ler bem
    }

    /// <summary>O cartão de vidro (escuro ou claro): branco com um brilho leve no topo (degradê vertical), sem sombra nem efeito.</summary>
    private static LinearGradientBrush CartaoVidro(LinearGradientBrush? atual, bool escuro)
    {
        var b = atual ?? new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = new GradientStops { new GradientStop(default, 0), new GradientStop(default, 1) },
        };
        b.GradientStops[0].Color = Color.FromArgb(escuro ? Skins.VidroCartaoTopo : Skins.VidroCartaoTopoClaro, 255, 255, 255);
        b.GradientStops[1].Color = Color.FromArgb(escuro ? Skins.VidroCartaoBase : Skins.VidroCartaoBaseClaro, 255, 255, 255);
        return b;
    }

    private static Color Com(Color c, double alpha) => Color.FromArgb((byte)Math.Round(alpha * 255), c.R, c.G, c.B);
    private static Color Opaco(Color c) => Color.FromRgb(c.R, c.G, c.B);

    /// <summary>Põe (ou tira) a transparência da janela principal e repinta as cores; chamado ao trocar de skin e ao ligar o modo leve.</summary>
    public static void RefreshWindows(Application app)
    {
        if (app.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            foreach (var w in desktop.Windows.OfType<Views.ShellView>()) // só a janela principal (o overlay e o aviso têm transparência própria)
                VidroJanela.Aplicar(w);
        Repintar(app);
    }

    /// <summary>Acerta os botões da janela principal (claros na barra escura do Vidro).</summary>
    public static void AjustarBotoes(Application app, bool temaClaro)
    {
        if (app.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            foreach (var w in desktop.Windows.OfType<Views.ShellView>())
                VidroJanela.AjustarBotoes(w, temaClaro);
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
