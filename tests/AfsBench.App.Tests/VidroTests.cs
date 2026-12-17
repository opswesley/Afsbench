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
            Assert.Equal((byte)Math.Round(Skins.VidroCartaoAlpha * 255), Pincel("Skin.CardBg").Color.A);
            var borda = Pincel("Skin.CardBorder").Color;
            Assert.Equal(46, borda.A); // fio branco fraco no tema escuro
            Assert.Equal(Colors.White.R, borda.R);

            // Tema claro: fio preto fraco; a cor da janela segue o ambiente.
            ThemeManager.Apply("papel", "claro", systemIsLight: false);
            Assert.Equal(26, Pincel("Skin.CardBorder").Color.A);
            Assert.Equal(0, Pincel("Skin.CardBorder").Color.R);
            Assert.Equal(Ambientes.ParseHex(Ambientes.Get("papel", true).Bg).R, Pincel("Skin.WindowBg").Color.R);

            // Outra skin: janela e cartões opacos de novo.
            SkinManager.Apply("macio");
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

    // Pior caso: o desktop atrás é todo branco ou todo preto (o desfoque pega a cor média do que está atrás). Compõe a
    // película da janela e depois o cartão por cima e mede o contraste do texto e do texto fraco (WCAG).
    [Fact]
    public void Contraste_NoPiorCaso_PassaEmTodosOsAmbientes_ClaroEEscuro()
    {
        Assert.Equal(13, Ambientes.All.Count);
        var falhas = new List<string>();
        foreach (var (id, _) in Ambientes.All)
            foreach (var claro in new[] { false, true })
            {
                var p = Ambientes.Get(id, claro);
                var bg = Ambientes.ParseHex(p.Bg);
                var solido = ThemeManager.Opaque(Ambientes.ParseHex(p.Card), bg);
                var texto = Ambientes.ParseHex(p.Text);
                var fraco = Ambientes.ParseHex(p.Muted);
                foreach (var atras in new[] { Colors.White, Colors.Black })
                {
                    var janela = Sobre(bg, Skins.VidroJanelaAlpha, atras);
                    var cartao = Sobre(solido, Skins.VidroCartaoAlpha, janela);
                    foreach (var (nome, fundo) in new[] { ("janela", janela), ("cartão", cartao) })
                    {
                        var t = Contraste(texto, fundo);
                        var m = Contraste(fraco, fundo);
                        // Quase todo texto fica sobre cartão (4,5 e 3,0). Direto na janela só ficam títulos grandes: 3,0 para o texto e o texto fraco não entra.
                        var direto = nome == "janela";
                        if (t < (direto ? 3.0 : 4.5)) falhas.Add($"{id}/{(claro ? "claro" : "escuro")} texto sobre {nome} com desktop {atras}: {t:0.0}");
                        if (!direto && m < 3.0) falhas.Add($"{id}/{(claro ? "claro" : "escuro")} texto fraco sobre {nome} com desktop {atras}: {m:0.0}");
                    }
                }
            }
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
