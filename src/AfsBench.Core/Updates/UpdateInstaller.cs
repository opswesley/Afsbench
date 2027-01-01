using System.IO.Compression;
using System.Text;

namespace AfsBench.Core.Updates;

/// <summary>Falha ao preparar a atualização; a mensagem já vem em português, pronta para mostrar.</summary>
public sealed class UpdateException(string message) : Exception(message);

/// <summary>Uma atualização por vez no programa inteiro (automática e botão usam a mesma pasta de trabalho e o mesmo fechamento).</summary>
public sealed class UpdateGate
{
    private int busy;
    public bool TryEnter() => Interlocked.CompareExchange(ref busy, 1, 0) == 0;
    public void Release() => Volatile.Write(ref busy, 0);
}

/// <summary>
/// Prepara a atualização por dentro do programa: baixa o .zip da release, extrai numa pasta de trabalho e gera um
/// script que, com o AfsBench fechado, troca os arquivos da pasta atual (com cópia de segurança e volta atrás se falhar)
/// e abre o programa de novo. Os dados do usuário ficam fora da pasta do programa e nunca são tocados.
/// A rede entra por uma função (os testes usam uma falsa). Nada aqui mexe na pasta do programa: quem faz a troca é o script.
/// </summary>
public static class UpdateInstaller
{
    public const string ExeName = "AfsBench.exe";

    /// <summary>Arquivo na pasta do programa enquanto o script troca os arquivos: quem abrir o programa nessa hora sai na hora.</summary>
    public const string SwapMarker = "AfsBench.atualizando";

    /// <summary>Marca (e aviso) deixada na pasta de trabalho quando a troca e a volta falharam: a cópia de segurança não pode ser apagada.</summary>
    public const string KeepBackupMarker = "ATUALIZACAO-FALHOU.txt";

    /// <summary>Marca velha não conta, senão uma troca interrompida impediria o programa de abrir para sempre.</summary>
    public static readonly TimeSpan SwapMarkerLife = TimeSpan.FromMinutes(5);

    public static bool IsSwapInProgress(string appDir, DateTime utcNow)
    {
        try
        {
            var marker = new FileInfo(Path.Combine(appDir, SwapMarker));
            return marker.Exists && (utcNow - marker.LastWriteTimeUtc).Duration() < SwapMarkerLife;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Copia o download; se a conexão ficar muda por <paramref name="idle"/>, desiste com IOException.</summary>
    public static async Task CopyDownloadAsync(Stream source, Stream dest, long total, IProgress<double>? progress, TimeSpan idle, CancellationToken ct)
    {
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var buf = new byte[81920];
        long done = 0;
        try
        {
            while (true)
            {
                stall.CancelAfter(idle);
                var n = await source.ReadAsync(buf, stall.Token).ConfigureAwait(false);
                if (n <= 0) break;
                await dest.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                done += n;
                if (total > 0) progress?.Report((double)done / total);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new IOException("o download parou de responder");
        }
        if (total > 0 && done != total)
            throw new IOException("download incompleto");
    }

    /// <summary>Só o .zip anexado a uma release do repositório do AfsBench, por https.</summary>
    public static bool IsAllowedDownloadUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
        && u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
        && u.AbsolutePath.StartsWith("/" + UpdateChecker.Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase)
        && u.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

    /// <param name="download">(endereço, arquivo de destino, progresso 0..1, cancelamento).</param>
    /// <returns>O caminho do script pronto para rodar (use <see cref="LaunchArguments"/>).</returns>
    public static async Task<string> PrepareAsync(string zipUrl, string appDir, string workRoot, int processId,
        Func<string, string, IProgress<double>?, CancellationToken, Task> download, IProgress<double>? progress, CancellationToken ct = default)
    {
        if (!IsAllowedDownloadUrl(zipUrl))
            throw new UpdateException("O endereço do arquivo da atualização não é do repositório do AfsBench; por segurança não baixei.");
        // Direto na raiz de um disco a troca copiaria o disco inteiro (e "C:" sem barra vale a pasta atual do script).
        var full = Path.GetFullPath(appDir);
        if (Path.TrimEndingDirectorySeparator(full) == Path.TrimEndingDirectorySeparator(Path.GetPathRoot(full)!))
            throw new UpdateException("O AfsBench está direto na raiz de um disco. Coloque-o numa pasta própria para atualizar por aqui.");
        var exe = Path.Combine(appDir, ExeName);
        if (!File.Exists(exe))
            throw new UpdateException("Não achei o AfsBench.exe na pasta do programa, então não dá para atualizar sozinho. Baixe a pasta nova e troque à mão.");

        var work = Path.Combine(workRoot, "AfsBench-atualizacao");
        try
        {
            if (Directory.Exists(work)) Directory.Delete(work, true);
            Directory.CreateDirectory(work);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UpdateException("Não consegui preparar a pasta temporária da atualização.");
        }

        var zip = Path.Combine(work, "novo.zip");
        var staging = Path.Combine(work, "novo");
        try
        {
            await download(zipUrl, zip, progress, ct).ConfigureAwait(false);
            if (!File.Exists(zip) || new FileInfo(zip).Length < 64)
                throw new UpdateException("O download veio vazio. Tente de novo.");
            Extract(zip, staging);
        }
        catch (InvalidDataException)
        {
            throw new UpdateException("O arquivo baixado está incompleto ou danificado. Tente de novo.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            throw new UpdateException("Não consegui baixar ou abrir a atualização. Confira a internet e o espaço em disco.");
        }

        var root = FindAppRoot(staging)
            ?? throw new UpdateException("O arquivo baixado não parece ser o AfsBench (sem AfsBench.exe). Não troquei nada.");
        var script = Path.Combine(work, "atualizar.cmd");
        File.WriteAllText(script, BuildScript(processId, root, appDir, Path.Combine(work, "copia-antiga"), exe, work), new UTF8Encoding(false));
        return script;
    }

    /// <summary>Argumentos do cmd.exe para rodar o script escondido. O /d ignora o AutoRun do registro do usuário.</summary>
    public static string LaunchArguments(string script) => $"/d /c \"\"{script}\"\"";

    /// <summary>O cmd.exe do Windows pelo caminho completo (nunca procurado na pasta do programa ou na atual).</summary>
    public static string CmdPath => Path.Combine(Environment.SystemDirectory, "cmd.exe");

    /// <summary>Extrai o zip recusando qualquer arquivo que tentaria sair da pasta de destino.</summary>
    public static void Extract(string zip, string dest)
    {
        Directory.CreateDirectory(dest);
        var full = Path.GetFullPath(dest).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using var archive = ZipFile.OpenRead(zip);
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            var target = Path.GetFullPath(Path.Combine(dest, name));
            if (!target.StartsWith(full, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("caminho fora da pasta");
            if (name.EndsWith('/')) { Directory.CreateDirectory(target); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
        }
    }

    /// <summary>A pasta que tem o AfsBench.exe: a própria raiz ou a única subpasta dela (o zip leva a pasta "AfsBench").</summary>
    public static string? FindAppRoot(string staging)
    {
        if (File.Exists(Path.Combine(staging, ExeName))) return staging;
        var subs = Directory.GetDirectories(staging);
        return subs.Length == 1 && File.Exists(Path.Combine(subs[0], ExeName)) ? subs[0] : null;
    }

    // No .cmd o % de um caminho precisa ser dobrado, senão some ("100% Jogos" vira "100 Jogos").
    private static string Esc(string p) => p.Replace("%", "%%");

    private static string Sys(string tool) => "\"" + Esc(Path.Combine(Environment.SystemDirectory, tool)) + "\"";

    // Espera o processo antigo sair; depois de "tries" segundos vai para o rótulo :desiste.
    private static void AppendWait(StringBuilder sb, int pid, int tries)
    {
        sb.AppendLine("set /a N=0");
        sb.AppendLine(":espera");
        sb.AppendLine($"{Sys("tasklist.exe")} /FI \"PID eq {pid}\" 2>nul | {Sys("find.exe")} \"{pid}\" >nul");
        sb.AppendLine("if errorlevel 1 goto saiu");
        sb.AppendLine("set /a N+=1");
        sb.AppendLine($"if %N% GEQ {tries} goto desiste");
        sb.AppendLine($"{Sys("ping.exe")} -n 2 127.0.0.1 >nul");
        sb.AppendLine("goto espera");
    }

    public static string BuildScript(int pid, string staging, string appDir, string backup, string exe, string work)
    {
        static string Q(string p) => Esc(p.TrimEnd('\\'));
        const string opts = "/NFL /NDL /NJH /NJS /NP >nul";
        var robocopy = Sys("robocopy.exe");
        var sb = new StringBuilder();
        sb.AppendLine("@echo off");
        sb.AppendLine($"{Sys("chcp.com")} 65001 >nul");
        sb.AppendLine($"set \"APP={Q(appDir)}\"");
        sb.AppendLine($"set \"STG={Q(staging)}\"");
        sb.AppendLine($"set \"BAK={Q(backup)}\"");
        sb.AppendLine($"set \"EXE={Esc(exe)}\"");
        sb.AppendLine($"set \"WORK={Q(work)}\"");
        sb.AppendLine($"set \"TRAVA=%APP%\\{SwapMarker}\"");
        sb.AppendLine("echo atualizando> \"%TRAVA%\"");
        AppendWait(sb, pid, 120);
        sb.AppendLine(":desiste");
        sb.AppendLine("del \"%TRAVA%\" >nul 2>&1");
        sb.AppendLine("exit /b 2");
        sb.AppendLine(":saiu");
        // Marca renovada: a espera pode ter gasto boa parte da validade dela.
        sb.AppendLine("echo atualizando> \"%TRAVA%\"");
        // Copia de segurança, troca e, se a troca falhar (robocopy 8 ou mais), volta tudo como estava.
        sb.AppendLine($"{robocopy} \"%APP%\" \"%BAK%\" /E /R:1 /W:1 /XF {SwapMarker} {opts}");
        sb.AppendLine("if errorlevel 8 goto abrir");
        sb.AppendLine($"{robocopy} \"%STG%\" \"%APP%\" /E /R:3 /W:2 /XF {SwapMarker} {opts}");
        sb.AppendLine("if not errorlevel 8 goto trocou");
        sb.AppendLine($"{robocopy} \"%BAK%\" \"%APP%\" /E /R:3 /W:2 {opts}");
        sb.AppendLine("if not errorlevel 8 goto abrir");
        // Nem a troca nem a volta deram certo: a cópia fica guardada, o usuário é avisado e o programa misturado não abre.
        sb.AppendLine($"set \"AVISO=%WORK%\\{KeepBackupMarker}\"");
        sb.AppendLine("> \"%AVISO%\" echo A atualização do AfsBench falhou e não deu para voltar ao que era.");
        sb.AppendLine(">> \"%AVISO%\" echo A cópia da versão anterior está guardada nesta pasta:");
        sb.AppendLine(">> \"%AVISO%\" echo \"%BAK%\"");
        sb.AppendLine(">> \"%AVISO%\" echo Copie o conteúdo dela para a pasta do programa abaixo, ou baixe o AfsBench de novo:");
        sb.AppendLine(">> \"%AVISO%\" echo \"%APP%\"");
        sb.AppendLine($"copy /y \"%AVISO%\" \"%APP%\\{KeepBackupMarker}\" >nul 2>&1");
        sb.AppendLine("del \"%TRAVA%\" >nul 2>&1");
        sb.AppendLine($"start \"\" {Sys("notepad.exe")} \"%AVISO%\"");
        sb.AppendLine("exit /b 3");
        // Trocou: o aviso de uma falha antiga deixado na pasta do programa não vale mais.
        sb.AppendLine(":trocou");
        sb.AppendLine($"del \"%APP%\\{KeepBackupMarker}\" >nul 2>&1");
        sb.AppendLine(":abrir");
        sb.AppendLine("del \"%TRAVA%\" >nul 2>&1");
        sb.AppendLine("if exist \"%EXE%\" start \"\" /d \"%APP%\" \"%EXE%\"");
        sb.AppendLine($"{Sys("ping.exe")} -n 4 127.0.0.1 >nul");
        sb.AppendLine("rmdir /s /q \"%WORK%\" >nul 2>&1");
        return sb.ToString();
    }

    /// <summary>Script do "Reiniciar agora": espera este AfsBench sair (até uns 2 minutos) e abre de novo.</summary>
    public static string BuildRestartScript(int pid, string exe)
    {
        var sb = new StringBuilder();
        sb.AppendLine("@echo off");
        sb.AppendLine($"{Sys("chcp.com")} 65001 >nul");
        sb.AppendLine($"set \"EXE={Esc(exe)}\"");
        AppendWait(sb, pid, 120);
        sb.AppendLine(":desiste");
        sb.AppendLine(":saiu");
        // /d: o programa reaberto não pode herdar a System32 como pasta atual.
        sb.AppendLine($"start \"\" /d \"{Esc(Path.GetDirectoryName(exe)!)}\" \"%EXE%\"");
        return sb.ToString();
    }
}
