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

    // "Alto desempenho" e "desativar otimização de tela cheia" marcados pela própria pessoa: JOGAR sem perfil não apaga,
    // nem depois de marcar e desmarcar o mesmo no AfsBench.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExeSettings_NeverRemoveWhatTheUserSetHimself(bool markedInAfsBenchToo)
    {
        const string gpu = @"Software\Microsoft\DirectX\UserGpuPreferences";
        const string compat = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        using (var k = root.CreateSubKey(gpu))
            k.SetValue(Exe, "GpuPreference=2;");
        using (var k = root.CreateSubKey(compat))
            k.SetValue(Exe, "~ DISABLEDXMAXIMIZEDWINDOWEDMODE");
        var l = new GameLauncher(dir, root);
        if (markedInAfsBenchToo)
            l.ApplyExeSettings(Exe, new LaunchProfile { GpuHigh = true, DisableFso = true });
        l.ApplyExeSettings(Exe, new LaunchProfile());
        Assert.Equal("GpuPreference=2;", Value(gpu));
        Assert.Equal("~ DISABLEDXMAXIMIZEDWINDOWEDMODE", Value(compat));
    }

    [Fact]
    public void ExeSettings_UncheckingGivesBackTheUsersOtherGpuChoice()
    {
        const string gpu = @"Software\Microsoft\DirectX\UserGpuPreferences";
        using (var k = root.CreateSubKey(gpu))
            k.SetValue(Exe, "GpuPreference=1;");
        new GameLauncher(dir, root).ApplyExeSettings(Exe, new LaunchProfile { GpuHigh = true });
        // Outra abertura do AfsBench: a anotação vem do arquivo.
        new GameLauncher(dir, root).ApplyExeSettings(Exe, new LaunchProfile());
        Assert.Equal("GpuPreference=1;", Value(gpu));
    }

    [Fact]
    public void PlanMarker_OnlyAGuid()
    {
        Assert.Equal(new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), GameLauncher.ParsePlan(" 381b4222-f694-41f0-9685-ff5bb260df2e\r\n"));
        Assert.Null(GameLauncher.ParsePlan("381b4222 & shutdown"));
        Assert.Null(GameLauncher.ParsePlan(""));
    }

    [Fact]
    public void PlanToRestore_BrokenMarkerGoesBackToBalancedOnlyFromHighPerformance()
    {
        var balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        var high = AfsBench.Windows.Optimization.PowerPlanTweak.HighPerformance;
        var mine = Guid.NewGuid();
        Assert.Equal(mine, GameLauncher.PlanToRestore(mine.ToString(), high));
        Assert.Equal(balanced, GameLauncher.PlanToRestore("", high));
        Assert.Null(GameLauncher.PlanToRestore("lixo", mine));
        Assert.Null(GameLauncher.PlanToRestore("lixo", null));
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

    // O jogo é o .exe principal; sem ele, um processo com janela que não é auxiliar (o crash reporter do launcher fecha
    // logo e encerrava a observação antes da hora).
    [Fact]
    public void PickGameProcess_PrefersTheGameOverHelpers()
    {
        GameLauncher.GameProcessCandidate C(string name, bool main = false, bool window = false, long mem = 100) =>
            new(@"C:\Jogos\X\" + name, main, window, mem);
        Assert.Equal(1, GameLauncher.PickGameProcess([C("CrashReporter.exe", window: true, mem: 900), C("Game.exe", main: true)]));
        Assert.Equal(1, GameLauncher.PickGameProcess([C("crashpad_handler.exe", mem: 900), C("Game-Win64.exe", window: true)]));
        Assert.Equal(1, GameLauncher.PickGameProcess([C("Helper.exe", mem: 50), C("Big.exe", mem: 5000)]));
        Assert.Equal(-1, GameLauncher.PickGameProcess([C("UnityCrashHandler64.exe")]));
        Assert.Equal(-1, GameLauncher.PickGameProcess([]));
    }
}
