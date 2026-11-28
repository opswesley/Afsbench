using AfsBench.Core.Storage;
using AfsBench.Windows.Optimization;
using Microsoft.Win32;

namespace AfsBench.Windows.Tests.Optimization;

/// <summary>Registro numa chave própria de teste: o HAGS de verdade do PC nunca é tocado.</summary>
public sealed class HagsSettingTests : IDisposable
{
    private readonly string testKey = @"Software\AfsBenchTestes\" + Guid.NewGuid().ToString("N");
    private readonly RegistryKey root;
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-hags", Guid.NewGuid().ToString("N")));

    public HagsSettingTests() => root = Registry.CurrentUser.CreateSubKey(testKey);

    public void Dispose()
    {
        root.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(testKey, throwOnMissingSubKey: false);
        if (Directory.Exists(paths.Root))
            Directory.Delete(paths.Root, true);
    }

    private int? Value() => root.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers")?.GetValue("HwSchMode") as int?;

    [Fact]
    public void AbsentValue_IsOff_TurnsOn_AndRestoreDeletesIt()
    {
        var h = new HagsSetting(paths, root);
        Assert.False(h.IsOn);
        h.Set(true);
        Assert.Equal(2, Value());
        Assert.True(h.IsOn);
        h.Set(false);
        Assert.Equal(1, Value());
        h.RestoreOriginal();
        Assert.Null(Value()); // não existia antes: some
        Assert.False(h.HasBackup);
    }

    [Fact]
    public void ExistingValue_IsKeptAsTheOriginal()
    {
        using (var k = root.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers"))
            k.SetValue("HwSchMode", 2, RegistryValueKind.DWord);
        var h = new HagsSetting(paths, root);
        Assert.True(h.IsOn);
        h.Set(false);
        h.Set(true);
        h.Set(false); // a segunda troca não apaga o original anotado
        h.RestoreOriginal();
        Assert.Equal(2, Value());
    }

    // Sem valor no registro, o Windows 11 pode ter o HAGS ligado por padrão: não é "desligado".
    [Fact]
    public void AbsentValue_IsWindowsDefault_NotOff()
    {
        var h = new HagsSetting(paths, root);
        Assert.Null(h.State);
        h.Set(false);
        Assert.False(h.State);
    }

    // Anotação danificada: não mexe no registro e não apaga a anotação (dá para ver o que houve).
    [Fact]
    public void DamagedBackup_IsNotDeleted()
    {
        var h = new HagsSetting(paths, root);
        h.Set(true);
        File.WriteAllText(Path.Combine(paths.Root, "hags-original.txt"), "lixo");
        Assert.Throws<InvalidDataException>(h.RestoreOriginal);
        Assert.True(h.HasBackup);
        Assert.Equal(2, Value());
    }

    [Fact]
    public void BackgroundApps_SameProgram_OnlyWhenThePathMatches()
    {
        Assert.True(BackgroundApps.IsSame(@"C:\Apps\Discord\Update.exe", @"c:\apps\discord\update.exe"));
        Assert.False(BackgroundApps.IsSame(@"C:\Apps\Discord\Update.exe", @"C:\Outro\Update.exe"));
        Assert.False(BackgroundApps.IsSame(@"C:\Apps\Discord\Update.exe", null));
    }
}
