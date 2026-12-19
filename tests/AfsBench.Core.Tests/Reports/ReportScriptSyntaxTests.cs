using System.Diagnostics;
using System.Text.RegularExpressions;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Reports;
using Xunit;

namespace AfsBench.Core.Tests.Reports;

/// <summary>O JavaScript dos relatórios precisa estar sem erro de sintaxe: um erro deixa a página em branco. Usa o Node, se existir no PC.</summary>
public sealed class ReportScriptSyntaxTests
{
    private static string? Node()
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            foreach (var exe in new[] { "node.exe", "node" })
            {
                var p = Path.Combine(dir.Trim('"'), exe);
                if (File.Exists(p))
                    return p;
            }

        return null;
    }

    private static ReportData Sample(ReportKind kind)
    {
        var t0 = new DateTimeOffset(2026, 11, 14, 21, 0, 0, TimeSpan.FromHours(-3));
        var inv = new HardwareInventory(t0, new OsInfo("Windows 11", "10.0", "26200", "x64"), new MotherboardInfo("MSI", "B550M", null, null, null),
            [new CpuInfo("AMD Ryzen 7 5700X", "AMD", 8, 16, 3400, 4600, null, null, null, ["AVX2"])],
            [new MemoryModule("DIMM", 8L << 30, "DDR4", 3200, 2667, "Kingston", "KHX", null)], [], [new GpuInfo("NVIDIA GeForce RTX 5060", null, 8L << 30, "581.57", null)], []);
        return new ReportData(t0, inv, [], [], [], Kind: kind);
    }

    [Theory]
    [InlineData(ReportKind.Completo)]
    [InlineData(ReportKind.Jogos)]
    public void OJavaScriptDoRelatorio_NaoTemErroDeSintaxe(ReportKind kind)
    {
        var node = Node();
        if (node is null)
            return; // sem Node neste PC: não dá para conferir aqui
        var html = ReportBuilder.Html(Sample(kind));
        var scripts = Regex.Matches(html, @"<script[^>]*>(.*?)</script>", RegexOptions.Singleline).Select(m => m.Groups[1].Value).Where(s => s.Trim().Length > 0).ToList();
        Assert.NotEmpty(scripts);
        for (var i = 0; i < scripts.Count; i++)
        {
            var file = Path.Combine(Path.GetTempPath(), $"afsbench-script-{Guid.NewGuid():N}.js");
            File.WriteAllText(file, scripts[i]);
            try
            {
                var psi = new ProcessStartInfo(node) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
                psi.ArgumentList.Add("--check");
                psi.ArgumentList.Add(file);
                using var p = Process.Start(psi)!;
                var err = p.StandardError.ReadToEnd();
                p.WaitForExit(30_000);
                Assert.True(p.ExitCode == 0, $"Erro de sintaxe no script {i + 1} do relatório {kind}: {err}");
            }
            finally
            {
                File.Delete(file);
            }
        }
    }

    [Fact]
    public void NomeDoJogo_NoRelatorio_SaiSemAsMedicoesDoTituloEObedeceONomeEscolhido()
    {
        var t0 = new DateTimeOffset(2026, 12, 5, 21, 0, 0, TimeSpan.FromHours(-3));
        var game = new GameInfo("larp", "Americas | larp 857 fps 1.2 ms/frame 1 draws/frame", 2560, 1440, 75);
        var session = new GameSessionRecord(Guid.NewGuid().ToString("N"), game, "RTX 5060", "5700X", t0, t0.AddMinutes(20),
            new FpsSummary(20, 69, 120, 40, 30, TimeSpan.FromMinutes(20)), [], null);
        var data = Sample(ReportKind.Completo) with { Sessions = [session] };

        var limpo = ReportBuilder.Json(data);
        Assert.Contains("\"Americas\"", limpo);
        Assert.DoesNotContain("857 fps", limpo);
        Assert.DoesNotContain("ms/frame", limpo);

        var escolhido = ReportBuilder.Json(data with { GameNames = new Dictionary<string, string> { ["larp"] = "GTA VI" } });
        Assert.Contains("\"GTA VI\"", escolhido);
        Assert.DoesNotContain("Americas", escolhido);
    }

    [Fact]
    public void JogosDiferentesComOMesmoTitulo_GanhamONomeDoExecutavel()
    {
        var t0 = new DateTimeOffset(2026, 12, 5, 21, 0, 0, TimeSpan.FromHours(-3));
        GameSessionRecord S(string exe) => new(Guid.NewGuid().ToString("N"), new GameInfo(exe, "Americas | " + exe + " 60 fps 16.7 ms/frame", 1920, 1080, 75),
            "RTX", "CPU", t0, t0.AddMinutes(10), new FpsSummary(30, 60, 90, 40, 30, TimeSpan.FromMinutes(10)), [], null);
        var json = ReportBuilder.Json(Sample(ReportKind.Completo) with { Sessions = [S("larp"), S("vodka")] });
        Assert.Contains("\"Americas (larp)\"", json);
        Assert.Contains("\"Americas (vodka)\"", json);
        // Um jogo só com aquele título: sem sufixo.
        Assert.DoesNotContain("(larp)", ReportBuilder.Json(Sample(ReportKind.Completo) with { Sessions = [S("larp")] }));
    }

    [Theory]
    [InlineData(ReportKind.Completo)]
    [InlineData(ReportKind.Jogos)]
    public void RelatorioTemIconeNaAba_EAnaliseDaIaSoEntraQuandoFoiFeita(ReportKind kind)
    {
        var t0 = new DateTimeOffset(2026, 12, 5, 21, 0, 0, TimeSpan.FromHours(-3));
        var game = new GameInfo("larp", "Americas", 1920, 1080, 60);
        var session = new GameSessionRecord("a", game, "RTX", "CPU", t0, t0.AddMinutes(20), new FpsSummary(30, 60, 90, 40, 30, TimeSpan.FromMinutes(20)), [], null);
        var data = Sample(kind) with { Sessions = [session] };
        var sem = ReportBuilder.Html(data);
        Assert.Contains("<link rel=\"icon\"", sem);
        Assert.Contains("data:image/svg+xml", sem);
        // O ícone é o do AfsBench (a montanha) em azul, uma vez só, nos dois relatórios.
        Assert.Contains("M13 44l13-15 10 10 10-17 9 22", sem);
        Assert.Contains("stop-color='%233ed6ff'", sem);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(sem, "<link rel=\"icon\""));
        Assert.Contains("\"analisesIa\":null", sem);

        var com = ReportBuilder.Html(data with { AiNotes = new Dictionary<string, string> { ["larp"] = "O processador limitou." } });
        Assert.Contains("\"analisesIa\":{\"larp\":\"O processador limitou.\"}", com);
        Assert.Contains("Análise da IA", com);
        Assert.Contains("pode errar", com);
    }
}
