using System.Net;
using AfsBench.Core.Network;

namespace AfsBench.Core.Tests.Network;

/// <summary>Medição de velocidade com um servidor de mentira: nada sai para a rede.</summary>
public sealed class SpeedMeasureTests
{
    private sealed class Fake(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request, ct);
    }

    // Conexão lenta (200 KB/s por envio): um envio de 1 MB não terminaria no tempo do teste.
    [Fact]
    public async Task Upload_ConexaoLenta_AindaMede()
    {
        using var http = new HttpClient(new Fake(async (req, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds((req.Content!.Headers.ContentLength ?? 0) / 200_000.0), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        var mbps = await NetworkTest.MeasureUpload(http, TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        Assert.NotNull(mbps);
        Assert.InRange(mbps.Value, 1, 5.5);
    }

    [Fact]
    public async Task Download_ConexaoDerrubada_ContaOQueChegou()
    {
        using var http = new HttpClient(new Fake(async (_, ct) =>
        {
            await Task.Delay(20, ct);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new Dropped()) };
        }));
        var mbps = await NetworkTest.MeasureDownload(http, TimeSpan.FromMilliseconds(400), TestContext.Current.CancellationToken);
        Assert.True(mbps > 0);
    }

    // Entrega um pedaço e cai.
    private sealed class Dropped : MemoryStream
    {
        private bool sent;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (sent)
                throw new IOException("conexão redefinida");
            sent = true;
            return new(Math.Min(1000, buffer.Length));
        }
    }
}
