using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace AfsBench.Core.Network;

/// <summary>Um servidor de DNS público (dois endereços: principal e reserva).</summary>
public sealed record DnsProvider(string Name, string Primary, string Secondary, string Description);

/// <summary>Resultado do teste de um DNS: tempo médio das respostas e quantas falharam.</summary>
public sealed record DnsTestResult(DnsProvider Provider, double? AverageMs, int Failed, int Total)
{
    public bool Works => AverageMs is not null && Failed * 2 < Total;
}

public static class DnsProviders
{
    public static IReadOnlyList<DnsProvider> All { get; } =
    [
        new("Cloudflare", "1.1.1.1", "1.0.0.1", "Costuma ser o mais rápido no Brasil. Não vende dados de navegação."),
        new("Google", "8.8.8.8", "8.8.4.4", "Muito estável, servidores em São Paulo."),
        new("Quad9", "9.9.9.9", "149.112.112.112", "Bloqueia sites de golpe e vírus conhecidos."),
        new("OpenDNS (Cisco)", "208.67.222.222", "208.67.220.220", "Antigo e estável."),
        new("AdGuard", "94.140.14.14", "94.140.15.15", "Bloqueia propagandas e rastreadores em todos os programas."),
        new("Cloudflare Família", "1.1.1.3", "1.0.0.3", "Igual ao Cloudflare, mas bloqueia vírus e conteúdo adulto."),
        new("Comodo", "8.26.56.26", "8.20.247.20", "Bloqueia sites perigosos."),
    ];

    /// <summary>Endereços que um gamer e streamer usa de verdade: o teste pergunta por eles.</summary>
    public static IReadOnlyList<string> TestHosts { get; } =
        ["www.google.com", "www.youtube.com", "www.tiktok.com", "www.twitch.tv", "store.steampowered.com", "discord.com"];
}

/// <summary>
/// Teste de DNS sem mexer no Windows: monta a pergunta DNS na mão (UDP, porta 53) e manda direto para cada servidor,
/// medindo o tempo da resposta. Funciona em qualquer sistema (não depende do DNS configurado no PC).
/// </summary>
public static class DnsBenchmark
{
    public static async Task<DnsTestResult> TestAsync(DnsProvider provider, CancellationToken ct, int port = 53, TimeSpan? timeout = null)
    {
        var times = new List<double>();
        var failed = 0;
        foreach (var host in DnsProviders.TestHosts)
        {
            ct.ThrowIfCancellationRequested();
            var ms = await QueryAsync(IPAddress.Parse(provider.Primary), host, ct, port, timeout ?? TimeSpan.FromSeconds(2));
            if (ms is { } t)
                times.Add(t);
            else
                failed++;
        }
        return new DnsTestResult(provider, times.Count == 0 ? null : times.Average(), failed, DnsProviders.TestHosts.Count);
    }

    /// <summary>Tempo (ms) até a resposta de uma pergunta do tipo A; null se não respondeu a tempo.</summary>
    public static async Task<double?> QueryAsync(IPAddress server, string host, CancellationToken ct, int port = 53, TimeSpan? timeout = null)
    {
        using var udp = new UdpClient(server.AddressFamily);
        var id = (ushort)Random.Shared.Next(ushort.MaxValue);
        var packet = BuildQuery(id, host);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeout ?? TimeSpan.FromSeconds(2));
        var sw = Stopwatch.StartNew();
        try
        {
            await udp.SendAsync(packet, new IPEndPoint(server, port), limit.Token);
            while (true)
            {
                var reply = await udp.ReceiveAsync(limit.Token);
                if (reply.Buffer.Length >= 12 && BinaryPrimitives.ReadUInt16BigEndian(reply.Buffer) == id)
                    return sw.Elapsed.TotalMilliseconds;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
        catch (SocketException)
        {
            return null;
        }
    }

    /// <summary>Pergunta DNS padrão (RFC 1035): cabeçalho com "recursão desejada" e uma pergunta A/IN.</summary>
    public static byte[] BuildQuery(ushort id, string host)
    {
        var bytes = new List<byte>(32 + host.Length);
        void U16(ushort v) { bytes.Add((byte)(v >> 8)); bytes.Add((byte)v); }
        U16(id);
        U16(0x0100); // recursão desejada
        U16(1); U16(0); U16(0); U16(0); // 1 pergunta
        foreach (var label in host.TrimEnd('.').Split('.'))
        {
            var b = Encoding.ASCII.GetBytes(label);
            bytes.Add((byte)b.Length);
            bytes.AddRange(b);
        }
        bytes.Add(0);
        U16(1); // A
        U16(1); // IN
        return [.. bytes];
    }
}

/// <summary>Um salto da rota até a internet: o roteador, o provedor, e por aí vai.</summary>
public sealed record RouteHop(int Number, string? Address, double? Ms);

/// <summary>
/// Rota até um endereço (como o tracert), em .NET puro: manda pings com "tempo de vida" crescente e anota quem
/// responde em cada salto. Mostra onde o atraso aparece (Wi-Fi, roteador, provedor ou longe).
/// </summary>
public static class Traceroute
{
    public static async Task<IReadOnlyList<RouteHop>> RunAsync(IPAddress target, CancellationToken ct, int maxHops = 20)
    {
        var hops = new List<RouteHop>();
        using var ping = new Ping();
        var buffer = new byte[32];
        for (var ttl = 1; ttl <= maxHops; ttl++)
        {
            ct.ThrowIfCancellationRequested();
            var sw = Stopwatch.StartNew();
            PingReply? reply = null;
            try { reply = await ping.SendPingAsync(target, 1500, buffer, new PingOptions(ttl, true)); }
            catch (PingException) { }
            var ms = sw.Elapsed.TotalMilliseconds;
            if (reply is null || reply.Status is not (IPStatus.Success or IPStatus.TtlExpired))
            {
                hops.Add(new RouteHop(ttl, null, null));
                continue;
            }
            hops.Add(new RouteHop(ttl, reply.Address.ToString(), reply.Status == IPStatus.Success && reply.RoundtripTime > 0 ? reply.RoundtripTime : ms));
            if (reply.Status == IPStatus.Success)
                break;
        }
        return hops;
    }
}
