using AfsBench.Core.Hardware;
using AfsBench.Windows.Drivers;
using AfsBench.Windows.Inventory;

namespace AfsBench.Windows.Tests.Drivers;

/// <summary>Só as contas e os textos: nada consulta a internet nem instala driver.</summary>
public sealed class DriverUpdatesTests
{
    [Theory]
    [InlineData("32.0.15.8157", "581.57")]
    [InlineData("31.0.15.4601", "546.01")]
    [InlineData("bobagem", "bobagem")]
    public void NvidiaFriendlyVersion(string wmi, string friendly) => Assert.Equal(friendly, DriverUpdates.NvidiaFriendly(wmi));

    [Theory]
    [InlineData("NVIDIA GeForce RTX 5060", "RTX 50 Series")]
    [InlineData("NVIDIA GeForce GTX 1660 SUPER", "16 Series")]
    [InlineData("NVIDIA GeForce GTX 1060 6GB", "10 Series")]
    [InlineData("NVIDIA GeForce GT 710", "700 Series")]
    public void NvidiaSeries(string gpu, string series) => Assert.Equal(series, DriverUpdates.NvidiaSeries(gpu));

    [Theory]
    [InlineData("AMD Radeon RX 5500 XT", "radeon-rx-5000-series/amd-radeon-rx-5500-xt.html")]
    [InlineData("Radeon RX 580 Series", "radeon-rx-500-series/amd-radeon-rx-580.html")]
    public void AmdModelPage(string gpu, string tail) => Assert.EndsWith(tail, DriverUpdates.AmdPage(gpu));

    [Theory]
    [InlineData("https://us.download.nvidia.com/Windows/581.57/581.57-desktop-win10-win11-64bit-international-dch-whql.exe", true)]
    [InlineData("https://drivers.amd.com/drivers/whql-amd-software-adrenalin-edition-25.10.2-win11.exe", true)]
    [InlineData("http://us.download.nvidia.com/x.exe", false)]
    [InlineData("https://us.download.nvidia.com.golpe.com/x.exe", false)]
    [InlineData("https://us.download.nvidia.com/x.zip", false)]
    public void OnlyOfficialDownloads(string url, bool ok) => Assert.Equal(ok, DriverUpdates.IsTrustedDownload(url));

    [Theory]
    [InlineData("https://us.download.nvidia.com/a.exe", true)]
    [InlineData("https://cdn.amd.com/a", true)]
    [InlineData("http://drivers.amd.com/a.exe", false)]
    [InlineData("https://amd.com.exemplo.net/a.exe", false)]
    public void RedirectedDownload_StaysOnTheMaker(string url, bool ok) => Assert.Equal(ok, DriverUpdates.IsTrustedFinalUrl(new Uri(url)));

    [Fact]
    public void NvidiaVersionsCompareAsNumbers()
    {
        Assert.True(DriverUpdates.CompareVersions("581.57", "576.88") > 0);
        Assert.Equal(0, DriverUpdates.CompareVersions("581.57", "581.57"));
    }

    [Fact]
    public void SupportPage_KnownBrands_AndChineseBoardHasNone()
    {
        Assert.Equal("MSI", DriverUpdates.SupportPage("Micro-Star International Co., Ltd.", "MAG B550").Brand);
        Assert.Equal("", DriverUpdates.SupportPage("HUANANZHI", "X99-H9S").Brand);
    }

    [Fact]
    public void DriveMap_WmiReference_AndCardText()
    {
        Assert.Equal(@"\\.\PHYSICALDRIVE0", DriveMap.RefId("""\\PC\root\cimv2:Win32_DiskDrive.DeviceID="\\\\.\\PHYSICALDRIVE0" """.Trim()));
        var c = new DriveCard("Z:", "", "Interno", "NTFS", "ST2000DM008", 2000L << 30, 100L << 30, false);
        Assert.Equal("95%", c.UsedPercent);
        Assert.True(c.AlmostFull);
        Assert.Equal("Interno · NTFS · ST2000DM008", c.Meta);
    }

    // O Windows só cria um ponto a cada 24 h e, quando já tem um, sai "com sucesso" sem criar: a tela não pode dizer "criado".
    [Fact]
    public void RestorePoint_OnlySaysCreatedWhenItWas()
    {
        Assert.Equal("Ponto de restauração criado.", DriverUpdates.RestorePointMessage(0));
        Assert.Contains("24 horas", DriverUpdates.RestorePointMessage(3));
        Assert.Contains("não criado", DriverUpdates.RestorePointMessage(1));
    }

    // Site da NVIDIA/AMD parado: a consulta desiste em segundos, não em 30 minutos.
    [Fact]
    public void Lookup_GivesUpQuickly()
    {
        Assert.True(DriverUpdates.LookupTimeout <= TimeSpan.FromMinutes(1));
        Assert.Contains("NVIDIA não respondeu", DriverUpdates.NoAnswer("NVIDIA"));
    }
}

/// <summary>A frase do fim da cópia de drivers, em pastas temporárias: o pnputil não roda.</summary>
public sealed class DriverBackupResultTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "afsbench-drv", Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }

    private string Copy()
    {
        var dir = Path.Combine(root, "20261201-1000");
        Directory.CreateDirectory(Path.Combine(dir, "driver1"));
        return dir;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3010)]
    public void Finished(int code) => Assert.StartsWith("1 driver salvo em", DriverUpdates.BackupResult(Copy(), code));

    [Fact]
    public void FailedMidway_SaysIncomplete_AndIsNotTheLastBackup()
    {
        var dir = Copy();
        var text = DriverUpdates.BackupResult(dir, 112);
        Assert.Contains("incompleta", text);
        Assert.Contains("112", text);
        Assert.False(Directory.Exists(dir));
        Assert.True(Directory.Exists(Path.Combine(dir + "-incompleta", "driver1")));
    }
}
