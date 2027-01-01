using System.Diagnostics;
using System.IO.Compression;
using AfsBench.Core.Updates;

namespace AfsBench.Core.Tests.Updates;

public class UpdateInstallerTests : IDisposable
{
    private readonly string _raiz = Path.Combine(Path.GetTempPath(), "afs-upd-" + Guid.NewGuid().ToString("N"));
    private const string Url = "https://github.com/opswesley/Afsbench/releases/download/v0.0.5-beta/AfsBench-0.0.5-beta.zip";

    public UpdateInstallerTests() => Directory.CreateDirectory(_raiz);
    public void Dispose() { try { Directory.Delete(_raiz, true); } catch (IOException) { } }

    private string CriaZip(string nome, params (string caminho, string texto)[] arquivos)
    {
        var zip = Path.Combine(_raiz, nome);
        using var z = ZipFile.Open(zip, ZipArchiveMode.Create);
        foreach (var (c, t) in arquivos)
        {
            using var w = new StreamWriter(z.CreateEntry(c).Open());
            w.Write(t.PadRight(2048, ' '));
        }
        return zip;
    }

    private static Func<string, string, IProgress<double>?, CancellationToken, Task> Baixa(string zipPronto) =>
        (_, destino, p, _) => { File.Copy(zipPronto, destino, true); p?.Report(1); return Task.CompletedTask; };

    [Theory]
    [InlineData("https://github.com/opswesley/Afsbench/releases/download/v1/a.zip", true)]
    [InlineData("https://github.com/opswesley/AfsBench/releases/download/v1/A.ZIP", true)]
    [InlineData("http://github.com/opswesley/Afsbench/releases/download/v1/a.zip", false)]
    [InlineData("https://evil.com/opswesley/Afsbench/releases/download/v1/a.zip", false)]
    [InlineData("https://github.com/outro/repo/releases/download/v1/a.zip", false)]
    [InlineData("https://github.com/opswesley/Afsbench/releases/download/v1/a.exe", false)]
    [InlineData(null, false)]
    public void SoOZipDaReleaseDoRepositorioEPermitido(string? url, bool esperado) =>
        Assert.Equal(esperado, UpdateInstaller.IsAllowedDownloadUrl(url));

    [Fact]
    public async Task ZipComPastaAfsBench_ViraScriptEPastaExtraida()
    {
        var app = Path.Combine(_raiz, "app"); Directory.CreateDirectory(app); File.WriteAllText(Path.Combine(app, "AfsBench.exe"), "velho");
        var zip = CriaZip("ok.zip", ("AfsBench/AfsBench.exe", "novo"), ("AfsBench/dados/a.txt", "a"));
        var script = await UpdateInstaller.PrepareAsync(Url, app, _raiz, 4242, Baixa(zip), null);
        Assert.True(File.Exists(script));
        var texto = File.ReadAllText(script);
        Assert.Contains("PID eq 4242", texto);
        Assert.Contains(app, texto);
        Assert.Equal("velho", File.ReadAllText(Path.Combine(app, "AfsBench.exe")));   // preparar não mexe na pasta do programa
    }

    [Fact]
    public async Task ZipComCaminhoQueFogeDaPasta_ERecusado()
    {
        var app = Path.Combine(_raiz, "app"); Directory.CreateDirectory(app); File.WriteAllText(Path.Combine(app, "AfsBench.exe"), "x");
        var zip = CriaZip("mau.zip", ("../fora.txt", "x"), ("AfsBench.exe", "x"));
        var ex = await Assert.ThrowsAsync<UpdateException>(() => UpdateInstaller.PrepareAsync(Url, app, _raiz, 1, Baixa(zip), null));
        Assert.Contains("danificado", ex.Message);
        Assert.False(File.Exists(Path.Combine(_raiz, "fora.txt")));
    }

    [Fact]
    public async Task ZipSemExe_EEnderecoDeFora_NaoPreparam()
    {
        var app = Path.Combine(_raiz, "app"); Directory.CreateDirectory(app); File.WriteAllText(Path.Combine(app, "AfsBench.exe"), "x");
        var semExe = CriaZip("sem.zip", ("AfsBench/leia.txt", "x"));
        await Assert.ThrowsAsync<UpdateException>(() => UpdateInstaller.PrepareAsync(Url, app, _raiz, 1, Baixa(semExe), null));
        await Assert.ThrowsAsync<UpdateException>(() => UpdateInstaller.PrepareAsync("https://evil.com/a.zip", app, _raiz, 1, Baixa(semExe), null));
        var lixo = Path.Combine(_raiz, "lixo.zip"); File.WriteAllBytes(lixo, new byte[5000]);
        await Assert.ThrowsAsync<UpdateException>(() => UpdateInstaller.PrepareAsync(Url, app, _raiz, 1, Baixa(lixo), null));
    }

    [Fact]
    public async Task ScriptDeTroca_SubstituiArquivos_MantemOsExtras_EReabre()
    {
        if (!OperatingSystem.IsWindows()) return;
        var app = Path.Combine(_raiz, "app ç"); Directory.CreateDirectory(app);
        var marca = Path.Combine(_raiz, "reaberto.txt");
        File.WriteAllText(Path.Combine(app, "AfsBench.exe"), "velho");
        File.WriteAllText(Path.Combine(app, "config-do-usuario.txt"), "meu");
        // "AfsBench.exe" falso do zip: um .cmd não serve como .exe, então o teste troca o EXE do script por um .cmd que deixa uma marca.
        var zip = CriaZip("t.zip", ("AfsBench/AfsBench.exe", "novo"), ("AfsBench/nova.txt", "nova"));
        var script = await UpdateInstaller.PrepareAsync(Url, app, _raiz, 99999999, Baixa(zip), null);
        var abre = Path.Combine(_raiz, "abre.cmd");
        File.WriteAllText(abre, $"@echo reaberto> \"{marca}\"\r\nexit\r\n");
        File.WriteAllText(script, File.ReadAllText(script).Replace($"set \"EXE={Path.Combine(app, "AfsBench.exe")}\"", $"set \"EXE={abre}\""));

        using var p = Process.Start(new ProcessStartInfo("cmd.exe", UpdateInstaller.LaunchArguments(script)) { CreateNoWindow = true, UseShellExecute = false })!;
        Assert.True(p.WaitForExit(60000));
        Assert.StartsWith("novo", File.ReadAllText(Path.Combine(app, "AfsBench.exe")));
        Assert.StartsWith("nova", File.ReadAllText(Path.Combine(app, "nova.txt")));
        Assert.Equal("meu", File.ReadAllText(Path.Combine(app, "config-do-usuario.txt")));
        for (var i = 0; i < 40 && !File.Exists(marca); i++) await Task.Delay(250);
        Assert.True(File.Exists(marca), "o script deveria abrir o programa de novo");
    }

    private async Task<(string App, string Script)> Preparar(string pasta)
    {
        var app = Path.Combine(_raiz, pasta); Directory.CreateDirectory(app);
        File.WriteAllText(Path.Combine(app, "AfsBench.exe"), "velho");
        var zip = CriaZip("p" + Guid.NewGuid().ToString("N") + ".zip", ("AfsBench/AfsBench.exe", "novo"));
        var work = Path.Combine(_raiz, "trabalho"); Directory.CreateDirectory(work);
        return (app, await UpdateInstaller.PrepareAsync(Url, app, work, 99999999, Baixa(zip), null));
    }

    private static void Rodar(string script)
    {
        using var p = Process.Start(new ProcessStartInfo(UpdateInstaller.CmdPath, UpdateInstaller.LaunchArguments(script)) { CreateNoWindow = true, UseShellExecute = false })!;
        Assert.True(p.WaitForExit(60000));
    }

    [Fact]
    public async Task ScriptDeTroca_PastaComPorCento_Funciona()
    {
        if (!OperatingSystem.IsWindows()) return;
        var (app, script) = await Preparar("100% Jogos %TEMP%");
        File.WriteAllText(Path.Combine(app, UpdateInstaller.KeepBackupMarker), "falha antiga");
        // Não abre o "AfsBench.exe" falso no fim.
        File.WriteAllLines(script, File.ReadAllLines(script).Where(l => !l.StartsWith("if exist \"%EXE%\"", StringComparison.Ordinal)));
        Rodar(script);
        Assert.StartsWith("novo", File.ReadAllText(Path.Combine(app, "AfsBench.exe")));
        Assert.False(File.Exists(Path.Combine(app, UpdateInstaller.SwapMarker)));
        Assert.False(File.Exists(Path.Combine(app, UpdateInstaller.KeepBackupMarker)));
    }

    [Fact]
    public async Task ScriptDeTroca_SeATrocaEAVoltaFalham_GuardaACopia_AvisaENaoAbre()
    {
        if (!OperatingSystem.IsWindows()) return;
        var (app, script) = await Preparar("app");
        var linhas = File.ReadAllLines(script)
            // O bloco de notas não abre no teste.
            .Where(l => !l.Contains("notepad.exe", StringComparison.Ordinal))
            // Origem que não existe: o robocopy devolve erro na troca e na volta.
            .Select(l => l.Replace("\"%STG%\" \"%APP%\"", "\"%STG%\\nada\" \"%APP%\"").Replace("\"%BAK%\" \"%APP%\"", "\"%BAK%\\nada\" \"%APP%\""))
            .ToList();
        File.WriteAllLines(script, linhas);
        Rodar(script);
        var work = Path.GetDirectoryName(script)!;
        Assert.True(File.Exists(Path.Combine(work, "copia-antiga", "AfsBench.exe")), "a cópia de segurança tem que ficar");
        Assert.Contains("copia-antiga", File.ReadAllText(Path.Combine(work, UpdateInstaller.KeepBackupMarker)));
        Assert.True(File.Exists(Path.Combine(app, UpdateInstaller.KeepBackupMarker)));
        Assert.False(File.Exists(Path.Combine(app, UpdateInstaller.SwapMarker)));
    }

    [Fact]
    public async Task ScriptDeTroca_UsaOsProgramasDoWindowsPeloCaminhoCompleto()
    {
        var (_, script) = await Preparar("app");
        var texto = File.ReadAllText(script);
        foreach (var nome in new[] { "robocopy.exe", "tasklist.exe", "find.exe", "ping.exe", "notepad.exe" })
            Assert.Contains("\"" + Path.Combine(Environment.SystemDirectory, nome) + "\"", texto);
        Assert.StartsWith("/d /c ", UpdateInstaller.LaunchArguments(script));
    }

    [Fact]
    public void ScriptDeReinicio_EsperaOProcessoSair_EAbre()
    {
        if (!OperatingSystem.IsWindows()) return;
        var pasta = Path.Combine(_raiz, "50% novo"); Directory.CreateDirectory(pasta);
        var marca = Path.Combine(_raiz, "abriu.txt");
        var abre = Path.Combine(pasta, "abre.cmd");
        File.WriteAllText(abre, $"@echo abriu> \"{marca}\"\r\nexit\r\n");
        // Um processo de verdade que demora uns 3 s para sair: o script só pode abrir depois.
        using var antigo = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), "-n 4 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        var script = Path.Combine(_raiz, "reiniciar.cmd");
        var texto = UpdateInstaller.BuildRestartScript(antigo.Id, abre);
        Assert.Contains("start \"\" /d \"" + pasta.Replace("%", "%%") + "\"", texto);
        // Janela minimizada: o teste não pisca um console na tela.
        File.WriteAllText(script, texto.Replace("start \"\" ", "start \"\" /min "));
        Rodar(script);
        Assert.True(antigo.HasExited);
        for (var i = 0; i < 40 && !File.Exists(marca); i++) Thread.Sleep(250);
        Assert.True(File.Exists(marca));
    }

    [Fact]
    public void MarcaDeTroca_SoValeEnquantoERecente()
    {
        var agora = DateTime.UtcNow;
        Assert.False(UpdateInstaller.IsSwapInProgress(_raiz, agora));
        File.WriteAllText(Path.Combine(_raiz, UpdateInstaller.SwapMarker), "x");
        Assert.True(UpdateInstaller.IsSwapInProgress(_raiz, agora));
        Assert.False(UpdateInstaller.IsSwapInProgress(_raiz, agora.AddMinutes(30)));
    }

    private sealed class Mudo : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            await Task.Delay(Timeout.Infinite, ct);
            return 0;
        }
    }

    [Fact]
    public async Task DownloadQueParaDeResponder_Desiste()
    {
        var ex = await Assert.ThrowsAsync<IOException>(() => UpdateInstaller.CopyDownloadAsync(new Mudo(), new MemoryStream(), 10, null,
            TimeSpan.FromMilliseconds(100), CancellationToken.None));
        Assert.Contains("parou", ex.Message);
    }

    [Fact]
    public void SoUmaAtualizacaoPorVez()
    {
        var trava = new UpdateGate();
        Assert.True(trava.TryEnter());
        Assert.False(trava.TryEnter());
        trava.Release();
        Assert.True(trava.TryEnter());
    }

    [Fact]
    public void AposTresFalhas_NaoTentaSozinhoAMesmaVersao()
    {
        var agora = DateTimeOffset.UtcNow;
        var s = new AfsBench.Core.Settings.AppSettings().WithUpdateFailure("1", agora).WithUpdateFailure("1", agora);
        Assert.False(s.AutoUpdateGivenUp("1", agora));
        s = s.WithUpdateFailure("1", agora);
        Assert.True(s.AutoUpdateGivenUp("1", agora));
        Assert.False(s.AutoUpdateGivenUp("2", agora));
        Assert.False(s.AutoUpdateGivenUp("1", agora.AddDays(4)));
        Assert.Equal(1, s.WithUpdateFailure("2", agora).FailedUpdateCount);
    }

    [Fact]
    public async Task ProgramaNaRaizDoDisco_NaoPrepara()
    {
        var raiz = Path.GetPathRoot(_raiz)!;
        var ex = await Assert.ThrowsAsync<UpdateException>(() => UpdateInstaller.PrepareAsync(Url, raiz, _raiz, 1, Baixa("nao-usado"), null));
        Assert.Contains("raiz", ex.Message);
    }
}
