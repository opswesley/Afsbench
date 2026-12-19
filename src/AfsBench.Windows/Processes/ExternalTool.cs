using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace AfsBench.Windows.Processes;

/// <summary>Resultado de um programa externo. <see cref="TimedOut"/>: passou do tempo e foi encerrado (o código vira -1).</summary>
public readonly record struct ToolResult(int ExitCode, string Output, bool TimedOut);

/// <summary>Ajustes de <see cref="ExternalTool"/>.</summary>
/// <param name="KillTree">Ao parar ou passar do tempo, encerra também os programas filhos (padrão). false: só o próprio programa.</param>
/// <param name="Encoding">Codificação da saída; nulo usa a do Windows.</param>
/// <param name="OnLine">Chamado a cada linha da saída normal, à medida que chega (progresso).</param>
public sealed record ToolOptions(bool KillTree = true, Encoding? Encoding = null, Action<string>? OnLine = null);

/// <summary>
/// Único jeito de rodar um programa do Windows (netsh, pnputil, powershell, winget...) e juntar o que ele escreve:
/// caminho completo (nunca pelo PATH), saída e erro lidos à parte enquanto espera (lidos depois, um programa cheio de
/// saída trava), limite de tempo e encerramento do programa quando passa ou é cancelado.
/// </summary>
public static class ExternalTool
{
    // Depois que o programa sai (ou é encerrado), quanto esperar a saída que ainda estiver chegando.
    private static readonly TimeSpan ReadGrace = TimeSpan.FromSeconds(2);

    /// <summary>Roda e espera. Cancelar encerra o programa e lança <see cref="OperationCanceledException"/>.</summary>
    public static ToolResult Run(string exe, string args, TimeSpan timeout, CancellationToken ct = default, ToolOptions? options = null) =>
        RunAsync(exe, args, timeout, ct, options).GetAwaiter().GetResult();

    /// <summary>Igual a <see cref="Run(string, string, TimeSpan, CancellationToken, ToolOptions?)"/>, com os argumentos já separados (sem aspas à mão).</summary>
    public static ToolResult Run(string exe, IEnumerable<string> args, TimeSpan timeout, CancellationToken ct = default, ToolOptions? options = null) =>
        RunAsync(exe, args, timeout, ct, options).GetAwaiter().GetResult();

    public static Task<ToolResult> RunAsync(string exe, string args, TimeSpan timeout, CancellationToken ct = default, ToolOptions? options = null) =>
        RunCoreAsync(exe, args, null, timeout, ct, options ?? new ToolOptions());

    public static Task<ToolResult> RunAsync(string exe, IEnumerable<string> args, TimeSpan timeout, CancellationToken ct = default, ToolOptions? options = null) =>
        RunCoreAsync(exe, null, args, timeout, ct, options ?? new ToolOptions());

    /// <summary>Nome solto (netsh.exe) ou relativo vira o caminho dentro de System32; caminho completo fica como está.</summary>
    public static string Resolve(string exe) =>
        Path.IsPathRooted(exe) ? exe : Path.Combine(Environment.SystemDirectory, exe);

    private static async Task<ToolResult> RunCoreAsync(string exe, string? args, IEnumerable<string>? argList, TimeSpan timeout, CancellationToken ct, ToolOptions options)
    {
        ct.ThrowIfCancellationRequested();
        var psi = new ProcessStartInfo(Resolve(exe))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        if (args is not null)
            psi.Arguments = args;
        else
            foreach (var a in argList!)
                psi.ArgumentList.Add(a);
        if (options.Encoding is { } enc)
        {
            psi.StandardOutputEncoding = enc;
            psi.StandardErrorEncoding = enc;
        }

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Não foi possível iniciar " + Path.GetFileName(exe) + ".");
        using var readCts = new CancellationTokenSource();
        var outText = new StringBuilder();
        var errText = new StringBuilder();
        var reads = Task.WhenAll(
            Pump(p.StandardOutput, outText, options.OnLine, readCts.Token),
            Pump(p.StandardError, errText, null, readCts.Token));

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeout);
        var timedOut = false;
        try
        {
            await p.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await KillAsync(p, options.KillTree).ConfigureAwait(false);
            if (ct.IsCancellationRequested)
            {
                readCts.Cancel();
                throw;
            }
            timedOut = true;
        }

        // Um filho que herdou o cano pode segurar a saída aberta: espera um pouco e segue com o que chegou.
        await Task.WhenAny(reads, Task.Delay(ReadGrace)).ConfigureAwait(false);
        readCts.Cancel();
        lock (outText)
            lock (errText)
                return new ToolResult(timedOut ? -1 : p.ExitCode, outText.ToString() + errText, timedOut);
    }

    private static async Task Pump(StreamReader reader, StringBuilder text, Action<string>? onLine, CancellationToken ct)
    {
        var buffer = new char[4096];
        var line = new StringBuilder();
        // Erro de quem recebe a linha não pode parar a leitura: o programa travaria com o cano cheio.
        void Line(string value)
        {
            try { onLine!(value); }
            catch (Exception) { }
        }
        try
        {
            int n;
            while ((n = await reader.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false)) > 0)
            {
                lock (text)
                    text.Append(buffer, 0, n);
                if (onLine is null)
                    continue;
                for (var i = 0; i < n; i++)
                {
                    if (buffer[i] == '\n')
                    {
                        Line(line.ToString().TrimEnd('\r'));
                        line.Clear();
                    }
                    else
                        line.Append(buffer[i]);
                }
            }
            if (onLine is not null && line.Length > 0)
                Line(line.ToString().TrimEnd('\r'));
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException) { }
    }

    private static async Task KillAsync(Process p, bool tree)
    {
        try { p.Kill(entireProcessTree: tree); }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException) { return; } // já tinha saído
        try
        {
            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await p.WaitForExitAsync(wait.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or Win32Exception) { }
    }
}
