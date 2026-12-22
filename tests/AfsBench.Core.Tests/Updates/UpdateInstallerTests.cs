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
}
