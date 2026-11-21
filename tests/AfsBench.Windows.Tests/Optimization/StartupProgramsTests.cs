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
}
