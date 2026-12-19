using AfsBench.Windows.RamMode;

namespace AfsBench.Windows.Tests.RamMode;

/// <summary>
/// Só o que não mexe no PC: leitura da saída do sc.exe, a mensagem do Explorer, os argumentos da tarefa agendada e as
/// recusas. Nenhum processo é fechado, nenhum serviço é parado e nenhuma tarefa é criada aqui.
/// </summary>
public sealed class RamModeWindowsTests
{
    private const string Query = """
        SERVICE_NAME: SysMain
                TYPE               : 20  WIN32_SHARE_PROCESS
                STATE              : 4  RUNNING
                                        (STOPPABLE, NOT_PAUSABLE, ACCEPTS_SHUTDOWN)
                WIN32_EXIT_CODE    : 0  (0x0)
        """;

    [Fact]
    public void ProtectedPrograms_AreNeverClosed()
    {
        Assert.True(RamProcesses.IsNeverClosed("AfsBench", @"D:\Apps\AfsBench.exe"));
        Assert.True(RamProcesses.IsNeverClosed("obs64.exe", @"D:\Apps\obs64.exe"));
        Assert.True(RamProcesses.IsNeverClosed("qualquer", @"C:\Users\x\.claude\qualquer.exe"));
        Assert.False(RamProcesses.IsNeverClosed("Discord", @"D:\Apps\Discord.exe"));
    }

    [Fact]
    public void ScOutput_ReadsTheState()
    {
        Assert.Equal("RUNNING", ScOutput.State(Query));
        Assert.Equal("STOPPED", ScOutput.State("        STATE              : 1  STOPPED\r\n"));
        Assert.Null(ScOutput.State("falhou"));
    }

    [Fact]
    public void ScOutput_ListsOnlyRunningDependents()
    {
        var text = "Enum: entriesRead = 2\r\n\r\nSERVICE_NAME: XblGameSave\r\nDISPLAY_NAME: Xbox Live Game Save\r\n        TYPE : 20  WIN32_SHARE_PROCESS\r\n"
            + "        STATE              : 4  RUNNING\r\n\r\nSERVICE_NAME: Other\r\nDISPLAY_NAME: Other\r\n        STATE              : 1  STOPPED\r\n";
        Assert.Equal(["XblGameSave"], ScOutput.RunningDependents(text));
        Assert.Empty(ScOutput.RunningDependents("Enum: entriesRead = 0\r\n"));
    }

    [Fact]
    public void ExitExplorerMessage_IsWmUserPlus436()
    {
        Assert.Equal(0x5B4u, ExplorerShell.ExitExplorerMessage);
        Assert.Equal(0x400u + 436u, ExplorerShell.ExitExplorerMessage);
    }

    [Fact]
    public void ExplorerTask_IsLimitedInteractiveOneShotAsTheRealUser()
    {
        var args = ExplorerShell.Create(@"PC\Lucas", @"C:\Windows\explorer.exe");
        Assert.Contains("/it", args);
        Assert.Equal("LIMITED", args[Array.IndexOf(args, "/rl") + 1]);
        Assert.Equal(@"PC\Lucas", args[Array.IndexOf(args, "/ru") + 1]);
        Assert.Equal("once", args[Array.IndexOf(args, "/sc") + 1]);
        Assert.Equal(@"C:\Windows\explorer.exe", args[Array.IndexOf(args, "/tr") + 1]);
    }

    [Fact]
    public void Services_RefuseAnythingOutsideTheList_WithoutRunningAnything()
    {
        var services = new WindowsServices();
        Assert.Null(services.State("Audiosrv"));
        Assert.NotNull(services.Stop("Audiosrv"));
        Assert.NotNull(services.Stop("Winmgmt"));
        Assert.NotNull(services.Start("Dhcp"));
    }

    [Fact]
    public void WindowsFolder_NeedsTheSeparator()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Assert.True(RamProcesses.IsInsideWindows(Path.Combine(windows, "System32", "svchost.exe")));
        Assert.False(RamProcesses.IsInsideWindows(windows + ".old" + Path.DirectorySeparatorChar + "x.exe"));
        Assert.False(RamProcesses.IsInsideWindows(@"C:\Users\Lucas\Discord\Discord.exe"));
    }
}
