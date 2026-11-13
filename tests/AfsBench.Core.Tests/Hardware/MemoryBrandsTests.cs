using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests.Hardware;

public class MemoryBrandsTests
{
    [Theory]
    [InlineData("RM-D4-8G-3200Z", "Rise Mode")]
    [InlineData("TEAMGROUP-UD4-3200", "Team Group")]
    [InlineData("KF432C16BB/8", "Kingston")]
    [InlineData("KVR26N19S8/8", "Kingston")]
    [InlineData("CMK16GX4M2B3200C16", "Corsair")]
    [InlineData("F4-3200C16-8GVKB", "G.Skill")]
    [InlineData("CT8G4DFS832A.C8FE", "Crucial")]
    [InlineData("BL8G32C16U4B.M8FE1", "Crucial")]
    [InlineData("M378A1K43CB2-CTD", "Samsung")]
    [InlineData("HMA81GU6CJR8N-VK", "SK Hynix")]
    [InlineData("AX4U320038G16A-SB10", "ADATA")]
    [InlineData("  rm-d4-8g-3200z ", "Rise Mode")]
    public void FromPartNumber_KnownBrand(string partNumber, string expected) =>
        Assert.Equal(expected, MemoryBrands.FromPartNumber(partNumber));

    [Theory]
    [InlineData("XYZ-0001")]
    [InlineData("")]
    [InlineData(null)]
    public void FromPartNumber_Unknown_IsNull(string? partNumber) => Assert.Null(MemoryBrands.FromPartNumber(partNumber));
}
