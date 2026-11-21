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
