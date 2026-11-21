using AfsBench.Core.Games;
using AfsBench.Windows.Games;
using Microsoft.Win32;

namespace AfsBench.Windows.Tests.Games;

/// <summary>Registro numa chave própria de teste: as preferências de verdade do Windows nunca são tocadas. Nada é aberto.</summary>
public sealed class GameLauncherTests : IDisposable
{
    private const string Exe = @"D:\Jogos\Teste\jogo.exe";
    private readonly string testKey = @"Software\AfsBenchTestes\" + Guid.NewGuid().ToString("N");
    private readonly RegistryKey root;
    private readonly string dir = Path.Combine(Path.GetTempPath(), "afsbench-launch", Guid.NewGuid().ToString("N"));

    public GameLauncherTests() => root = Registry.CurrentUser.CreateSubKey(testKey);

    public void Dispose()
    {
        root.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(testKey, throwOnMissingSubKey: false);
        if (Directory.Exists(dir))
            Directory.Delete(dir, true);
    }

    private string? Value(string key) { using var k = root.OpenSubKey(key); return k?.GetValue(Exe) as string; }

    [Fact]
    public void ExeSettings_SetAndUnset_OnlyWhatWePut()
    {
        var l = new GameLauncher(dir, root);
        l.ApplyExeSettings(Exe, new LaunchProfile { GpuHigh = true, DisableFso = true });
        Assert.Equal("GpuPreference=2;", Value(@"Software\Microsoft\DirectX\UserGpuPreferences"));
        Assert.Equal("~ DISABLEDXMAXIMIZEDWINDOWEDMODE", Value(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"));

        l.ApplyExeSettings(Exe, new LaunchProfile());
        Assert.Null(Value(@"Software\Microsoft\DirectX\UserGpuPreferences"));
        Assert.Null(Value(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"));
    }

    [Fact]
    public void ExeSettings_KeepWhatTheUserChoseInWindows()
    {
        using (var k = root.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
            k.SetValue(Exe, "GpuPreference=1;");
        using (var k = root.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"))
            k.SetValue(Exe, "~ RUNASADMIN");
        new GameLauncher(dir, root).ApplyExeSettings(Exe, new LaunchProfile());
        Assert.Equal("GpuPreference=1;", Value(@"Software\Microsoft\DirectX\UserGpuPreferences"));
        Assert.Equal("~ RUNASADMIN", Value(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"));
    }

    [Fact]
    public void PlanMarker_OnlyAGuid()
    {
        Assert.Equal(new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), GameLauncher.ParsePlan(" 381b4222-f694-41f0-9685-ff5bb260df2e\r\n"));
        Assert.Null(GameLauncher.ParsePlan("381b4222 & shutdown"));
        Assert.Null(GameLauncher.ParsePlan(""));
    }

    [Fact]
    public void MainExe_ManualFileOrFolderSearch()
    {
        Directory.CreateDirectory(Path.Combine(dir, "Hollow Knight"));
        File.WriteAllText(Path.Combine(dir, "Hollow Knight", "hollow_knight.exe"), "x");
        File.WriteAllText(Path.Combine(dir, "Hollow Knight", "UnityPlayer.dll"), "x");
        File.WriteAllText(Path.Combine(dir, "Hollow Knight", "unins000.exe"), "xxxxxxxx");
        var folder = Path.Combine(dir, "Hollow Knight");
        Assert.EndsWith("hollow_knight.exe", GameLauncher.MainExe(new LibraryGame(folder, "Hollow Knight", "GOG")));
        Assert.Equal(@"E:\x\game.exe", GameLauncher.MainExe(new LibraryGame(@"E:\x", "X", "Manual", @"E:\x\game.exe", true)));
        Assert.Null(GameLauncher.MainExe(new LibraryGame(@"E:\x", "X", "Manual", @"E:\x\launcher.jar", true)));
        Assert.Equal("unity", GameLauncher.GuessStyle(folder));
    }

    [Fact]
    public void ShortcutName_IsSafe()
    {
        Assert.Equal("Dragon_s Dogma 2", GameLauncher.SafeFileName("Dragon's Dogma 2"));
        Assert.DoesNotContain("\\", GameLauncher.SafeFileName(@"..\..\Windows\x"));
        Assert.Equal("jogo", GameLauncher.SafeFileName("..."));
    }
}
