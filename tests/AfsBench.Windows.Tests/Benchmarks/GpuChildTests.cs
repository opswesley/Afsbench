using AfsBench.Windows.Benchmarks;

namespace AfsBench.Windows.Tests.Benchmarks;

public class GpuChildTests
{
    [Fact]
    public void Parse_TakesTheLastJsonLine_IgnoringNoise()
    {
        var r = GpuChild.Parse("aviso do driver\n{\"Score\":1025,\"Details\":{\"FPS médio\":102.5},\"Adapter\":\"RTX 5060\",\"Error\":null}\r\n")!;
        Assert.Equal(1025, r.Score);
        Assert.Equal("RTX 5060", r.Adapter);
        Assert.Null(r.Error);
    }

    [Fact]
    public void Parse_ChildDiedWithoutAnswer_IsNull()
    {
        Assert.Null(GpuChild.Parse(""));
        Assert.Null(GpuChild.Parse("{quebrado"));
    }
}
