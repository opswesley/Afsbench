using System.IO.Compression;
using System.Text;

namespace AfsBench.Core.Updates;

/// <summary>Falha ao preparar a atualização; a mensagem já vem em português, pronta para mostrar.</summary>
public sealed class UpdateException(string message) : Exception(message);

/// <summary>
/// Prepara a atualização por dentro do programa: baixa o .zip da release, extrai numa pasta de trabalho e gera um
/// script que, com o AfsBench fechado, troca os arquivos da pasta atual (com cópia de segurança e volta atrás se falhar)
/// e abre o programa de novo. Os dados do usuário ficam fora da pasta do programa e nunca são tocados.
/// A rede entra por uma função (os testes usam uma falsa). Nada aqui mexe na pasta do programa: quem faz a troca é o script.
/// </summary>
public static class UpdateInstaller
{
    public const string ExeName = "AfsBench.exe";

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

    /// <summary>Argumentos do cmd.exe para rodar o script escondido.</summary>
    public static string LaunchArguments(string script) => $"/c \"\"{script}\"\"";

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

    public static string BuildScript(int pid, string staging, string appDir, string backup, string exe, string work)
    {
        static string Q(string p) => p.TrimEnd('\\');
        var sb = new StringBuilder();
        sb.AppendLine("@echo off");
        sb.AppendLine("chcp 65001 >nul");
        sb.AppendLine($"set \"APP={Q(appDir)}\"");
        sb.AppendLine($"set \"STG={Q(staging)}\"");
        sb.AppendLine($"set \"BAK={Q(backup)}\"");
        sb.AppendLine($"set \"EXE={exe}\"");
        sb.AppendLine($"set \"WORK={Q(work)}\"");
        sb.AppendLine("set /a N=0");
        sb.AppendLine(":espera");
        sb.AppendLine($"tasklist /FI \"PID eq {pid}\" 2>nul | find \"{pid}\" >nul");
        sb.AppendLine("if not errorlevel 1 (");
        sb.AppendLine("  set /a N+=1");
        sb.AppendLine("  if %N% GEQ 60 exit /b 2");
        sb.AppendLine("  ping -n 2 127.0.0.1 >nul");
        sb.AppendLine("  goto espera");
        sb.AppendLine(")");
        // Copia de segurança, troca e, se a troca falhar (robocopy 8 ou mais), volta tudo como estava.
        sb.AppendLine("robocopy \"%APP%\" \"%BAK%\" /E /R:1 /W:1 /NFL /NDL /NJH /NJS /NP >nul");
        sb.AppendLine("if errorlevel 8 goto abrir");
        sb.AppendLine("robocopy \"%STG%\" \"%APP%\" /E /R:3 /W:2 /NFL /NDL /NJH /NJS /NP >nul");
        sb.AppendLine("if errorlevel 8 robocopy \"%BAK%\" \"%APP%\" /E /R:3 /W:2 /NFL /NDL /NJH /NJS /NP >nul");
        sb.AppendLine(":abrir");
        sb.AppendLine("start \"\" \"%EXE%\"");
        sb.AppendLine("ping -n 4 127.0.0.1 >nul");
        sb.AppendLine("rmdir /s /q \"%WORK%\" >nul 2>&1");
        return sb.ToString();
    }
}
