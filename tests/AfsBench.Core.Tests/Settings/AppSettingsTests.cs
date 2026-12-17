using AfsBench.Core.Settings;

namespace AfsBench.Core.Tests.Settings;

public sealed class AppSettingsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(300)]
    public void Normalize_ResetsInvalidCaptureKey(int key) =>
        Assert.Equal(0x2D, new AppSettings { CaptureKey = key }.Normalize().CaptureKey);

    [Fact]
    public void Normalize_TrimsLongNotes()
    {
        var s = new AppSettings { GameNotes = new Dictionary<string, string> { ["game"] = new string('x', 500) } }.Normalize();
        Assert.Equal(200, s.GameNotes["game"].Length);
    }

    [Fact]
    public void Normalize_DropsEmptyKeysAndNames()
    {
        var s = new AppSettings { GameNames = new Dictionary<string, string> { [""] = "x", ["game"] = " ", ["ok"] = "Jogo" } }.Normalize();
        Assert.Equal("Jogo", Assert.Single(s.GameNames).Value);
    }

    [Fact]
    public void Overlay_Normalize_FixesBadValues()
    {
        var o = new AppSettings
        {
            Overlay = new OverlaySettings { Scale = 9, Accent = "roxo", Style = "xyz", Favorites = ["grande", "xyz"], ManualFanPercent = 300 },
        }.Normalize().Overlay;
        Assert.Equal(2, o.Scale);
        Assert.Equal("#B06BFF", o.Accent);
        Assert.Equal("vidro", o.Style);
        Assert.Equal(["grande"], o.Favorites);
        Assert.Equal(100, o.ManualFanPercent);
    }

    [Fact]
    public void Overlay_Defaults()
    {
        var o = new AppSettings().Overlay;
        Assert.False(o.Enabled);
        Assert.Equal("vidro", o.Style);
        Assert.Equal(OverlayCorner.SuperiorDireito, o.Corner);
        Assert.Equal(FanMode.Automatico, o.Fans);
    }

    [Theory]
    [InlineData(6, OverlayCorner.MeioEsquerdo)]
    [InlineData(7, OverlayCorner.MeioDireito)]
    [InlineData(4, OverlayCorner.TopoCentro)]
    [InlineData(8, OverlayCorner.SuperiorDireito)]
    [InlineData(-1, OverlayCorner.SuperiorDireito)]
    public void Overlay_Corner_ArquivoAntigoEValoresDesconhecidos(int salvo, OverlayCorner esperado)
    {
        var root = Path.Combine(Path.GetTempPath(), "afsbench-corner", Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AfsBench.Core.Storage.AppPaths(root);
            var store = new SettingsStore(paths);
            store.Save(new AppSettings().Normalize());
            File.WriteAllText(paths.SettingsFile, "{\"Overlay\":{\"Corner\":" + salvo + "}}");
            Assert.Equal(esperado, store.Load().Overlay.Corner);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void Normalize_FpsEsperado_PadraoCapasEInvalidoVoltaParaCapas()
    {
        Assert.Equal("capas", new AppSettings().EstimateView);
        Assert.Equal("tabela", new AppSettings { EstimateView = "tabela" }.Normalize().EstimateView);
        Assert.Equal("capas", new AppSettings { EstimateView = "grade" }.Normalize().EstimateView);
    }

    [Fact]
    public void Normalize_AmbienteInvalido_VoltaParaNoite()
    {
        var s = new AppSettings { Ambiente = "rosa", Theme = "azul" }.Normalize();
        Assert.Equal("noite", s.Ambiente);
        Assert.Equal("escuro", s.Theme);
        Assert.Equal("sistema", new AppSettings { Theme = "sistema" }.Normalize().Theme);
        Assert.Equal("vidro", new AppSettings { Ambiente = "vidro" }.Normalize().Ambiente);
        Assert.Equal(["noite", "cobre", "vidro", "papel", "blocos"], AppSettings.Ambientes);
    }

    [Fact]
    public void Defaults_UseInsert() => Assert.Equal(0x2D, new AppSettings().CaptureKey);
}

public sealed class AppSettingsGamesTests
{
    [Fact]
    public void Normalize_KeysDifferingOnlyInCase_DoNotCrash()
    {
        var s = new AppSettings { GameNames = new Dictionary<string, string> { ["Game"] = "A", ["game"] = "B" } }.Normalize();
        Assert.Single(s.GameNames);
        Assert.True(s.GameNames.ContainsKey("GAME"));
    }

    [Fact]
    public void Normalize_IgnoredGames_DistinctAndNotEmpty()
    {
        var s = new AppSettings { IgnoredGames = ["vlc", "VLC", " ", "spotify"] }.Normalize();
        Assert.Equal(2, s.IgnoredGames.Count);
    }
}
