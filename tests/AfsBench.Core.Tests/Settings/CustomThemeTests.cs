using AfsBench.Core.Settings;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Tests.Settings;

public sealed class CustomThemeTests
{
    private static void Garante(CustomTheme t)
    {
        var p = CustomThemeMath.Derive(t);
        Assert.True(CustomThemeMath.Contrast(p.Text, p.Bg) >= 4.5, $"texto/fundo {t}");
        Assert.True(CustomThemeMath.Contrast(p.Text, p.Card) >= 4.5, $"texto/cartão {t}");
        Assert.True(CustomThemeMath.Contrast(p.Muted, p.Card) >= 4.5, $"cinza/cartão {t}");
        foreach (var a in new[] { p.A, p.B, p.C })
            Assert.True(CustomThemeMath.Contrast(a, p.Bg) >= 3.0, $"destaque {a} em {t}");
    }

    [Fact]
    public void Padroes_EscuroEClaro_LeemBem()
    {
        Garante(CustomTheme.DefaultFor(false));
        Garante(CustomTheme.DefaultFor(true));
    }

    [Fact]
    public void Derivadas_SaiemDoFundoEDoTexto()
    {
        var p = CustomThemeMath.Derive(CustomTheme.Default);
        Assert.Equal("#10131a", p.Bg);
        Assert.Equal(CustomThemeMath.Mix("#10131a", p.Text, 0.05), p.Card);
        Assert.Equal(CustomThemeMath.Mix("#10131a", p.Text, 0.10), p.Field);
        Assert.Equal(CustomThemeMath.Mix("#10131a", p.Text, 0.20), p.Line);
        Assert.NotEqual(p.Bg, p.Card);
    }

    [Fact]
    public void BrancoComBrancoETextoEscurecido()
    {
        var t = new CustomTheme { Bg = "#ffffff", Text = "#ffffff", Light = true };
        Garante(t);
        Assert.True(CustomThemeMath.Luminance(CustomThemeMath.Derive(t).Text) < 0.2);
    }

    [Fact]
    public void PretoComPreto_ETextoClareado()
    {
        var t = new CustomTheme { Bg = "#000000", Text = "#000000", A = "#000000", B = "#050505", C = "#111111" };
        Garante(t);
    }

    [Fact]
    public void TextoJaBom_NaoMuda()
    {
        var p = CustomThemeMath.Derive(new CustomTheme { Text = "#ffffff" });
        Assert.Equal("#ffffff", p.Text);
    }

    [Fact]
    public void HexQuebrado_VoltaAoPadrao()
    {
        var t = new CustomTheme { Bg = "azul", Text = "#12", A = "#gggggg", B = null!, C = "#ABCDEF" }.Normalize();
        Assert.Equal(CustomTheme.Default.Bg, t.Bg);
        Assert.Equal(CustomTheme.Default.Text, t.Text);
        Assert.Equal(CustomTheme.Default.A, t.A);
        Assert.Equal(CustomTheme.Default.B, t.B);
        Assert.Equal("#abcdef", t.C);
        Assert.Equal("#aabbcc", CustomThemeMath.CleanHex(" aabbcc ", "#000000"));
        Garante(new CustomTheme { Bg = "lixo" });
    }

    [Fact]
    public void ExtremosVariados_SempreGarantemContraste()
    {
        var rnd = new Random(7);
        string Cor() => $"#{rnd.Next(0x1000000):x6}";
        for (var i = 0; i < 400; i++)
            Garante(new CustomTheme { Bg = Cor(), Text = Cor(), A = Cor(), B = Cor(), C = Cor(), Light = rnd.Next(2) == 0 });
        foreach (var gray in new[] { "#777777", "#808080", "#767676", "#7a7a7a", "#6f6f6f" })
            foreach (var light in new[] { false, true })
                Garante(new CustomTheme { Bg = gray, Text = gray, A = gray, B = gray, C = gray, Light = light });
    }

    [Fact]
    public void Normalize_DoAppSettings_ValidaECorrigeAsCores()
    {
        var s = new AppSettings { Ambiente = "personalizado", CustomTheme = new CustomTheme { Bg = "xx", A = "#FF0000" } }.Normalize();
        Assert.Equal("personalizado", s.Ambiente);
        Assert.Equal(CustomTheme.Default.Bg, s.CustomTheme.Bg);
        Assert.Equal("#ff0000", s.CustomTheme.A);
        Assert.NotNull(new AppSettings { CustomTheme = null! }.Normalize().CustomTheme);
    }

    [Fact]
    public void Salvar_ELer_MantemAsCores()
    {
        var root = Path.Combine(Path.GetTempPath(), "afs-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(new AppPaths(root));
            store.Save(new AppSettings
            {
                Ambiente = "personalizado",
                CustomTheme = new CustomTheme { Bg = "#223344", Text = "#fafafa", A = "#112233", B = "#445566", C = "#778899", Light = true },
            }.Normalize());
            var lido = store.Load();
            Assert.Equal("personalizado", lido.Ambiente);
            Assert.Equal(new CustomTheme { Bg = "#223344", Text = "#fafafa", A = "#112233", B = "#445566", C = "#778899", Light = true }, lido.CustomTheme);
            foreach (var id in new[] { "areia", "floresta", "rosaneon", "oceano", "vinhoeouro", "pretopuro", "ultravioleta" })
            {
                store.Save(new AppSettings { Ambiente = id }.Normalize());
                Assert.Equal(id, store.Load().Ambiente);
            }
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
