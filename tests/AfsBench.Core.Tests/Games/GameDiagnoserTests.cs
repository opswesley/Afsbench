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
}
