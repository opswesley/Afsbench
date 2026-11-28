using AfsBench.Core.Network;

namespace AfsBench.Core.Tests.Network;

/// <summary>O veredito para live e o salto do pulo. Só contas: nada vai para a rede.</summary>
public sealed class NetworkVerdictTests
{
    private static ConnectionResult Boa(double? loaded = 30) => new(14, 2, 0, 512, 254, loaded);

    [Fact]
    public void Verdict_ConexaoBoa_Ok()
    {
        var (ok, title, detail) = NetworkVerdict.From(Boa());
        Assert.True(ok);
        Assert.Equal("Aguenta jogo e live juntos", title);
        Assert.Contains("sem perda", detail);
        Assert.DoesNotContain("O único ponto", detail); // 16 ms a mais com a internet cheia não conta
    }

    [Fact]
    public void Verdict_NoLimite_AindaOk()
    {
        // Ping 40, perda 0 e upload 8 estão dentro.
        Assert.True(NetworkVerdict.From(new ConnectionResult(40, 3, 0, 100, 8, null)).Ok);
        Assert.False(NetworkVerdict.From(new ConnectionResult(41, 3, 0, 100, 8, null)).Ok);
    }

    [Fact]
    public void Verdict_UploadBaixo_NaoOk()
    {
        var (ok, title, detail) = NetworkVerdict.From(new ConnectionResult(14, 2, 0, 512, 5.4, 30));
        Assert.False(ok);
        Assert.Equal("A live pode travar: o upload é baixo", title);
        Assert.Contains("5,4 Mb/s", detail);
    }

    [Fact]
    public void Verdict_PerdaDePacotes_NaoOk()
    {
        var (ok, title, _) = NetworkVerdict.From(new ConnectionResult(14, 2, 1.5, 512, 254, 30));
        Assert.False(ok);
        Assert.Equal("A conexão perde pacotes", title);
    }

    [Fact]
    public void Verdict_PingAlto_NaoOk_ESemMedidaTambem()
    {
        Assert.Equal("O ping está alto para jogar", NetworkVerdict.From(new ConnectionResult(95, 2, 0, 512, 254, 100)).Title);
        // Sem resposta da internet e sem medida do upload nunca contam como "aguenta".
        Assert.False(NetworkVerdict.From(new ConnectionResult(null, null, 100, null, null, null)).Ok);
        Assert.False(NetworkVerdict.From(new ConnectionResult(14, 2, 0, 512, null, 30)).Ok);
    }

    [Fact]
    public void Verdict_Bufferbloat_EntraNoDetalhe()
    {
        var (ok, _, detail) = NetworkVerdict.From(Boa(loaded: 52)); // 14 -> 52: +38
        Assert.True(ok); // o ping a mais não tira o "aguenta": é só o ponto de atenção
        Assert.Contains("O único ponto: o ping sobe 38 ms quando alguém baixa algo pesado na mesma rede.", detail);

        // Também entra quando já há outro problema.
        var (_, _, detail2) = NetworkVerdict.From(new ConnectionResult(14, 2, 0, 512, 3, 52));
        Assert.Contains("o ping sobe 38 ms", detail2);
    }

    [Fact]
    public void Route_PulaOMaiorAumentoEntreSaltos()
    {
        RouteHop[] hops =
        [
            new(1, "192.168.0.1", 1), new(2, "100.64.0.1", 6), new(3, "187.16.210.3", 9),
            new(4, "200.219.143.2", 28), new(5, "1.1.1.1", 14),
        ];
        Assert.Equal((4, 19), RouteJump.Find(hops));
    }

    [Fact]
    public void Route_SaltoSemRespostaNaoQuebra_ETempoRegularNaoTemPulo()
    {
        // O salto 3 não responde: o aumento de 4 conta a partir do salto 2.
        Assert.Equal((4, 30), RouteJump.Find([new(1, "a", 2), new(2, "b", 10), new(3, null, null), new(4, "c", 40)]));
        Assert.Null(RouteJump.Find([new(1, "a", 2), new(2, "b", 6), new(3, "c", 9), new(4, "d", 14)]));
        Assert.Null(RouteJump.Find([]));
    }

    // Um servidor que bloqueia ping não é perda de pacote: antes isso dava "Ruim" com a internet perfeita.
    [Fact]
    public void InternetLoss_IgnoresAServerThatBlocksPing()
    {
        Assert.Equal(0, NetworkTest.InternetLoss([(30, 0), (30, 30)]));
        Assert.Equal(5, NetworkTest.InternetLoss([(20, 1), (30, 30)]), 3);
        Assert.Equal(100, NetworkTest.InternetLoss([(30, 30), (30, 30)]));
    }
}
