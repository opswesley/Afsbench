using AfsBench.App.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Tests;

// A skin Vidro: janela transparente com desfoque, cartões translúcidos, queda para opaco no modo leve e contraste do texto.
[Collection("Headless")] // mexe no SkinManager, no LightMode e no VidroJanela (estáticos)
public sealed class VidroTests
{
    private static SolidColorBrush Pincel(string chave)
    {
        Assert.True(Application.Current!.TryGetResource(chave, null, out var v), chave);
        return (SolidColorBrush)v!;
    }

    private static object Rec(string chave)
    {
        Assert.True(Application.Current!.TryGetResource(chave, null, out var v), chave);
        return v!;
    }

    private static void Restaurar()
    {
        VidroJanela.SimularSuporte(true);
        LightMode.Apply(false);
        SkinManager.Apply("padrao");
        ThemeManager.Apply("noite", "escuro", systemIsLight: false);
    }

    [Fact]
    public Task Vidro_TrocaOsRecursos_CartaoTranslucido_CantosDoMacio() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        try
        {
            VidroJanela.SimularSuporte(true);
            SkinManager.Apply("vidro");
            Assert.Equal("vidro", SkinManager.Current.Id);
            Assert.True(SkinManager.VidroAtivo);
            Assert.Equal(new CornerRadius(20), Rec("Skin.RadiusCard"));
            Assert.Equal(new Thickness(1), Rec("Skin.CardBorderWidth"));
            Assert.Equal(default, (BoxShadows)Rec("Skin.CardShadow"));
            Assert.Equal((byte)Math.Round(Skins.VidroJanelaAlpha * 255), Pincel("Skin.WindowBg").Color.A);
            var fundoNoite = Ambientes.ParseHex(Ambientes.Get("noite", false).Bg);
            Assert.Equal(Skins.VidroTinta(fundoNoite).R, Pincel("Skin.WindowBg").Color.R); // película quase preta
            var cartao = (LinearGradientBrush)Rec("Skin.CardBg"); // cartão de vidro: branco fraco em degradê
            Assert.Equal(Skins.VidroCartaoTopo, cartao.GradientStops[0].Color.A);
            Assert.Equal(Skins.VidroCartaoBase, cartao.GradientStops[1].Color.A);
            Assert.Equal(Colors.White.R, cartao.GradientStops[0].Color.R);
            var borda = Pincel("Skin.CardBorder").Color;
            Assert.Equal(Skins.VidroBordaCartao, borda.A); // fio branco fraco
            Assert.Equal(Colors.White.R, borda.R);
            Assert.Equal(Skins.VidroCampo, Pincel("Afs.Field").Color.A); // peças e campos: branco fraco
            Assert.Equal(Skins.VidroTexto(Ambientes.ParseHex(Ambientes.Get("noite", false).Text)), Pincel("Afs.Text").Color);

            // Modo claro escolhido: o Vidro claro (película da cor clara do ambiente, cartão branco em degradê, fio preto fraco).
            ThemeManager.Apply("papel", "claro", systemIsLight: false);
            Assert.Equal(Avalonia.Styling.ThemeVariant.Light, Application.Current!.RequestedThemeVariant);
            var fundoPapel = Ambientes.ParseHex(Ambientes.Get("papel", true).Bg);
            Assert.Equal(fundoPapel.R, Pincel("Skin.WindowBg").Color.R);
            Assert.Equal((byte)Math.Round(Skins.VidroJanelaAlphaClaro * 255), Pincel("Skin.WindowBg").Color.A);
            var cartaoClaro = (LinearGradientBrush)Rec("Skin.CardBg");
            Assert.Equal(Skins.VidroCartaoTopoClaro, cartaoClaro.GradientStops[0].Color.A);
            Assert.Equal(Skins.VidroCartaoBaseClaro, cartaoClaro.GradientStops[1].Color.A);
            Assert.Equal(Colors.White.R, cartaoClaro.GradientStops[0].Color.R);
            Assert.Equal((Skins.VidroBordaCartaoClaro, (byte)0), (Pincel("Skin.CardBorder").Color.A, Pincel("Skin.CardBorder").Color.R)); // fio preto fraco
            Assert.Equal(Skins.VidroCampoClaro, Pincel("Afs.Field").Color.A);
            Assert.Equal(Ambientes.ParseHex(Ambientes.Get("papel", true).Text), Pincel("Afs.Text").Color); // texto escuro do tema claro, intocado

            // Outra skin: janela e cartões opacos de novo, e o modo claro escolhido volta a valer.
            SkinManager.Apply("macio");
            Assert.Equal(Ambientes.ParseHex(Ambientes.Get("papel", true).Bg).R, Pincel("Skin.WindowBg").Color.R);
            Assert.Equal(255, Pincel("Skin.WindowBg").Color.A);
            Assert.Equal(255, Pincel("Skin.CardBg").Color.A);
        }
        finally { Restaurar(); }
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task ModoLeve_VidroFicaOpaco_ESemTransparenciaNaJanela() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        try
        {
            VidroJanela.SimularSuporte(true);
            SkinManager.Apply("vidro");
            LightMode.Apply(true);
            Assert.False(SkinManager.VidroAtivo);
            Assert.Equal(255, Pincel("Skin.WindowBg").Color.A);
            Assert.Equal(255, Pincel("Skin.CardBg").Color.A);
            // O contorno vira a linha do ambiente, não o fio de luz.
            Assert.Equal(Ambientes.ParseHex(Ambientes.Get("noite", false).Line), Pincel("Skin.CardBorder").Color);
            Assert.True(ThemeManager.IsLight("papel", "claro", false));
            var w = new Window();
            VidroJanela.Aplicar(w);
            Assert.Equal([WindowTransparencyLevel.None], w.TransparencyLevelHint);
            LightMode.Apply(false);
            Assert.True(SkinManager.VidroAtivo);
            Assert.Equal((byte)Math.Round(Skins.VidroJanelaAlpha * 255), Pincel("Skin.WindowBg").Color.A);
        }
        finally { Restaurar(); }
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Janela_PedeAcrilicoDepoisDesfoqueDepoisTransparente_SoComAVidro() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        try
        {
            var w = new Window { Width = 400, Height = 300 };
            VidroJanela.Aplicar(w);
            Assert.Equal([WindowTransparencyLevel.None], w.TransparencyLevelHint); // skin Padrão

            VidroJanela.SimularSuporte(true);
            SkinManager.Apply("vidro");
            VidroJanela.Aplicar(w);
            Assert.Equal([WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent, WindowTransparencyLevel.None],
                w.TransparencyLevelHint);

            // Sistema sem transparência: o fundo volta a ser opaco e o programa continua legível.
            VidroJanela.SimularSuporte(false);
            Assert.False(SkinManager.VidroAtivo);
            Assert.Equal(255, Pincel("Skin.WindowBg").Color.A);
            VidroJanela.SimularSuporte(true);
            Assert.True(SkinManager.VidroAtivo);
            Assert.Equal((byte)Math.Round(Skins.VidroJanelaAlpha * 255), Pincel("Skin.WindowBg").Color.A);

            // Outra skin: volta ao normal.
            SkinManager.Apply("reto");
            VidroJanela.Aplicar(w);
            Assert.Equal([WindowTransparencyLevel.None], w.TransparencyLevelHint);
        }
        finally { Restaurar(); }
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task VidroRespeitaOModoEscolhido_ClaroEscuroESistema() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        try
        {
            VidroJanela.SimularSuporte(true);
            SkinManager.Apply("vidro");
            Assert.True(ThemeManager.IsLight("papel", "claro", false));
            Assert.False(ThemeManager.IsLight("papel", "escuro", true));
            Assert.True(ThemeManager.IsLight("papel", "sistema", true));
            ThemeManager.Apply("papel", "sistema", systemIsLight: true);
            Assert.Equal(Avalonia.Styling.ThemeVariant.Light, Application.Current!.RequestedThemeVariant);
            ThemeManager.Apply("papel", "escuro", systemIsLight: true);
            Assert.Equal(Avalonia.Styling.ThemeVariant.Dark, Application.Current!.RequestedThemeVariant);
            // Trocar de skin repinta o mesmo tema: o Vidro claro vira cartão opaco comum e volta.
            ThemeManager.Apply("papel", "claro", systemIsLight: false);
            SkinManager.Apply("padrao");
            Assert.Equal(Avalonia.Styling.ThemeVariant.Light, Application.Current!.RequestedThemeVariant);
            Assert.Equal(Ambientes.ParseHex(Ambientes.Get("papel", true).Bg), Pincel("Afs.Bg").Color);
            Assert.Equal(Ambientes.ParseHex(Ambientes.Get("papel", true).Field), Pincel("Afs.Field").Color); // sem sobra do vidro
        }
        finally { Restaurar(); }
    }), TestContext.Current.CancellationToken);

    [Fact]
    public void Ajustes_SemAvisoDeVersaoEscura_EDescricaoDaSkinNova()
    {
        var vm = new AfsBench.App.ViewModels.SettingsPanelViewModel(new AfsBench.Core.Settings.AppSettings(), (_, _) => { }, _ => { }) { SkinPreview = _ => { } };
        Assert.Null(typeof(AfsBench.App.ViewModels.SettingsPanelViewModel).GetProperty("VidroNote"));
        Assert.Null(typeof(AfsBench.App.ViewModels.SettingsPanelViewModel).GetProperty("ShowVidroNote"));
        vm.ChooseSkin("vidro");
        Assert.Equal("Janela transparente com desfoque, nas versões clara e escura (a barra de cima é sempre escura). Precisa de Windows 11. Com o Modo leve ligado fica sem transparência.", Skins.Vidro.Description);
    }

    // A barra de título escura é só do Vidro (nos dois temas); as outras skins e o modo leve ficam com a barra normal.
    [Fact]
    public Task BarraDeTitulo_EscuraSoNoVidro_NosDoisTemas() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        try
        {
            VidroJanela.SimularSuporte(true);
            foreach (var (amb, modo) in new[] { ("noite", "escuro"), ("papel", "claro") })
            {
                SkinManager.Apply("padrao");
                ThemeManager.Apply(amb, modo, systemIsLight: false);
                Assert.Equal(Colors.Transparent, Pincel("Skin.TitleBarBg").Color);
                Assert.Equal(Pincel("Afs.Text").Color, Pincel("Skin.TitleBarFg").Color);
                SkinManager.Apply("vidro");
                var fundo = Pincel("Skin.TitleBarBg").Color;
                Assert.Equal((Skins.VidroBarraAlpha, (byte)0, (byte)0, (byte)0), (fundo.A, fundo.R, fundo.G, fundo.B));
                Assert.Equal(Colors.White, Pincel("Skin.TitleBarFg").Color);
                Assert.True(Contraste(Pincel("Skin.TitleBarAccent").Color, Sobre(Colors.Black, Skins.VidroBarraAlpha / 255.0, Colors.White)) >= 3.0, $"{amb}: destaque do título sobre a barra num desktop branco");
                LightMode.Apply(true);
                Assert.Equal(Colors.Transparent, Pincel("Skin.TitleBarBg").Color);
                LightMode.Apply(false);
            }
            SkinManager.Apply("macio");
            Assert.Equal(Colors.Transparent, Pincel("Skin.TitleBarBg").Color);
        }
        finally { Restaurar(); }
    }), TestContext.Current.CancellationToken);

    // O brilho redondo atrás das peças (Benchmarks e Placa de vídeo): só uma tinta fraca da cor de destaque, nunca branco.
    [Fact]
    public void BrilhoDoHeroi_TemCentroFracoEBordaTransparente_EmQualquerCor()
    {
        Assert.InRange(Skins.BrilhoCentroAlpha, 1, 31); // no máximo ~12%
        foreach (var cor in new[] { "#9B7BFF", "#3FD6C6", "#FF9A52", "#5C9DFF", "#FFFFFF", "#000000" })
        {
            var b = (Avalonia.Media.Immutable.ImmutableRadialGradientBrush)Skins.BrilhoHeroi(Color.Parse(cor));
            Assert.All(b.GradientStops, g => Assert.True(g.Color.A <= Skins.BrilhoCentroAlpha));
            Assert.Equal(0, b.GradientStops[^1].Color.A);
            Assert.True(b.RadiusX.Scalar <= 0.6);
        }
        // A GpuView desenha o dela em XAML: o primeiro degrau não passa do mesmo limite.
        var raiz = AppContext.BaseDirectory;
        while (raiz is not null && !File.Exists(Path.Combine(raiz, "AfsBench.sln")))
            raiz = Path.GetDirectoryName(raiz);
        Assert.NotNull(raiz);
        var xaml = File.ReadAllText(Path.Combine(raiz!, "src", "AfsBench.App", "Views", "GpuView.axaml"));
        var m = System.Text.RegularExpressions.Regex.Match(xaml, "<GradientStop Color=\"#([0-9A-Fa-f]{2})[0-9A-Fa-f]{6}\" Offset=\"0\" />");
        Assert.True(m.Success);
        Assert.True(Convert.ToInt32(m.Groups[1].Value, 16) <= Skins.BrilhoCentroAlpha);
    }

    // Pior caso: compõe a película escura da janela sobre um desktop (cor média do que o desfoque pega), depois o cartão
    // (o branco mais forte do degradê) e a peça interna por cima, e mede o contraste (WCAG) nos 12 ambientes prontos
    // (versão escura, a única que o Vidro usa). Exigido: desktop preto e desktop claro (210/255, um papel de parede bem
    // claro): texto >= 4,5 e fraco >= 3,0 nos cartões, texto >= 3,0 direto na janela e nas peças. Desktop todo branco não
    // fecha com no máximo 60% de película (mede-se só o piso: texto >= 3,0 no cartão).
    [Fact]
    public void Contraste_NoPiorCaso_PassaEmTodosOsAmbientesProntos()
    {
        Assert.Equal(13, Ambientes.All.Count);
        var falhas = new List<string>();
        var branco = Colors.White;
        foreach (var (id, _) in Ambientes.All.Where(a => !Ambientes.IsCustom(a.Id)))
        {
            var p = Ambientes.Get(id, false);
            var tinta = Skins.VidroTinta(Ambientes.ParseHex(p.Bg));
            var textoOrig = Ambientes.ParseHex(p.Text);
            var texto = Skins.VidroTexto(textoOrig);
            var fraco = Skins.VidroFraco(Ambientes.ParseHex(p.Muted), textoOrig);
            foreach (var (nome, atras) in new[] { ("preto", Colors.Black), ("claro", Color.FromRgb(210, 210, 210)), ("branco", Colors.White) })
            {
                var janela = Sobre(tinta, Skins.VidroJanelaAlpha, atras);
                var cartao = Sobre(branco, Skins.VidroCartaoTopo / 255.0, janela);
                var peca = Sobre(branco, Skins.VidroCampo / 255.0, cartao);
                void Medir(string onde, Color fundo, double minTexto, double? minFraco)
                {
                    var t = Contraste(texto, fundo);
                    if (t < minTexto) falhas.Add($"{id} texto sobre {onde} com desktop {nome}: {t:0.0}");
                    if (minFraco is { } mf && Contraste(fraco, fundo) < mf) falhas.Add($"{id} texto fraco sobre {onde} com desktop {nome}: {Contraste(fraco, fundo):0.0}");
                }
                if (nome == "branco") { Medir("cartão", cartao, 3.0, null); continue; }
                Medir("janela", janela, 3.0, null);
                Medir("cartão", cartao, 4.5, 3.0);
                Medir("peça", peca, 3.0, 3.0);
            }
        }
        Assert.InRange(Skins.VidroJanelaAlpha, 0.38, 0.60);
        Assert.True(falhas.Count == 0, string.Join("\n", falhas));
    }

    // Vidro claro: película da cor clara do ambiente, cartão branco (o mais forte do degradê) e peça por cima; texto e texto
    // fraco do tema claro (escuros). Mesmas metas e desktops do escuro (preto, claro 210, branco).
    [Fact]
    public void Contraste_VidroClaro_PassaEmTodosOsAmbientesProntos_ComDesktopPretoClaroEBranco()
    {
        var falhas = new List<string>();
        foreach (var (id, _) in Ambientes.All.Where(a => !Ambientes.IsCustom(a.Id)))
        {
            var p = Ambientes.Get(id, true);
            var tinta = Ambientes.ParseHex(p.Bg);
            var texto = Ambientes.ParseHex(p.Text);
            var fraco = Ambientes.ParseHex(p.Muted);
            foreach (var (nome, atras) in new[] { ("preto", Colors.Black), ("claro", Color.FromRgb(210, 210, 210)), ("branco", Colors.White) })
            {
                var janela = Sobre(tinta, Skins.VidroJanelaAlphaClaro, atras);
                var cartao = Sobre(Colors.White, Skins.VidroCartaoTopoClaro / 255.0, janela);
                var cartaoBase = Sobre(Colors.White, Skins.VidroCartaoBaseClaro / 255.0, janela);
                var peca = Sobre(Colors.White, Skins.VidroCampoClaro / 255.0, cartaoBase);
                void Medir(string onde, Color fundo, double minTexto, double? minFraco)
                {
                    var t = Contraste(texto, fundo);
                    if (t < minTexto) falhas.Add($"{id} texto sobre {onde} com desktop {nome}: {t:0.0}");
                    if (minFraco is { } mf && Contraste(fraco, fundo) < mf) falhas.Add($"{id} texto fraco sobre {onde} com desktop {nome}: {Contraste(fraco, fundo):0.0}");
                }
                Medir("janela", janela, 3.0, null);
                Medir("cartão (topo)", cartao, 4.5, 3.0);
                Medir("cartão (base)", cartaoBase, 4.5, 3.0);
                Medir("peça", peca, 4.5, 3.0);
            }
        }
        Assert.InRange(Skins.VidroJanelaAlphaClaro, 0.45, 0.70);
        Assert.True(falhas.Count == 0, string.Join("\n", falhas));
    }

    private static Color Sobre(Color topo, double alpha, Color embaixo) => Color.FromRgb(
        (byte)Math.Round(topo.R * alpha + embaixo.R * (1 - alpha)),
        (byte)Math.Round(topo.G * alpha + embaixo.G * (1 - alpha)),
        (byte)Math.Round(topo.B * alpha + embaixo.B * (1 - alpha)));

    private static double Luz(Color c)
    {
        static double L(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }

    private static double Contraste(Color a, Color b)
    {
        var (x, y) = (Luz(a), Luz(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }
}
