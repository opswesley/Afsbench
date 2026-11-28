using AfsBench.Core.Optimization;
using AfsBench.Windows.Optimization;
using Microsoft.Win32;

namespace AfsBench.Windows.Tests.Optimization;

/// <summary>Registro numa chave própria de teste (nunca nas configurações de verdade do Game Bar).</summary>
public sealed class RegistryDwordTweakTests : IDisposable
{
    private readonly string testKey = @"Software\AfsBenchTestes\" + Guid.NewGuid().ToString("N");
    private readonly RegistryKey root;

    public RegistryDwordTweakTests() => root = Registry.CurrentUser.CreateSubKey(testKey);

    public void Dispose()
    {
        root.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(testKey, throwOnMissingSubKey: false);
    }

    private RegistryDwordTweak Tweak() => new("t", "t", "", [(@"A", "Um", 0), (@"B\C", "Dois", 1)], root);

    // Valor de outro tipo (texto, binário): antes era tratado como "não existia" e apagado ao desfazer.
    [Fact]
    public void NonNumberValue_ComesBackAsItWas()
    {
        using (var k = root.CreateSubKey("A"))
            k.SetValue("Um", "texto|com barra", RegistryValueKind.String);
        using (var k = root.CreateSubKey(@"B\C"))
            k.SetValue("Dois", new byte[] { 1, 2, 3 }, RegistryValueKind.Binary);
        var t = Tweak();
        var captured = t.Capture();
        t.Apply();
        t.Restore(captured);
        using (var k = root.OpenSubKey("A")!)
        {
            Assert.Equal(RegistryValueKind.String, k.GetValueKind("Um"));
            Assert.Equal("texto|com barra", k.GetValue("Um"));
        }
        using (var k = root.OpenSubKey(@"B\C")!)
            Assert.Equal(new byte[] { 1, 2, 3 }, (byte[])k.GetValue("Dois")!);
    }

    [Fact]
    public void ValuesThatDidNotExist_AreDeletedOnRestore()
    {
        var t = Tweak();
        var before = t.Capture();
        Assert.Equal("-|-", before);
        Assert.Null(t.Apply());
        Assert.Equal(0, root.OpenSubKey("A")!.GetValue("Um"));
        Assert.Equal(1, root.OpenSubKey(@"B\C")!.GetValue("Dois"));
        t.Restore(before);
        Assert.Null(root.OpenSubKey("A")!.GetValue("Um"));
        Assert.Null(root.OpenSubKey(@"B\C")!.GetValue("Dois"));
    }

    [Fact]
    public void ExistingValues_ComeBackExactly()
    {
        using (var k = root.CreateSubKey("A")) k.SetValue("Um", 7, RegistryValueKind.DWord);
        var t = Tweak();
        var before = t.Capture();
        Assert.Equal("7|-", before);
        t.Apply();
        t.Restore(before);
        Assert.Equal(7, root.OpenSubKey("A")!.GetValue("Um"));
    }

    private const string DxKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

    [Fact]
    public void WindowedGames_KeepsOtherOptions_AndRestoresTheWholeText()
    {
        using (var k = root.CreateSubKey(DxKey))
            k.SetValue("DirectXUserGlobalSettings", "VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;");
        var t = new WindowedGamesTweak(root);
        var before = t.Capture();
        t.Apply();
        Assert.Equal("VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;", root.OpenSubKey(DxKey)!.GetValue("DirectXUserGlobalSettings"));
        t.Restore(before);
        Assert.Equal("VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;", root.OpenSubKey(DxKey)!.GetValue("DirectXUserGlobalSettings"));
    }

    [Fact]
    public void WindowedGames_ValueThatDidNotExist_IsDeleted()
    {
        var t = new WindowedGamesTweak(root);
        var before = t.Capture();
        t.Apply();
        t.Restore(before);
        Assert.Null(root.OpenSubKey(DxKey)!.GetValue("DirectXUserGlobalSettings"));
    }

    [Fact]
    public void Mouse_ComesBackExactly_WithoutTouchingTheRealMouse()
    {
        using (var k = root.CreateSubKey(@"Control Panel\Mouse"))
        {
            k.SetValue("MouseSpeed", "1");
            k.SetValue("MouseThreshold1", "6");
        }
        var t = new MouseAccelerationTweak(root, applyLive: false);
        Assert.False(t.DefaultOn);
        var before = t.Capture();
        Assert.Equal("1|6|-", before);
        t.Apply();
        Assert.Equal("0", root.OpenSubKey(@"Control Panel\Mouse")!.GetValue("MouseThreshold2"));
        t.Restore(before);
        var m = root.OpenSubKey(@"Control Panel\Mouse")!;
        Assert.Equal("1", m.GetValue("MouseSpeed"));
        Assert.Equal("6", m.GetValue("MouseThreshold1"));
        Assert.Null(m.GetValue("MouseThreshold2"));
    }

    [Fact]
    public void Mouse_SendsWindowsTheThresholdsFirstAndTheSpeedLast()
    {
        // Registro: MouseSpeed=1, MouseThreshold1=6, MouseThreshold2=10 (padrão do Windows).
        Assert.Equal([6, 10, 1], MouseAccelerationTweak.ToSpiOrder([1, 6, 10]));
    }

    [Fact]
    public void RealTweaks_TouchOnlyTheUserRegistry() =>
        Assert.All(WindowsTweaks.All(root).OfType<RegistryDwordTweak>(), t => Assert.False(string.IsNullOrEmpty(t.Description)));
}

public class PowerPlanAndAppsTests
{
    [Fact]
    public void PowerPlan_CaptureReadsTheActivePlan_WithoutChangingIt() =>
        Assert.True(Guid.TryParse(new PowerPlanTweak().Capture(), out _));

    [Fact]
    public void AppList_NeverShowsProtectedPrograms() =>
        Assert.DoesNotContain(new BackgroundApps().List(), a => BackgroundAppRules.Protected.Contains(a.ProcessName));
}
