using AfsBench.Windows.Inventory;

namespace AfsBench.Windows.Tests.Inventory;

public class WmiMappingsTests
{
    [Theory, InlineData(24u, "DDR3"), InlineData(26u, "DDR4"), InlineData(34u, "DDR5"), InlineData(27u, "LPDDR"), InlineData(30u, "LPDDR4"), InlineData(35u, "LPDDR5"), InlineData(0u, null), InlineData(99u, null)]
    public void MemoryType_Maps(uint code, string? expected) => Assert.Equal(expected, WmiMappings.MemoryType(code));

    [Theory, InlineData((ushort)3, "HDD"), InlineData((ushort)4, "SSD"), InlineData((ushort)0, null)]
    public void DiskMediaType_Maps(ushort code, string? expected) => Assert.Equal(expected, WmiMappings.DiskMediaType(code));

    [Theory, InlineData((ushort)17, "NVMe"), InlineData((ushort)11, "SATA"), InlineData((ushort)7, "USB"), InlineData((ushort)8, "RAID"), InlineData((ushort)99, null)]
    public void DiskBusType_Maps(ushort code, string? expected) => Assert.Equal(expected, WmiMappings.DiskBusType(code));

    [Theory, InlineData((ushort)0, "Saudável"), InlineData((ushort)1, "Atenção"), InlineData((ushort)2, "Crítico"), InlineData((ushort)5, null)]
    public void DiskHealth_Maps(ushort code, string? expected) => Assert.Equal(expected, WmiMappings.DiskHealth(code));

    [Fact] public void GpuVram_PrefersRegistry() => Assert.Equal(8L << 30, WmiMappings.GpuVram(4_294_967_295, 8L << 30));
    [Fact] public void GpuVram_WmiCapped_NoRegistry_IsNull() => Assert.Null(WmiMappings.GpuVram(4_294_967_295, null));
    [Fact] public void GpuVram_SmallCard_UsesWmi() => Assert.Equal(2L << 30, WmiMappings.GpuVram(2_147_483_648, null));
    [Fact] public void GpuVram_NothingKnown_IsNull() => Assert.Null(WmiMappings.GpuVram(null, null));

    [Fact] public void ParseCimDate_Valid() => Assert.Equal(new DateOnly(2024, 3, 15), WmiMappings.ParseCimDate("20240315000000.000000+000"));
    [Theory, InlineData(null), InlineData(""), InlineData("lixo"), InlineData("20241399000000.000000+000")]
    public void ParseCimDate_Invalid_IsNull(string? s) => Assert.Null(WmiMappings.ParseCimDate(s));

    [Theory, InlineData("To Be Filled By O.E.M."), InlineData("Default string"), InlineData("  "), InlineData(""), InlineData("Unknown"), InlineData("Undefined"), InlineData(null)]
    public void Clean_Placeholder_IsNull(string? s) => Assert.Null(WmiMappings.Clean(s));
    [Fact] public void Clean_TrimsRealValue() => Assert.Equal("Kingston", WmiMappings.Clean("  Kingston "));
}
