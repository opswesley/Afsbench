using AfsBench.Core.Presentation;

namespace AfsBench.Core.Tests;

public class PartArtSpecTests
{
    private const long GB = 1024L * 1024 * 1024;

    [Fact]
    public void Cpu_Xeon_Aluminio()
    {
        var s = PartArtSpec.Cpu("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz");
        Assert.Equal(CpuStyle.Aluminio, s.Style);
        Assert.Equal("XEON", s.Brand);
        Assert.Equal("E5-2667 v4", s.Model);
    }

    [Fact]
    public void Cpu_Ryzen()
    {
        var s = PartArtSpec.Cpu("AMD Ryzen 7 5800X 8-Core Processor");
        Assert.Equal(CpuStyle.Ryzen, s.Style);
        Assert.Equal("RYZEN", s.Brand);
        Assert.Equal("7 5800X", s.Model);
    }

    [Fact]
    public void Cpu_Core()
    {
        var s = PartArtSpec.Cpu("13th Gen Intel(R) Core(TM) i5-13400F");
        Assert.Equal(CpuStyle.IntelCore, s.Style);
        Assert.Equal("CORE", s.Brand);
        Assert.Equal("i5-13400F", s.Model);
    }

    [Fact]
    public void Cpu_Outro_Generico()
    {
        var s = PartArtSpec.Cpu("AMD FX(tm)-8350 Eight-Core Processor");
        Assert.Equal(CpuStyle.Generico, s.Style);
        Assert.Equal("AMD", s.Brand);
        Assert.Equal("FX-8350", s.Model);
    }

    [Fact]
    public void Cpu_SemNome_Generico()
    {
        var s = PartArtSpec.Cpu(null);
        Assert.Equal(CpuStyle.Generico, s.Style);
        Assert.Equal("", s.Model);
    }

    [Fact]
    public void Gpu_Rtx5060_DuasVentoinhas()
    {
        var s = PartArtSpec.Gpu("NVIDIA GeForce RTX 5060", 8 * GB);
        Assert.Equal(GpuVendor.Nvidia, s.Vendor);
        Assert.Equal(2, s.Fans);
        Assert.False(s.Integrated);
        Assert.Equal("GEFORCE RTX 5060", s.Label);
    }

    [Fact]
    public void Gpu_Rtx4090_TresVentoinhas()
    {
        var s = PartArtSpec.Gpu("NVIDIA GeForce RTX 4090", 24 * GB);
        Assert.Equal(3, s.Fans);
    }

    [Fact]
    public void Gpu_IrisXe_Integrada()
    {
        var s = PartArtSpec.Gpu("Intel(R) Iris(R) Xe Graphics", 2 * GB);
        Assert.True(s.Integrated);
        Assert.Equal(GpuVendor.Intel, s.Vendor);
    }

    [Fact]
    public void Gpu_SemVram_Integrada()
    {
        Assert.True(PartArtSpec.Gpu("Placa estranha", 0).Integrated);
        Assert.True(PartArtSpec.Gpu("Placa estranha", null).Integrated);
    }

    [Fact]
    public void Gpu_SemNome_Generica()
    {
        var s = PartArtSpec.Gpu(null, 4 * GB);
        Assert.Equal(GpuVendor.Generico, s.Vendor);
        Assert.Equal(2, s.Fans);
        Assert.False(s.Integrated);
        Assert.Equal("", s.Label);
    }

    [Fact]
    public void Gpu_RadeonGraphics_Integrada()
    {
        var s = PartArtSpec.Gpu("AMD Radeon(TM) Graphics", 512L * 1024 * 1024);
        Assert.True(s.Integrated);
        Assert.Equal(GpuVendor.Amd, s.Vendor);
    }

    [Fact]
    public void Gpu_RadeonRx7600_Dedicada()
    {
        var s = PartArtSpec.Gpu("AMD Radeon RX 7600", 8 * GB);
        Assert.False(s.Integrated);
        Assert.Equal(GpuVendor.Amd, s.Vendor);
        Assert.Equal(2, s.Fans);
        Assert.Equal("RADEON RX 7600", s.Label);
    }

    [Fact]
    public void NomeVazio_Generico()
    {
        var cpu = PartArtSpec.Cpu("");
        Assert.Equal(CpuStyle.Generico, cpu.Style);
        Assert.Equal("", cpu.Model);
        var gpu = PartArtSpec.Gpu("   ", 4 * GB);
        Assert.Equal(GpuVendor.Generico, gpu.Vendor);
        Assert.Equal("", gpu.Label);
        Assert.False(gpu.Integrated);
    }

    [Theory]
    [InlineData("Intel(R) Arc(TM) A770 Graphics", 16L * GB, false)]
    [InlineData("Intel(R) Arc(TM) B580 Graphics", 12L * GB, false)]
    [InlineData("Radeon RX Vega 56", 8L * GB, false)]
    [InlineData("Radeon RX Vega 64", 8L * GB, false)]
    [InlineData("Intel(R) Arc(TM) Graphics", 128L * 1024 * 1024, true)]
    [InlineData("AMD Radeon(TM) Graphics", 512L * 1024 * 1024, true)]
    [InlineData("AMD Radeon(TM) Vega 8 Graphics", 512L * 1024 * 1024, true)]
    public void Gpu_ArcEVegaDedicadas(string name, long vram, bool integrated) =>
        Assert.Equal(integrated, PartArtSpec.Gpu(name, vram).Integrated);
}
