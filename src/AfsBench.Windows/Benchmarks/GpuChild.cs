using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using AfsBench.Core.Benchmarks;

namespace AfsBench.Windows.Benchmarks;

/// <summary>Resposta do processo do teste de GPU (uma linha JSON na saída).</summary>
public sealed record GpuChildReply(double? Score, Dictionary<string, double>? Details, string? Adapter, string? Error);

[JsonSerializable(typeof(GpuChildReply))]
internal sealed partial class GpuChildJsonContext : JsonSerializerContext;

/// <summary>
/// Os testes de GPU rodam num processo à parte (o próprio AfsBench.exe com <see cref="Flag"/>): se o DirectX, o
/// compilador de shader ou o driver derrubarem o teste, a interface continua aberta e mostra o motivo. A guarda de
/// segurança encerra o processo na hora. Lado de dentro: <see cref="RunChild"/>; lado de fora: <see cref="GpuChildEngine"/>.
/// </summary>
public static class GpuChild
{
    public const string Flag = "--teste-gpu";
    public const string Scene = "cena", Raytrace = "rt", Check = "checar";

    /// <summary>Resposta do filho quando a pessoa fecha a janela do teste (ou aperta Esc).</summary>
    public const string Cancelled = "cancelado";

    /// <summary>Resposta com erro vira exceção; teste fechado pela pessoa é parada, não falha.</summary>
    public static void ThrowIfFailed(GpuChildReply reply)
    {
        if (reply.Error == Cancelled)
            throw new OperationCanceledException();
        if (reply.Error is { } error)
            throw new InvalidOperationException(error);
    }

    /// <summary>
    /// Dentro do processo filho: <c>--teste-gpu cena|rt checar|segundos [placa]</c>. Escreve uma linha JSON e sai.
    /// Fechar a entrada padrão (o AfsBench pediu para parar) cancela a passada.
    /// </summary>
    public static int RunChild(string[] args)
    {
        GpuChildReply reply;
        try
        {
            if (args.Length < 3 || args[1] is not (Scene or Raytrace))
                throw new ArgumentException("Uso: --teste-gpu cena|rt checar|segundos [placa]");
            // A placa escolhida (no notebook com duas placas, a dedicada); sem nome, a de mais memória.
            var adapter = args.Length > 3 && args[3].Length > 0 ? args[3] : null;
            IBenchmarkEngine engine = args[1] == Scene ? new GpuSceneEngine(adapter) : new GpuRaytraceEngine(adapter);
            if (args[2] == Check)
                reply = new GpuChildReply(null, null, null, engine.Prepare(CancellationToken.None));
            else
            {
                using var cts = new CancellationTokenSource();
                // O pai fecha a entrada padrão para pedir a parada (sem sinal de console num programa de janela).
                new Thread(() =>
                {
                    try { Console.In.ReadToEnd(); }
                    catch (IOException) { }
                    cts.Cancel();
                }) { IsBackground = true }.Start();
                var pass = engine.RunPass(TimeSpan.FromSeconds(double.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture)), cts.Token);
                reply = new GpuChildReply(pass.Score, pass.Details?.ToDictionary(), engine.Adapter, null);
            }
        }
        catch (OperationCanceledException)
        {
            reply = new GpuChildReply(null, null, null, Cancelled);
        }
        catch (Exception ex)
        {
            reply = new GpuChildReply(null, null, null, ex.Message);
        }
        // Sempre em UTF-8 (o pai lê em UTF-8): na página de código do console os acentos das mensagens chegavam quebrados.
        using (var stdout = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false)))
        {
            stdout.WriteLine(JsonSerializer.Serialize(reply, GpuChildJsonContext.Default.GpuChildReply));
            stdout.Flush();
        }
        return reply.Error is null ? 0 : 1;
    }

    /// <summary>Lê a última linha JSON da saída do filho; null se ele morreu sem responder.</summary>
    public static GpuChildReply? Parse(string stdout)
    {
        foreach (var line in stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Reverse())
        {
            try
            {
                if (line.StartsWith('{') && JsonSerializer.Deserialize(line, GpuChildJsonContext.Default.GpuChildReply) is { } r)
                    return r;
            }
            catch (JsonException) { }
        }
        return null;
    }
}

/// <summary>Lado do AfsBench: cada passada abre o processo do teste de GPU e espera a resposta.</summary>
/// <param name="adapterName">Placa que o teste deve usar (a mesma que a proteção vigia); null = a de mais memória.</param>
public sealed class GpuChildEngine(string kind, string exePath, string? adapterName = null) : IBenchmarkEngine
{
    /// <summary>Tempo para o filho parar sozinho depois do pedido; passou disso, é encerrado.</summary>
    private static readonly TimeSpan StopGrace = TimeSpan.FromSeconds(3);

    public string? Adapter { get; private set; }

    public string? Prepare(CancellationToken ct)
    {
        if (kind != GpuChild.Raytrace)
            return null;
        var reply = Run(GpuChild.Check, ct, TimeSpan.FromSeconds(60));
        return reply.Error;
    }

    public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct)
    {
        var reply = Run(duration.TotalSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), ct, duration + TimeSpan.FromSeconds(90));
        GpuChild.ThrowIfFailed(reply);
        Adapter = reply.Adapter ?? Adapter;
        return new BenchmarkPass(reply.Score ?? 0, reply.Details);
    }

    private GpuChildReply Run(string what, CancellationToken ct, TimeSpan timeout)
    {
        var psi = new ProcessStartInfo(exePath)
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        foreach (var a in new[] { GpuChild.Flag, kind, what, adapterName ?? "" })
            psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Não foi possível abrir o teste de GPU.");
        var output = p.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var cancelled = false;
        // O pedido de parar roda à parte: quem apertou Parar (a janela) não fica congelada até 3 s esperando o filho.
        using (ct.Register(() =>
        {
            cancelled = true;
            _ = Task.Run(() => Stop(p));
        }))
        {
            if (!p.WaitForExit(timeout))
            {
                Stop(p);
                throw new InvalidOperationException("O teste de GPU parou de responder e foi encerrado.");
            }
        }
        if (cancelled)
            throw new OperationCanceledException(ct);
        var reply = GpuChild.Parse(output.GetAwaiter().GetResult());
        return reply ?? throw new InvalidOperationException(
            $"O teste de GPU fechou sozinho sem resposta (código {p.ExitCode}). Pode ser o driver de vídeo; atualizar o driver costuma resolver.");
    }

    /// <summary>Pede para parar (fecha a entrada padrão) e encerra se não parar em 3 s.</summary>
    private static void Stop(Process p)
    {
        try
        {
            p.StandardInput.Close();
            if (!p.WaitForExit(StopGrace))
                p.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or ObjectDisposedException) { /* já saiu */ }
    }

    public void Dispose() { }
}
