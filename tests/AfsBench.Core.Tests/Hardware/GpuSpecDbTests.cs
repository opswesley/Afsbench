using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests.Hardware;

public class GpuSpecDbTests
{
    [Theory]
    [InlineData("AMD Radeon RX 7900 GRE", 5120)]
    [InlineData("AMD Radeon RX 7900 XT", 5376)]
    [InlineData("AMD Radeon RX 7900 XTX", 6144)]
    public void Find_7900_EscolhePelaVariante(string name, int shaders) =>
        Assert.Equal(shaders, GpuSpecDb.Find("1002", "744C", name)!.Shaders);
}
