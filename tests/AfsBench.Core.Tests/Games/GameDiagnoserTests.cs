using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Testing;
using Xunit;

namespace AfsBench.Core.Tests.Games;

public class GameDiagnoserTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 16, 19, 0, 0, TimeSpan.Zero);
    private const long Mb = 1024L * 1024;

    private static HardwareInventory Inv(int sticks = 2) => new(T0, null!, null!,
        [new CpuInfo("Ryzen 7 5700X", "AMD", 8, 16, 3400, 4600, null, null, null, ["AVX2"])],
        [.. Enumerable.Range(0, sticks).Select(i => new MemoryModule($"D{i}", 8L << 30, "DDR4", 3200, 3200, null, null, null))], [],
        [new GpuInfo("NVIDIA GeForce RTX 5060", null, 8151 * Mb, null, null)], []);

    private static MetricRecord M(string k, double min, double avg, double max) => new(k, min, avg, max);

    private static GameSessionRecord Session(FpsSummary fps, string[]? bottlenecks, params MetricRecord[] metrics) =>
        new("id", new GameInfo("pukey", "Pukey", 1920, 1080, 60, 75), "RTX 5060", "5700X", T0, T0.AddMinutes(27), fps, metrics, bottlenecks);

    [Fact]
    public void FpsPresoEm60_ComPlacaFolgada_DizQueELimiteENaoOPc_ESugereSubirOHz()
    {
        var s = Session(new FpsSummary(30, 59.8, 61, 36.6, 13.6, TimeSpan.FromMinutes(27)), ["Limitado pela CPU em 54% do tempo"],
            M("CpuLoad", 12, 60, 100), M("GpuLoad", 6, 23, 99), M("RamLoad", 63, 70, 92), M("VramUsedMb", 3944, 4861, 8031));
        var d = GameDiagnoser.Analyze(s, [], Inv());
        Assert.Contains(d.Findings, f => f.Contains("preso em cerca de 60") && f.Contains("23%"));
        Assert.Contains(d.Findings, f => f.Contains("processador") && f.Contains("54%"));
        Assert.Contains(d.Actions, a => a.Contains("de 60 para 75 Hz"));
        Assert.StartsWith("O que mais limitou esta partida: o FPS preso", d.Headline);
    }

    [Fact]
    public void ProcessadorEPlacaNoLimite_MemoriaDeVideoERamCheias_ViramAchadosComNumeros()
    {
        var s = Session(new FpsSummary(20, 72, 120, 14, 9, TimeSpan.FromMinutes(30)), ["Limitado pela GPU em 73% do tempo"],
            M("CpuLoad", 20, 85, 100), M("GpuLoad", 40, 88, 99), M("RamLoad", 60, 90, 98), M("VramUsedMb", 6000, 7554, 7931));
        var d = GameDiagnoser.Analyze(s, [], Inv(3));
        Assert.Contains("juntos", d.Headline);
        Assert.Contains(d.Findings, f => f.Contains("memória de vídeo encheu") && f.Contains("7931") && f.Contains("8151"));
        Assert.Contains(d.Findings, f => f.Contains("RAM chegou a 98%"));
        Assert.Contains(d.Actions, a => a.Contains("texturas"));
        Assert.Contains(d.Actions, a => a.Contains("3 pentes"));
    }

    [Fact]
    public void AvisoDeTemperatura_NaoViraGargaloDeProcessadorNemDePlaca()
    {
        var s = Session(new FpsSummary(70, 90, 110, 75, 60, TimeSpan.FromMinutes(20)),
            ["CPU perto do limite de temperatura em 60% do tempo", "GPU perto do limite de temperatura em 55% do tempo"],
            M("CpuLoad", 10, 30, 60), M("GpuLoad", 30, 55, 80));
        var d = GameDiagnoser.Analyze(s, [], Inv());
        Assert.DoesNotContain(d.Findings, f => f.Contains("segurou"));
        Assert.StartsWith("Nada limitou", d.Headline);
    }

    [Fact]
    public void PartidaTranquila_NaoInventaProblema()
    {
        var s = Session(new FpsSummary(70, 90, 110, 75, 60, TimeSpan.FromMinutes(20)), null,
            M("CpuLoad", 10, 30, 60), M("GpuLoad", 30, 55, 80), M("RamLoad", 40, 50, 60), M("VramUsedMb", 3000, 4000, 5000), M("CpuTemp", 50, 60, 70), M("GpuTemp", 45, 55, 65));
        var d = GameDiagnoser.Analyze(s, [], Inv());
        Assert.Empty(d.Findings);
        Assert.Empty(d.Actions);
        Assert.StartsWith("Nada limitou", d.Headline);
    }

    [Fact]
    public void TemperaturaAlta_VirouCausaPrincipal_ComOValorMedido()
    {
        var s = Session(new FpsSummary(40, 80, 100, 60, 50, TimeSpan.FromMinutes(20)), null, M("CpuTemp", 60, 85, 96), M("GpuTemp", 50, 70, 84));
        var d = GameDiagnoser.Analyze(s, [], Inv());
        Assert.Contains(d.Findings, f => f.Contains("96 °C"));
        Assert.Contains(d.Findings, f => f.Contains("84 °C"));
        Assert.Contains("temperatura", d.Headline);
    }

    [Fact]
    public void ComparaComAsOutrasPartidasDoMesmoJogo_EAvisaDePartidaCurta()
    {
        GameSessionRecord Past(double avg) => Session(new FpsSummary(30, avg, 90, 40, 30, TimeSpan.FromMinutes(20)), null);
        var s = Session(new FpsSummary(20, 40, 70, 30, 20, TimeSpan.FromMinutes(1.5)), null);
        var d = GameDiagnoser.Analyze(s, [Past(60), Past(62), Past(58)], Inv());
        Assert.Contains(d.Findings, f => f.Contains("outras 3 partidas") && f.Contains("abaixo"));
        Assert.Contains(d.Findings, f => f.StartsWith("Partida curta"));
    }

    [Fact]
    public void TextoCurto_EMenorQueOCompleto()
    {
        var s = Session(new FpsSummary(20, 72, 120, 14, 9, TimeSpan.FromMinutes(30)), ["Limitado pela GPU em 73% do tempo"],
            M("CpuLoad", 20, 85, 100), M("GpuLoad", 40, 88, 99), M("RamLoad", 60, 90, 98), M("VramUsedMb", 6000, 7554, 7931));
        var d = GameDiagnoser.Analyze(s, [], Inv(3));
        Assert.True(d.ToShortText().Split('\n').Count(l => l.StartsWith("• ")) <= 5);
        Assert.True(d.ToText().Split('\n').Length > d.ToShortText().Split('\n').Length);
    }

    [Fact]
    public void RegraDaIa_ExigeAnaliseComNumeros_EProibeConselhoGenerico()
    {
        Assert.Contains("PROIBIDO", AfsBench.Core.Ai.AiPersona.Analysis);
        Assert.Contains("cite os números reais", AfsBench.Core.Ai.AiPersona.Analysis);
        Assert.DoesNotContain("2 ou 3 sugestões práticas e seguras", AfsBench.Core.Ai.AiPersona.Analysis);
    }

    private static GameSessionRecord RamFull(params ProcessMemory[] hogs) =>
        Session(new FpsSummary(30, 60, 90, 40, 25, TimeSpan.FromMinutes(20)), null, M("RamLoad", 60, 85, 96), M("GpuLoad", 20, 50, 80)) with { RamHogs = hogs };

    [Fact]
    public void RamCheia_ComListaDeProgramas_DizQuemFecharEOQueESistema()
    {
        var d = GameDiagnoser.Analyze(RamFull(new("chrome", 3100, 12), new("discord", 900, 6), new("svchost", 700, 20), new("MsMpEng", 400, 1)), [], Inv());
        Assert.Contains(d.Findings, f => f.Contains("Google Chrome 3,0 GB") && f.Contains("12 processos"));
        var close = Assert.Single(d.Actions, a => a.StartsWith("Feche "));
        Assert.Contains("Google Chrome", close);
        Assert.Contains("Discord", close);
        Assert.DoesNotContain("svchost", close);
        Assert.DoesNotContain("MsMpEng", close);
    }

    [Fact]
    public void RamCheia_SoProgramasDoSistema_DizQueFecharNaoAjuda_ESemListaPrometeAnotarNaProxima()
    {
        var sys = GameDiagnoser.Analyze(RamFull(new("svchost", 900, 30), new("dwm", 400, 1)), [], Inv());
        Assert.Contains(sys.Actions, a => a.Contains("fechar programas não vai ajudar"));
        var none = GameDiagnoser.Analyze(RamFull(), [], Inv());
        Assert.Contains(none.Actions, a => a.Contains("vai anotar quais programas"));
    }

    [Fact]
    public void ProcessadorLimitandoComUsoTotalBaixo_ExplicaQueEOlimiteDeUmNucleo()
    {
        var s = Session(new FpsSummary(30, 60, 90, 40, 30, TimeSpan.FromMinutes(20)), ["Limitado pela CPU em 60% do tempo"], M("CpuLoad", 10, 40, 100), M("GpuLoad", 20, 45, 80));
        Assert.Contains(GameDiagnoser.Analyze(s, [], Inv()).Findings, f => f.Contains("poucos núcleos") && f.Contains("40%"));
    }

    [Fact]
    public void Travadas_ComTudoSaudavel_ListaOQueNaoEOProblema()
    {
        var s = Session(new FpsSummary(20, 60, 90, 25, 10, TimeSpan.FromMinutes(20)), null,
            M("CpuTemp", 50, 60, 70), M("GpuTemp", 40, 55, 65), M("RamLoad", 40, 50, 60), M("VramUsedMb", 3000, 4000, 5000));
        var f = GameDiagnoser.Analyze(s, [], Inv()).Findings;
        var ok = Assert.Single(f, x => x.StartsWith("O que NÃO é o problema"));
        Assert.Contains("calor", ok);
        Assert.Contains("memória de vídeo", ok);
        Assert.Contains("memória RAM", ok);
    }

    [Fact]
    public void MemoriaDeVideo_ComTotalErradoDoWindows_UsaOTetoQueAsPartidasSempreBatem()
    {
        // O Windows disse 4 GB (limite antigo), mas as partidas sempre batem em ~8 GB: a capacidade é 8 GB.
        var inv = new HardwareInventory(T0, null!, null!, [], [], [], [new GpuInfo("NVIDIA GeForce RTX 5060", null, 4095 * Mb, null, null)], []);
        GameSessionRecord Past(double vram) => Session(new FpsSummary(30, 60, 90, 40, 30, TimeSpan.FromMinutes(20)), null, M("VramUsedMb", 3000, 6000, vram));
        var s = Session(new FpsSummary(30, 60, 90, 40, 30, TimeSpan.FromMinutes(20)), null, M("VramUsedMb", 3000, 6000, 8040));
        var d = GameDiagnoser.Analyze(s, [Past(8031), Past(8066), Past(8033)], inv);
        Assert.Contains(d.Findings, f => f.Contains("memória de vídeo encheu") && f.Contains("estimado"));
    }

    [Fact]
    public void RamCheia_NuncaMandaFecharProgramaDeIaNemOQueOUsuarioMarcouParaDeixarAberto()
    {
        var hogs = new ProcessMemory[] { new("claude", 2000, 12), new("Code", 1100, 11), new("steamwebhelper", 1500, 7), new("ArchiSteamFarm", 600, 1) };
        var d = GameDiagnoser.Analyze(RamFull(hogs), [], Inv(), ["ArchiSteamFarm", "Code"]);
        var close = Assert.Single(d.Actions, a => a.StartsWith("Feche "));
        Assert.Contains("Steam", close);
        Assert.DoesNotContain("Claude", close, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("VS Code", close);
        Assert.DoesNotContain("ArchiSteamFarm", close);
        var ai = RamPrograms.ForAi(hogs, ["ArchiSteamFarm", "Code"]);
        Assert.Contains("claude 2,0 GB em 12 processos [NÃO FECHAR", ai);
        Assert.Contains("VS Code 1,1 GB em 11 processos [NÃO FECHAR: você marcou para deixar aberto]", ai);
        Assert.Contains("Steam 1,5 GB em 7 processos", ai);
        Assert.DoesNotContain("Steam 1,5 GB em 7 processos [NÃO", ai);
    }

    [Fact]
    public void TituloSujo_Limpa_ENaoEstragaNomesNormais()
    {
        Assert.Equal("EA SPORTS FC 27-Insane Ram Zes", GameTitleCleaner.Clean("1111EA SPORTS FC 27-Insane Ram Zes"));
        Assert.Equal("Cyberpunk 2077", GameTitleCleaner.Clean("Cyberpunk.2077-CODEX"));
        Assert.Equal("Elden Ring", GameTitleCleaner.Clean("Elden_Ring v1.10.1.0 [FitGirl Repack]"));
        Assert.Equal("Half-Life 2", GameTitleCleaner.Clean("Half-Life 2"));
        Assert.Equal("Spider-Man Remastered", GameTitleCleaner.Clean("Spider-Man Remastered"));
        Assert.Equal("F1 24", GameTitleCleaner.Clean("F1 24"));
    }

    [Fact]
    public void NomeDaIa_SoVirouNomeSeForUmaLinhaCurta_ENuncaOQueEFraseOuNaoSei()
    {
        Assert.Equal("Forza Horizon 6", AiGameName.Parse("\"Forza Horizon 6\"\n".Trim()));
        Assert.Equal("EA SPORTS FC 27", AiGameName.Parse("EA SPORTS FC 27."));
        Assert.Null(AiGameName.Parse("NAO_SEI"));
        Assert.Null(AiGameName.Parse("Não sei dizer qual é esse jogo"));
        Assert.Null(AiGameName.Parse("Parece ser o jogo Forza Horizon, mas há várias versões e eu não tenho como confirmar qual delas é esta aqui"));
        Assert.Null(AiGameName.Parse("Primeira linha\nSegunda linha"));
        Assert.Null(AiGameName.Parse(""));
    }

    [Fact]
    public void Catalogo_TemMaisJogos_SemRepetirNomeNemIdDaSteam_ComValoresPositivosEOrdemPorAno()
    {
        var games = FpsEstimator.Games;
        Assert.True(games.Count >= 105, $"{games.Count} jogos");
        Assert.Equal(games.Count, games.Select(g => g.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        var ids = games.Where(g => g.SteamAppId is not null).Select(g => g.SteamAppId).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(games, g => Assert.True(g.GpuRef > 0 && g.CpuCap > 0, g.Name));
        Assert.Equal(games.Select(g => g.Year).OrderByDescending(y => y), games.Select(g => g.Year));
        foreach (var name in new[] { "Rust", "Sekiro", "Cities: Skylines II", "TEKKEN 8", "SILENT HILL 2" })
            Assert.NotNull(FpsEstimator.Find(name));
        Assert.Equal(60, FpsEstimator.Find("Sekiro")!.EngineCap);
    }

    [Fact]
    public void PedidoDeMemoriaParaIa_TrazOQueFechaOQueFicaEOQueOUsuarioMarcou_ESoRecomenda()
    {
        var plan = new AfsBench.Core.RamMode.RamPlan(
            [new("chrome", @"C:\x\chrome.exe", 12, 3L << 30, true), new("discord", @"C:\x\d.exe", 6, 900L << 20, false)],
            [new("claude", "Programa de IA", AfsBench.Core.RamMode.RamKeepKind.Protected, 12), new("Windows", "sistema", AfsBench.Core.RamMode.RamKeepKind.System, 99)],
            [new("SysMain", "SysMain (pré-carregamento)", "pesado")], []);
        var prompt = AfsBench.Core.Ai.AiMemoryAdvice.PromptForPlan(plan, ["ArchiSteamFarm"], 88);
        Assert.Contains("chrome: 3,0 GB, 12 processo(s), com janela aberta", prompt);
        Assert.Contains("claude (protegido: Programa de IA)", prompt);
        Assert.DoesNotContain("Windows (sistema", prompt); // o que é do sistema nem aparece
        Assert.Contains("DEIXAR ABERTO: ArchiSteamFarm", prompt);
        Assert.Contains("88%", prompt);
        Assert.Contains("NUNCA entra numa sugestão de fechar", AfsBench.Core.Ai.AiMemoryAdvice.System);
        Assert.Contains("Você só recomenda", AfsBench.Core.Ai.AiMemoryAdvice.System);
    }

    [Fact]
    public void SugestaoDeManterAberto_SoValeParaProgramasDaListaDoModoRam_ESaiDoTexto()
    {
        var reply = "O Chrome pesa muito, mas o Discord você usa.\nFechar os outros é seguro.\nMANTER: discord, Photoshop, DISCORD, Chrome.";
        var (text, keep) = AfsBench.Core.Ai.AiMemoryAdvice.ParseKeep(reply, ["chrome", "discord", "spotify"]);
        Assert.DoesNotContain("MANTER", text);
        Assert.Contains("Fechar os outros é seguro.", text);
        Assert.Equal(["discord", "chrome"], keep);            // Photoshop não está na lista: a IA não inventa programa
        Assert.Empty(AfsBench.Core.Ai.AiMemoryAdvice.ParseKeep("Tudo certo.\nMANTER: nenhum", ["chrome"]).Keep);
        Assert.Empty(AfsBench.Core.Ai.AiMemoryAdvice.ParseKeep("sem a linha", ["chrome"]).Keep);
        Assert.Equal(["Chrome"], AfsBench.Core.Ai.AiMemoryAdvice.ParseKeep("- MANTER: chrome.exe", ["Chrome"]).Keep);
        var plan = new AfsBench.Core.RamMode.RamPlan([new("chrome", @"C:\c.exe", 1, 1L << 30, false)], [], [], []);
        Assert.Contains("MANTER:", AfsBench.Core.Ai.AiMemoryAdvice.PromptForPlan(plan, [], null));
    }
}
