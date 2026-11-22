using AfsBench.App.Theme;

namespace AfsBench.App.Tests;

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
        string[] ids = ["noite", "cobre", "vidro", "papel", "blocos"];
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
