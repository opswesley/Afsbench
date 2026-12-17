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

            // Modo claro escolhido: o Vidro continua escuro (a cor da janela vem da versão escura do ambiente).
            ThemeManager.Apply("papel", "claro", systemIsLight: false);
            Assert.Equal(Skins.VidroCartaoTopo, ((LinearGradientBrush)Rec("Skin.CardBg")).GradientStops[0].Color.A);
            Assert.Equal(Skins.VidroTinta(Ambientes.ParseHex(Ambientes.Get("papel", false).Bg)).R, Pincel("Skin.WindowBg").Color.R);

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
            Assert.False(ThemeManager.ForcaEscuro("papel")); // sem transparência o modo escolhido vale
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
    public Task ForcaEscuro_SoComOVidroAtivo_ENuncaNoPersonalizado() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        try
        {
            // Skin Padrão: nada muda.
            Assert.True(ThemeManager.IsLight("papel", "claro", false));
            Assert.True(ThemeManager.IsLight("papel", "sistema", true));
            VidroJanela.SimularSuporte(true);
            SkinManager.Apply("vidro");
            Assert.False(ThemeManager.IsLight("papel", "claro", false));
            Assert.False(ThemeManager.IsLight("papel", "sistema", true));
            Assert.Equal(Avalonia.Styling.ThemeVariant.Dark, Application.Current!.RequestedThemeVariant);
            // Personalizado claro continua claro; modo leve e sem suporte voltam ao modo escolhido.
            var antes = Ambientes.Custom;
            try
            {
                Ambientes.Custom = antes with { Light = true };
                Assert.True(ThemeManager.IsLight("personalizado", "escuro", false));
            }
            finally { Ambientes.Custom = antes; }
            LightMode.Apply(true);
            Assert.True(ThemeManager.IsLight("papel", "claro", false));
            LightMode.Apply(false);
            VidroJanela.SimularSuporte(false);
            Assert.True(ThemeManager.IsLight("papel", "claro", false));
            VidroJanela.SimularSuporte(true);
            // Voltar à skin Padrão repinta o tema escolhido na hora.
            ThemeManager.Apply("papel", "claro", systemIsLight: false);
            SkinManager.Apply("padrao");
            Assert.Equal(Avalonia.Styling.ThemeVariant.Light, Application.Current!.RequestedThemeVariant);
            Assert.Equal(Ambientes.ParseHex(Ambientes.Get("papel", true).Bg), Pincel("Afs.Bg").Color);
        }
        finally { Restaurar(); }
    }), TestContext.Current.CancellationToken);

    [Fact]
    public void AjustesMostraAvisoDoVidro_SoComVidroEAmbientePronto()
    {
        var vm = new AfsBench.App.ViewModels.SettingsPanelViewModel(new AfsBench.Core.Settings.AppSettings(), (_, _) => { }, _ => { }) { SkinPreview = _ => { } };
        Assert.False(vm.ShowVidroNote);
        vm.ChooseSkin("vidro");
        Assert.True(vm.ShowVidroNote);
        Assert.Equal("A skin Vidro usa sempre a versão escura.", vm.VidroNote);
        vm.Choose("personalizado");
        Assert.False(vm.ShowVidroNote);
        vm.Choose("papel");
        Assert.True(vm.ShowVidroNote);
        vm.ChooseSkin("macio");
        Assert.False(vm.ShowVidroNote);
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
