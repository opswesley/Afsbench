using System.Net;
using System.Net.Sockets;
using AfsBench.Core.Ai;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Network;
using AfsBench.Core.Optimization;
using AfsBench.Core.Storage;
using AfsBench.Core.Updates;

namespace AfsBench.Core.Tests;

/// <summary>Achados do QA no Core (docs/QA.md).</summary>
public sealed class QaCoreFixesTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "afsbench-qa-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, true);
    }

    [Fact]
    public void SessaoComCamposNulos_FicaNoDisco_MasNaoEntraNoHistorico()
    {
        var store = new GameStore(new AppPaths(root));
        Directory.CreateDirectory(store.SessionsDir);
        var file = Path.Combine(store.SessionsDir, "ruim.json");
        File.WriteAllText(file, """{"Id":"ruim","Game":null,"Fps":null}""");

        Assert.Empty(store.LoadSessions());
        Assert.True(File.Exists(file));
    }

    [Fact]
    public async Task Dns_RespostaRecusada_ContaComoFalha()
    {
        using var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)server.Client.LocalEndPoint!).Port;
        var reply = Task.Run(async () =>
        {
            var q = await server.ReceiveAsync();
            var answer = q.Buffer.ToArray();
            answer[2] = 0x81;
            answer[3] = 0x85; // REFUSED
            await server.SendAsync(answer, q.RemoteEndPoint);
        });

        Assert.Null(await DnsBenchmark.QueryAsync(IPAddress.Loopback, "discord.com", CancellationToken.None, port));
        await reply;
    }

    [Theory]
    [InlineData("""{"tag_name":"1.2"}""", UpdateState.UpToDate)]
    [InlineData("""{"tag_name":123}""", UpdateState.Failed)]
    [InlineData("[]", UpdateState.Failed)]
    public async Task Atualizacao_RespostasEstranhas(string json, UpdateState expected)
    {
        var r = await UpdateChecker.CheckAsync((_, _) => Task.FromResult<string?>(json), new Version(1, 2, 0));
        Assert.Equal(expected, r.State);
    }

    [Fact]
    public void RespostaCortada_NaoPerdeNemParteOMarcadorDeAcao()
    {
        var text = new string('a', AiClient.MaxAnswerChars - 4) + "[[acao:instalar_7zip]]";

        var cut = AiClient.Limit(text);

        Assert.EndsWith("...\n[[acao:instalar_7zip]]", cut);
        Assert.Equal(cut.IndexOf("[[", StringComparison.Ordinal), cut.LastIndexOf("[[", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 3050", 8, PcAdvisor.PortGpu.Ok)]
    [InlineData("NVIDIA GeForce RTX 3050", 6, PcAdvisor.PortGpu.Marginal)]
    [InlineData("NVIDIA GeForce RTX 4050 Laptop GPU", 6, PcAdvisor.PortGpu.Marginal)]
    [InlineData("NVIDIA GeForce RTX 4060", 8, PcAdvisor.PortGpu.Ok)]
    [InlineData("NVIDIA GeForce RTX 4060", 4, PcAdvisor.PortGpu.Ok)] // 4 GB é o teto do WMI: não confiável
    public void Placa_UsaAVramLida(string name, int gb, PcAdvisor.PortGpu expected) =>
        Assert.Equal(expected, PcAdvisor.ClassOf(new GpuInfo(name, null, (long)gb << 30, null, null)));

    [Theory]
    [InlineData("javaw.exe", true)]
    [InlineData("python3.12.exe", true)]
    [InlineData("eac_launcher.exe", true)]
    [InlineData("Eacalibur.exe", false)]
    [InlineData("Javelin.exe", false)]
    public void ExecutaveisIgnorados(string exe, bool expected) => Assert.Equal(expected, GameFolderScanner.IsIgnoredExe(exe));

    [Fact]
    public void JogoComOriginNoNome_NaoEDescartado()
    {
        var picked = UninstallGames.Pick([
            new UninstallEntry("Dragon Age: Origins", "Electronic Arts", @"D:\EA\DAO"),
            new UninstallEntry("Origin", "Electronic Arts", @"C:\Origin")]).ToList();
        Assert.Equal("Dragon Age: Origins", Assert.Single(picked).Name);
    }

    [Fact]
    public void ModoJogo_AjusteDesconhecido_ContinuaAnotado()
    {
        var store = new OptimizationJournalStore(new AppPaths(root));
        store.Save(new OptimizationJournal(DateTimeOffset.UnixEpoch, [new JournalEntry("de-versao-nova", "original")], []));

        new OptimizationSession(store, [], null!, TimeProvider.System).Restore();

        Assert.Equal("original", Assert.Single(store.Load()!.Tweaks).Original);
    }

    [Fact]
    public void PerfilDaPlaca_MinimoMaiorQueMaximo_NaoLanca() =>
        Assert.Equal(100u, GpuProfiles.Plan(GpuProfileKind.Economico, new GpuLimits(120_000, 100, 110, 2000)).PowerMw);
}
