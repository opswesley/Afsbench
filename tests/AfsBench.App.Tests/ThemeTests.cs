using AfsBench.App.Theme;

namespace AfsBench.App.Tests;

[Collection("Headless")] // mexe em Ambientes.Custom (estático): não roda junto de outras telas
public class ThemeTests
{
    [Fact]
    public void Ambientes_NoiteEscuro_TemAsCoresDoModelo()
    {
        var p = Ambientes.Get("noite", light: false);
        Assert.Equal("#0a1228", p.Bg);
        Assert.Equal("#101b38", p.Card);
        Assert.Equal("#17244a", p.Field);
        Assert.Equal("#283766", p.Line);
        Assert.Equal("#8c9ac4", p.Muted);
        Assert.Equal("#e9eeff", p.Text);
        Assert.Equal("#3ed6ff", p.A);
        Assert.Equal("#ff8a5c", p.B);
        Assert.Equal("#7cf0b0", p.C);
        Assert.False(p.Glass);
    }

    [Fact]
    public void Ambientes_TodosTemClaroEEscuro()
    {
        string[] ids = ["noite", "cobre", "vidro", "papel", "blocos", "areia", "floresta", "rosaneon", "oceano", "vinhoeouro", "pretopuro", "ultravioleta", "personalizado"];
        Assert.Equal(ids, Ambientes.All.Select(a => a.Id));
        foreach (var id in ids)
            foreach (var light in new[] { false, true })
            {
                var p = Ambientes.Get(id, light);
                Assert.False(string.IsNullOrEmpty(p.Bg));
                Assert.False(string.IsNullOrEmpty(p.Text));
            }
        Assert.Equal("Cor por peça", Ambientes.All.Single(a => a.Id == "blocos").Name);
    }

    private static double Contraste(string a, string b)
    {
        static double L(string hex)
        {
            var c = Ambientes.ParseHex(hex);
            static double F(byte v) { var x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B);
        }
        double x = L(a), y = L(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    [Fact]
    public void Ambientes_TodasAsPaletas_TemContrasteDeLeitura()
    {
        foreach (var (id, _) in Ambientes.All)
            foreach (var light in new[] { false, true })
            {
                var p = Ambientes.Get(id, light);
                var onde = $"{id}/{(light ? "claro" : "escuro")}";
                Assert.True(Contraste(p.Text, p.Bg) >= 4.5, $"{onde}: texto/fundo");
                // O Vidro tem cartão translúcido: vale a cor dele já pintada sobre o fundo.
                var cartao = ThemeManager.Opaque(Ambientes.ParseHex(p.Card), Ambientes.ParseHex(p.Bg));
                var cartaoHex = $"#{cartao.R:x2}{cartao.G:x2}{cartao.B:x2}";
                Assert.True(Contraste(p.Text, cartaoHex) >= 4.5, $"{onde}: texto/cartão");
                Assert.True(Contraste(p.Muted, cartaoHex) >= 4.5, $"{onde}: cinza/cartão");
            }
    }

    [Fact]
    public void Ambientes_SeteNovos_TemNomesDaGaleriaEPretoPuroLiso()
    {
        var nomes = Ambientes.All.ToDictionary(a => a.Id, a => a.Name);
        Assert.Equal("Areia do deserto", nomes["areia"]);
        Assert.Equal("Floresta", nomes["floresta"]);
        Assert.Equal("Rosa neon", nomes["rosaneon"]);
        Assert.Equal("Oceano profundo", nomes["oceano"]);
        Assert.Equal("Vinho e ouro", nomes["vinhoeouro"]);
        Assert.Equal("Preto puro", nomes["pretopuro"]);
        Assert.Equal("Ultravioleta", nomes["ultravioleta"]);
        Assert.Equal("Personalizado", nomes["personalizado"]);
        var preto = Ambientes.Get("pretopuro", false);
        Assert.Equal("#000000", preto.Bg);
        Assert.Null(preto.BackgroundGradient);
        Assert.Equal("#d8c27a", Ambientes.Get("areia", false).A);
    }

    [Fact]
    public void Ambientes_Personalizado_UsaAsCoresEscolhidasEABaseDelas()
    {
        var antes = Ambientes.Custom;
        try
        {
            Ambientes.Custom = new AfsBench.Core.Settings.CustomTheme { Bg = "#ffffff", Text = "#ffffff", Light = true };
            var p = Ambientes.Get("personalizado", light: false);
            Assert.Equal("#ffffff", p.Bg);
            Assert.True(Contraste(p.Text, p.Bg) >= 4.5);
            Assert.True(ThemeManager.IsLight("personalizado", "escuro", systemIsLight: false));
            Assert.False(ThemeManager.IsLight("noite", "escuro", systemIsLight: false));
        }
        finally { Ambientes.Custom = antes; }
    }

    [Fact]
    public void Ambientes_SoOVidroTemVidro()
    {
        Assert.True(Ambientes.Get("vidro", false).Glass);
        Assert.True(Ambientes.Get("vidro", true).Glass);
        Assert.False(Ambientes.Get("papel", true).Glass);
    }

    [Fact]
    public void IsLight_Sistema_SegueOWindows()
    {
        Assert.True(ThemeManager.IsLight("sistema", systemIsLight: true));
        Assert.False(ThemeManager.IsLight("sistema", systemIsLight: false));
        Assert.True(ThemeManager.IsLight("claro", systemIsLight: false));
        Assert.False(ThemeManager.IsLight("escuro", systemIsLight: true));
    }

    [Fact]
    public void ParseHex_VidroUsaAlfaNoFinal_ComoOCss()
    {
        var card = Ambientes.ParseHex(Ambientes.Get("vidro", light: false).Card);
        Assert.Equal(0x0b, card.A);
        Assert.Equal(0xff, card.R);
        Assert.Equal(0xff, card.G);
        Assert.Equal(0xff, card.B);

        var opaca = Ambientes.ParseHex("#0a1228");
        Assert.Equal(0xff, opaca.A);
        Assert.Equal(0x0a, opaca.R);
        Assert.Equal(0x12, opaca.G);
        Assert.Equal(0x28, opaca.B);
    }

    [Fact]
    public void Etiquetas_TemCoresSuavesPorModo()
    {
        var escuro = ThemeManager.TagColors(light: false).ToDictionary(x => x.Key, x => x.Hex);
        var claro = ThemeManager.TagColors(light: true).ToDictionary(x => x.Key, x => x.Hex);
        Assert.Equal("#0F2E22", escuro["Afs.OkSoft"]);
        Assert.Equal("#2A2210", escuro["Afs.WarnSoft"]);
        Assert.Equal("#3A1420", escuro["Afs.BadSoft"]);
        Assert.Equal("#5FE0A2", escuro["Afs.OkInk"]);
        Assert.Equal("#FFB347", escuro["Afs.WarnInk"]);
        Assert.Equal("#FF6B86", escuro["Afs.BadInk"]);
        Assert.Equal("#E3F6EA", claro["Afs.OkSoft"]);
        Assert.Equal("#FFF1DD", claro["Afs.WarnSoft"]);
        Assert.Equal("#FDE4E8", claro["Afs.BadSoft"]);
        Assert.Equal("#15803D", claro["Afs.OkInk"]);
        Assert.Equal("#8A5300", claro["Afs.WarnInk"]);
        Assert.Equal("#C2262E", claro["Afs.BadInk"]);
    }

    [Fact]
    public void CartaoOpaco_VidroViraCorSemTransparencia()
    {
        var p = Ambientes.Get("vidro", light: false);
        var solido = ThemeManager.Opaque(Ambientes.ParseHex(p.Card), Ambientes.ParseHex(p.Bg));
        Assert.Equal(255, solido.A);
        // #ffffff0b sobre #0c0f1a: um pouco mais claro que o fundo.
        Assert.Equal(Avalonia.Media.Color.FromRgb(0x16, 0x19, 0x24), solido);
        // Cartão já opaco fica igual.
        var papel = Ambientes.ParseHex(Ambientes.Get("papel", false).Card);
        Assert.Equal(papel, ThemeManager.Opaque(papel, Ambientes.ParseHex(Ambientes.Get("papel", false).Bg)));
    }
}
