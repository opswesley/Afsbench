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
    public void Normalize_SkinInvalida_VoltaParaPadrao_ERoundTrip()
    {
        Assert.Equal("padrao", new AppSettings().Skin);
        Assert.Equal(["padrao", "reto", "macio", "contorno", "vidro"], AppSettings.Skins);
        Assert.Equal("padrao", new AppSettings { Skin = "futurista" }.Normalize().Skin);
        Assert.Equal("padrao", new AppSettings { Skin = null! }.Normalize().Skin);
        foreach (var id in AppSettings.Skins)
            Assert.Equal(id, new AppSettings { Skin = id }.Normalize().Skin);

        var root = Path.Combine(Path.GetTempPath(), "afsbench-skin", Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AfsBench.Core.Storage.AppPaths(root);
            var store = new SettingsStore(paths);
            store.Save(new AppSettings { Skin = "contorno", Ambiente = "cobre" }.Normalize());
            var lido = store.Load();
            Assert.Equal("contorno", lido.Skin);
            Assert.Equal("cobre", lido.Ambiente);
            // Arquivo antigo (sem Skin) e valor desconhecido caem na Padrão.
            File.WriteAllText(paths.SettingsFile, "{\"Ambiente\":\"cobre\"}");
            Assert.Equal("padrao", store.Load().Skin);
            File.WriteAllText(paths.SettingsFile, "{\"Skin\":\"xyz\"}");
            Assert.Equal("padrao", store.Load().Skin);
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
        Assert.Equal(["noite", "cobre", "vidro", "papel", "blocos", "areia", "floresta", "rosaneon", "oceano", "vinhoeouro", "pretopuro", "ultravioleta", "personalizado"], AppSettings.Ambientes);
        foreach (var id in AppSettings.Ambientes)
            Assert.Equal(id, new AppSettings { Ambiente = id }.Normalize().Ambiente);
    }

    [Fact]
    public void Defaults_UseInsert() => Assert.Equal(0x2D, new AppSettings().CaptureKey);

    [Fact]
    public void Defaults_ResetStatsKeyIsDelete() => Assert.Equal(0x2E, new AppSettings().ResetStatsKey);

    [Fact]
    public void Normalize_ResetStatsKey_InvalidFallsBackToDelete() =>
        Assert.Equal(0x2E, new AppSettings { ResetStatsKey = KeyNames.Escape }.Normalize().ResetStatsKey);

    [Theory]
    [InlineData(0x2D, 0x91, 0x2D)] // igual à de gravar
    [InlineData(0x2D, 0x91, 0x91)] // igual à do overlay
    [InlineData(0x2E, 0x2E, 0x2E)] // as três iguais
    [InlineData(0x91, 0x2D, 0x2E)] // trocadas e válidas: ficam
    [InlineData(0x2E, 0x2D, 0x2D)]
    public void Normalize_ThreeKeys_AreValidAndDistinct(int capture, int overlay, int reset)
    {
        var s = new AppSettings { CaptureKey = capture, OverlayKey = overlay, ResetStatsKey = reset }.Normalize();
        Assert.Equal(3, new[] { s.CaptureKey, s.OverlayKey, s.ResetStatsKey }.Distinct().Count());
        Assert.All(new[] { s.CaptureKey, s.OverlayKey, s.ResetStatsKey }, k => Assert.True(KeyNames.CanBeShortcut(k)));
    }

    [Fact]
    public void Normalize_DeleteTakenByCapture_ResetUsesAnotherFreeKey()
    {
        var s = new AppSettings { CaptureKey = 0x2E }.Normalize();
        Assert.Equal(0x2E, s.CaptureKey);
        Assert.NotEqual(0x2E, s.ResetStatsKey);
    }

    [Fact]
    public void OldJsonWithoutResetStatsKey_LoadsWithDelete()
    {
        var s = System.Text.Json.JsonSerializer.Deserialize<AppSettings>("{\"CaptureKey\":45,\"OverlayKey\":145}")!.Normalize();
        Assert.Equal(0x2E, s.ResetStatsKey);
        Assert.Equal(45, s.CaptureKey);
    }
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

    [Fact]
    public void Normalize_CustomEstimateGames_LimitaDescartaInvalidoEGuardaOResto()
    {
        var longo = new string('A', 200);
        var s = new AppSettings
        {
            CustomEstimateGames =
            [
                new("  Meu Jogo  ", "cyberpunk 2077", 5), new("meu jogo", "Fortnite", 1), new("", "Fortnite", 1), new("Sem parecido", "Não existe", 1),
                new("Fortnite", "Dota 2", 1), new(longo, "Dota 2", double.NaN), new("Leve", "Dota 2", 0.1), null!,
            ],
        }.Normalize();
        Assert.Equal(["Meu Jogo", new string('A', CustomEstimateGame.MaxNameLength), "Leve"], s.CustomEstimateGames.Select(g => g.Name));
        Assert.Equal("Cyberpunk 2077", s.CustomEstimateGames[0].SimilarTo);
        Assert.Equal(CustomEstimateGame.MaxHeaviness, s.CustomEstimateGames[0].Heaviness);
        Assert.Equal(1.0, s.CustomEstimateGames[1].Heaviness);
        Assert.Equal(CustomEstimateGame.MinHeaviness, s.CustomEstimateGames[2].Heaviness);

        var muitos = new AppSettings { CustomEstimateGames = [.. Enumerable.Range(0, 100).Select(i => new CustomEstimateGame("Jogo " + i, "Dota 2", 1))] }.Normalize();
        Assert.Equal(CustomEstimateGame.MaxCount, muitos.CustomEstimateGames.Count);
    }
}
