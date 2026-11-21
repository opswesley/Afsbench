using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using AfsBench.Core.Network;

namespace AfsBench.Core.Tests.Network;

/// <summary>Um "servidor DNS" de mentira no próprio PC (127.0.0.1): nada sai para a internet nem muda o DNS do Windows.</summary>
public sealed class DnsTests
{
    [Fact]
    public void Query_IsAStandardDnsQuestion()
    {
        var q = DnsBenchmark.BuildQuery(0xABCD, "www.tiktok.com");
        Assert.Equal(0xABCD, BinaryPrimitives.ReadUInt16BigEndian(q));
        Assert.Equal(0x0100, BinaryPrimitives.ReadUInt16BigEndian(q.AsSpan(2)));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16BigEndian(q.AsSpan(4)));
        // 3www6tiktok3com0 + tipo A + classe IN
        Assert.Equal([3, (byte)'w', (byte)'w', (byte)'w', 6], q[12..17]);
        Assert.Equal(12 + 16 + 4, q.Length);
    }

    [Fact]
    public async Task Query_MeasuresTheAnswerFromAServer()
    {
        using var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)server.Client.LocalEndPoint!).Port;
        var echo = Task.Run(async () =>
        {
            var r = await server.ReceiveAsync();
            await server.SendAsync(r.Buffer, r.RemoteEndPoint); // devolve a pergunta: mesmo id, vale como resposta
        });
        var ms = await DnsBenchmark.QueryAsync(IPAddress.Loopback, "discord.com", CancellationToken.None, port);
        await echo;
        Assert.NotNull(ms);
    }

    [Fact]
    public async Task ServerThatDoesNotAnswer_CountsAsFailure()
    {
        using var silent = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)silent.Client.LocalEndPoint!).Port;
        var ms = await DnsBenchmark.QueryAsync(IPAddress.Loopback, "discord.com", CancellationToken.None, port, TimeSpan.FromMilliseconds(200));
        Assert.Null(ms);
    }

    [Fact]
    public void Providers_HaveValidAddresses() =>
        Assert.All(DnsProviders.All, p => { Assert.True(IPAddress.TryParse(p.Primary, out _)); Assert.True(IPAddress.TryParse(p.Secondary, out _)); });
}

public sealed class DnsProviderListTests
{
    [Fact]
    public void AllAddresses_AreValid_AndNamesUnique()
    {
        Assert.Equal(DnsProviders.All.Count, DnsProviders.All.Select(p => p.Name).Distinct().Count());
        foreach (var p in DnsProviders.All)
        {
            Assert.Equal(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.IPAddress.Parse(p.Primary).AddressFamily);
            Assert.Equal(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.IPAddress.Parse(p.Secondary).AddressFamily);
            if (p.HasIpv6)
                Assert.Equal(System.Net.Sockets.AddressFamily.InterNetworkV6, System.Net.IPAddress.Parse(p.Secondary6!).AddressFamily);
        }
    }
}
