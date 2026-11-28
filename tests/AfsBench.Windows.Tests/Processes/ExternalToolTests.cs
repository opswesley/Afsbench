using System.Diagnostics;
using AfsBench.Windows.Processes;

namespace AfsBench.Windows.Tests.Processes;

public class ExternalToolTests
{
    [Fact]
    public void Run_ProgramaRapido_DevolveSaidaECodigo()
    {
        var r = ExternalTool.Run("cmd.exe", "/c echo ola", TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(r.TimedOut);
        Assert.Equal(0, r.ExitCode);
        Assert.Contains("ola", r.Output);
    }

    [Fact]
    public void Run_CodigoDeSaida_VemNoResultado()
    {
        var r = ExternalTool.Run("cmd.exe", ["/c", "exit 7"], TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(7, r.ExitCode);
        Assert.False(r.TimedOut);
    }

    [Fact]
    public void Run_SaidaDeErro_EntraNoTexto()
    {
        var r = ExternalTool.Run("cmd.exe", "/c echo falhou 1>&2", TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Contains("falhou", r.Output);
    }

    [Fact]
    public void Run_SaidaGrande_NaoTrava()
    {
        // Mais que o buffer do cano: lida só depois de esperar, isto travaria.
        var r = ExternalTool.Run("cmd.exe", "/c for /l %i in (1,1,3000) do @echo linha-comprida-de-teste-%i-xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx", TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.False(r.TimedOut);
        Assert.Contains("linha-comprida-de-teste-3000", r.Output);
    }

    [Fact]
    public void Run_OnLine_RecebeCadaLinha()
    {
        var lines = new List<string>();
        ExternalTool.Run("cmd.exe", "/c echo a& echo b", TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken, options: new ToolOptions(OnLine: lines.Add));
        Assert.Contains("a", lines);
        Assert.Contains("b", lines);
    }

    [Fact]
    public void Run_PassouDoTempo_EncerraEMarcaTimedOut()
    {
        var sw = Stopwatch.StartNew();
        var r = ExternalTool.Run("ping.exe", "-n 30 127.0.0.1", TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.True(r.TimedOut);
        Assert.Equal(-1, r.ExitCode);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(15), $"demorou {sw.Elapsed}");
    }

    [Fact]
    public async Task RunAsync_Cancelado_EncerraELancaCancelamento()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var sw = Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ExternalTool.RunAsync("ping.exe", "-n 30 127.0.0.1", TimeSpan.FromSeconds(60), cts.Token));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(15), $"demorou {sw.Elapsed}");
    }

    [Fact]
    public async Task RunAsync_JaCancelado_NemInicia()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ExternalTool.RunAsync("cmd.exe", "/c echo x", TimeSpan.FromSeconds(10), cts.Token));
    }

    [Fact]
    public void Resolve_NomeSolto_VaiParaSystem32()
    {
        Assert.Equal(Path.Combine(Environment.SystemDirectory, "netsh.exe"), ExternalTool.Resolve("netsh.exe"));
        Assert.Equal(@"C:\x\winget.exe", ExternalTool.Resolve(@"C:\x\winget.exe"));
    }
}
