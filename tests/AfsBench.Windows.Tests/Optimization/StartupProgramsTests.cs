using AfsBench.Windows.Optimization;
using Microsoft.Win32;

namespace AfsBench.Windows.Tests.Optimization;

/// <summary>Tudo numa chave de registro e numa pasta de teste: nunca a inicialização de verdade do PC.</summary>
public sealed class StartupProgramsTests : IDisposable
{
    private readonly string testKey = @"Software\AfsBenchTestes\" + Guid.NewGuid().ToString("N");
    private readonly RegistryKey user, machine, machine32;
    private readonly string folder = Path.Combine(Path.GetTempPath(), "afsbench-inicio", Guid.NewGuid().ToString("N"));

    public StartupProgramsTests()
    {
        user = Registry.CurrentUser.CreateSubKey(testKey + @"\usuario");
        machine = Registry.CurrentUser.CreateSubKey(testKey + @"\maquina");
        machine32 = Registry.CurrentUser.CreateSubKey(testKey + @"\maquina32");
        Directory.CreateDirectory(folder);
    }

    public void Dispose()
    {
        user.Dispose();
        machine.Dispose();
        machine32.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(testKey, throwOnMissingSubKey: false);
        Directory.Delete(folder, true);
    }

    private StartupPrograms Programs() => new(user, machine, machine32, folder, null);

    private void AddRun(RegistryKey root, string name, string command)
    {
        using var k = root.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        k.SetValue(name, command);
    }

    [Fact]
    public void Lists_RunEntriesAndFolderShortcuts()
    {
        AddRun(user, "Discord", "\"C:\\Nada\\Discord.exe\" --start-minimized");
        File.WriteAllText(Path.Combine(folder, "Atalho.lnk"), "");
        var list = Programs().List();
        Assert.Contains(list, p => p.Name == "Discord" && p.Enabled && p.FileMissing && !p.Machine);
        Assert.Contains(list, p => p.Name == "Atalho" && p.Kind == "StartupFolder");
    }

    [Fact]
    public void Disable_ThenEnable_LikeTaskManager_KeepsTheEntry()
    {
        AddRun(user, "Steam", "C:\\Nada\\steam.exe -silent");
        var programs = Programs();
        var steam = programs.List().Single(p => p.Name == "Steam");

        programs.SetEnabled(steam, false);
        Assert.False(programs.List().Single(p => p.Name == "Steam").Enabled);
        // A entrada continua na chave Run: só a marca de "desligado" mudou.
        Assert.NotNull(user.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")!.GetValue("Steam"));

        programs.SetEnabled(steam, true);
        Assert.True(programs.List().Single(p => p.Name == "Steam").Enabled);
    }

    [Fact]
    public void WindowsAndAntivirus_AreLocked()
    {
        AddRun(machine, "SecurityHealth", "%windir%\\system32\\SecurityHealthSystray.exe");
        var programs = Programs();
        var item = programs.List().Single(p => p.Name == "SecurityHealth");
        Assert.True(item.Locked);
        Assert.Throws<InvalidOperationException>(() => programs.SetEnabled(item, false));
    }

    [Theory]
    [InlineData("\"C:\\A B\\app.exe\" -min", "C:\\A B\\app.exe")]
    [InlineData("C:\\x\\app.exe /background", "C:\\x\\app.exe")]
    [InlineData("", null)]
    public void ExeFromCommand(string command, string? exe) => Assert.Equal(exe, StartupPrograms.ExeFromCommand(command));

    private string FakeExe(params string[] parts)
    {
        var path = Path.Combine([folder, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
        return path;
    }

    [Fact]
    public void QuotedPath_WithArguments_IsFound()
    {
        var exe = FakeExe("Program Files", "App", "app.exe");
        AddRun(user, "App", $"\"{exe}\" --tray");
        var item = Programs().List().Single(p => p.Name == "App");
        Assert.False(item.FileMissing);
        Assert.DoesNotContain("não existe", item.Detail);
    }

    [Fact]
    public void UnquotedPath_WithSpaces_AndArguments_IsFound()
    {
        var exe = FakeExe("Riot Games", "Riot Client", "client.exe");
        AddRun(user, "Riot", $"{exe} --launch-background-mode");
        Assert.False(Programs().List().Single(p => p.Name == "Riot").FileMissing);
    }

    [Fact]
    public void EnvironmentVariable_IsExpanded()
    {
        var exe = FakeExe("X", "y.exe");
        Environment.SetEnvironmentVariable("AFSBENCH_TESTE_DIR", folder);
        try
        {
            AddRun(user, "Env", "%AFSBENCH_TESTE_DIR%\\X\\y.exe /min");
            Assert.False(Programs().List().Single(p => p.Name == "Env").FileMissing);
            Assert.Equal(exe, StartupPrograms.ResolveExecutable("%AFSBENCH_TESTE_DIR%\\X\\y.exe /min"));
        }
        finally { Environment.SetEnvironmentVariable("AFSBENCH_TESTE_DIR", null); }
    }

    [Fact]
    public void BareName_Rundll32_IsFoundInSystemFolder()
    {
        var item = StartupPrograms.ResolveExecutable("rundll32.exe C:\\path\\x.dll,Entry");
        Assert.NotNull(item);
        Assert.EndsWith("rundll32.exe", item, StringComparison.OrdinalIgnoreCase);
        AddRun(user, "Dll", "rundll32.exe C:\\path\\x.dll,Entry");
        Assert.False(Programs().List().Single(p => p.Name == "Dll").FileMissing);
    }

    [Fact]
    public void SecurityHealthSystray_FromRealWindowsFolder_IsNotMissing()
    {
        var path = Path.Combine(Environment.SystemDirectory, "SecurityHealthSystray.exe");
        if (!File.Exists(path))
            return;
        Assert.Equal(path, StartupPrograms.ResolveExecutable(path));
    }

    [Fact]
    public void RegistryPrefix_AndMissingFile()
    {
        var exe = FakeExe("P", "q.exe");
        Assert.Equal(exe, StartupPrograms.ResolveExecutable("\\??\\" + exe));
        Assert.Null(StartupPrograms.ResolveExecutable("\"C:\\Nada\\nunca.exe\" -x"));
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\" --tray", "C:\\Program Files\\App\\app.exe")]
    [InlineData("C:\\Windows\\system32\\SecurityHealthSystray.exe", "C:\\Windows\\system32\\SecurityHealthSystray.exe")]
    [InlineData("rundll32.exe C:\\path\\x.dll,Entry", "rundll32.exe")]
    [InlineData("\\??\\C:\\x\\a.exe -s", "C:\\x\\a.exe")]
    public void ExeFromCommand_RealisticValues(string command, string exe) => Assert.Equal(exe, StartupPrograms.ExeFromCommand(command));
}
