using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests.Hardware;

public sealed class OcGuideTests
{
    private static OcSupport Cpu(OcGuideResult r) => r.Checks[0].Support;
    private static OcSupport Mem(OcGuideResult r) => r.Checks[1].Support;

    [Theory]
    [InlineData("X99-H9S", "X99")]
    [InlineData("PRIME B550M-A", "B550")]
    [InlineData("ROG STRIX Z790-E GAMING WIFI", "Z790")]
    [InlineData("B450M DS3H", "B450")]
    [InlineData("A320M-K", "A320")]
    [InlineData("H410M H V3", "H410")]
    public void Chipset_FromBoardName(string model, string chipset) => Assert.Equal(chipset, OcGuide.Chipset(model, []));

    [Fact]
    public void Chipset_FromIntelIsaBridge_WhenTheNameHasNone()
    {
        // O X99 do Lucas: a ponte ISA é a 8D44 (C610/X99).
        Assert.Equal("X99", OcGuide.Chipset("MS-7C56", [@"PCI\VEN_8086&DEV_8D44&SUBSYS_72708086&REV_05\3&11583659&0&F8"]));
        Assert.Equal("Z390", OcGuide.Chipset(null, [@"PCI\VEN_8086&DEV_A305&SUBSYS_1"]));
        Assert.Null(OcGuide.Chipset("MS-7C56", [@"PCI\VEN_1022&DEV_790E"]));
    }

    [Fact]
    public void XeonOnX99_NoCpuOc_NoXmp_ButPowerLimits()
    {
        var r = OcGuide.Build("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "INTEL", "X99-H9S", "X99", false);
        Assert.Equal(OcSupport.Nao, Cpu(r));
        Assert.Equal(OcSupport.Nao, Mem(r));
        Assert.Contains("Xeon é travado", r.Summary);
        Assert.Equal("Overclock na BIOS: X99-H9S (placa chinesa) com Intel Xeon E5-2667 v4", r.Title);
        Assert.Contains("Xeon é travado de fábrica", r.Checks[0].Why); // v4: sem falar de turbo unlock
        Assert.DoesNotContain(r.Steps, s => s.Title.Contains("multiplicador") || s.Title.Contains("XMP"));
        Assert.Contains(r.Steps, s => s.Title == "Limites de energia" && s.Where.Contains("IntelRCSetup"));
        Assert.Equal(["0", "1"], r.Steps.Select(s => s.Number));
    }

    [Fact]
    public void XeonV3OnX99_MentionsTurboUnlock_AsNotRecommended() =>
        Assert.Contains("turbo unlock", OcGuide.Build("Intel Xeon E5-2678 v3", "INTEL", "X99-QD4", "X99", false).Checks[0].Why);

    [Fact]
    public void IntelK_OnlyOnZ()
    {
        var z = OcGuide.Build("Intel Core i5-12600K", "ASUSTeK COMPUTER INC.", "PRIME Z690-P", "Z690", false);
        Assert.Equal(OcSupport.Sim, Cpu(z));
        Assert.Contains(z.Steps, s => s.Where.StartsWith("Ai Tweaker"));
        var b = OcGuide.Build("Intel Core i5-12600K", "ASUSTeK", "PRIME B660M-A", "B660", false);
        Assert.Equal(OcSupport.Nao, Cpu(b));
        Assert.Equal(OcSupport.Sim, Mem(b)); // B660 libera XMP
        Assert.Equal(OcSupport.Nao, Mem(OcGuide.Build("Intel Core i5-9400F", "Gigabyte", "B365M DS3H", "B365", false)));
        Assert.Equal(OcSupport.Nao, Cpu(OcGuide.Build("Intel Core i7-3770", "ASUS", "P8Z77-V", "Z77", false))); // sem K
    }

    [Fact]
    public void Ryzen_ByChipsetAndX3D()
    {
        Assert.Equal(OcSupport.Sim, Cpu(OcGuide.Build("AMD Ryzen 5 5600X 6-Core Processor", "Micro-Star", "B550 TOMAHAWK", "B550", false)));
        var a320 = OcGuide.Build("AMD Ryzen 5 5600", "ASRock", "A320M-HDV", "A320", false);
        Assert.Equal(OcSupport.Nao, Cpu(a320));
        Assert.Equal(OcSupport.Sim, Mem(a320));
        Assert.DoesNotContain(a320.Steps, s => s.Title.Contains("PBO"));
        Assert.Equal(OcSupport.Nao, Cpu(OcGuide.Build("AMD Ryzen 7 5800X3D", "Gigabyte", "B550 AORUS ELITE", "B550", false)));
        Assert.Equal(OcSupport.Parcial, Cpu(OcGuide.Build("AMD Ryzen 7 7800X3D", "ASUS", "TUF B650-PLUS", "B650", false)));
    }

    [Fact]
    public void Laptop_And_UnknownChipset()
    {
        var nb = OcGuide.Build("Intel Core i7-12700H", "LENOVO", "LNVNB161216", null, true);
        Assert.Empty(nb.Steps);
        Assert.Equal(OcSupport.Nao, Cpu(nb));
        Assert.Equal(OcSupport.Desconhecido, Cpu(OcGuide.Build("Intel Core i5-13600K", "Dell", "0X8DXD", null, false)));
    }

    [Fact]
    public void Level_XeonX99_Limitado() =>
        Assert.Equal(OcLevel.Limitado, OcGuide.Build("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "INTEL", "X99-H9S", "X99", false).Level);

    [Fact]
    public void Level_KnaZ_Bom() =>
        Assert.Equal(OcLevel.Bom, OcGuide.Build("Intel Core i5-12600K", "ASUSTeK COMPUTER INC.", "PRIME Z690-P", "Z690", false).Level);

    [Fact]
    public void Level_NenhumELivre()
    {
        Assert.Equal(OcLevel.Nenhum, OcGuide.Build("Intel Core i7-12700H", "LENOVO", "LNVNB161216", null, true).Level); // notebook
        var desconhecido = OcGuide.Build("Processador qualquer", "X", "Y", null, false);
        Assert.Equal(OcLevel.Nenhum, desconhecido.Level);
        Assert.False(desconhecido.Confirmed); // nada confirmado: a tela não diz "sem overclock"
        Assert.True(OcGuide.Build("Intel Core i7-12700H", "LENOVO", "LNVNB161216", null, true).Confirmed);
        Assert.Equal(OcLevel.Livre, OcGuide.Build("AMD Ryzen 5 5600X 6-Core Processor", "Micro-Star", "B550 TOMAHAWK", "B550", false).Level);
        Assert.Equal(OcLevel.Limitado, OcGuide.Build("AMD Ryzen 5 5600", "ASRock", "A320M-HDV", "A320", false).Level); // só memória
        Assert.Equal(OcLevel.Limitado, OcGuide.Build("Intel Core i5-12600K", "ASUSTeK", "PRIME B660M-A", "B660", false).Level); // K em placa B
    }
}
