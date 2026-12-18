using AfsBench.Windows.Security;

namespace AfsBench.Windows.Tests.Security;

public class DpapiKeyProtectorTests
{
    [Fact]
    public void IdaEVolta_ENaoFicaEmTextoAberto()
    {
        var p = new DpapiKeyProtector();
        var stored = p.Protect("AIzaSyMinhaChaveSecreta");
        Assert.DoesNotContain("MinhaChave", stored);
        Assert.StartsWith("dpapi:", stored);
        Assert.Equal("AIzaSyMinhaChaveSecreta", p.Unprotect(stored));
    }

    [Theory]
    [InlineData("")]
    [InlineData("texto qualquer")]
    [InlineData("dpapi:isso-nao-e-base64!")]
    [InlineData("dpapi:AAAA")]
    public void LixoNaoQuebra_VoltaNull(string stored) => Assert.Null(new DpapiKeyProtector().Unprotect(stored));
}
