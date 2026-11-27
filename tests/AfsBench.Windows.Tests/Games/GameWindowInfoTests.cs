using System.Diagnostics;
using AfsBench.Windows.Games;

namespace AfsBench.Windows.Tests.Games;

public class GameWindowInfoTests
{
    private readonly GameWindowInfo info = new();

    [Fact]
    public void Describe_CurrentProcess_ReturnsAName()
    {
        var me = Process.GetCurrentProcess();
        var g = info.Describe(me.Id, me.ProcessName);
        Assert.Equal(me.ProcessName, g.ExeName);
        Assert.False(string.IsNullOrWhiteSpace(g.Name));
    }

    [Fact]
    public void Describe_DeadPid_DoesNotThrow()
    {
        var g = info.Describe(int.MaxValue - 7, "sumiu");
        Assert.Equal("Sumiu", g.Name);
        Assert.Null(g.Width);
        Assert.Null(g.Height);
    }

    [Fact]
    public void IsAlive_DeadPid_IsFalse() => Assert.False(info.IsAlive(int.MaxValue - 7));

    [Fact]
    public void IsAlive_CurrentProcess_IsTrue() => Assert.True(info.IsAlive(Environment.ProcessId));
}

public class GameWindowInfoScreenTests
{
    [Fact]
    public void Screen_ProcessNotInFront_IsWindowed() =>
        Assert.Equal(AfsBench.Core.Games.ScreenMode.Windowed, new GameWindowInfo().Screen(int.MaxValue - 7));
}

public class GameWindowInfoStoreTests
{
    [Fact]
    public void Describe_UsesTheStoreName_WhenTheExeIsInsideAGameFolder()
    {
        var me = System.Diagnostics.Process.GetCurrentProcess();
        var folder = Path.GetDirectoryName(me.MainModule!.FileName)!;
        var info = new GameWindowInfo(() => [new AfsBench.Core.Games.LibraryGame(folder, "Jogo da Loja", "Steam")]);
        Assert.Equal("Jogo da Loja", info.Describe(me.Id, me.ProcessName).Name);
    }

    [Fact]
    public async Task Describe_WaitsForTheWarmUp_SoItKeepsTheStoreName()
    {
        var me = System.Diagnostics.Process.GetCurrentProcess();
        var folder = Path.GetDirectoryName(me.MainModule!.FileName)!;
        var info = new GameWindowInfo(() =>
        {
            Thread.Sleep(300);
            return [new AfsBench.Core.Games.LibraryGame(folder, "Jogo da Loja", "Steam")];
        });
        var warm = Task.Run(info.WarmUp, TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken); // o WarmUp já está lendo a biblioteca
        Assert.Equal("Jogo da Loja", info.Describe(me.Id, me.ProcessName).Name);
        await warm;
    }

    [Fact]
    public void StoreLibrary_Scan_DoesNotThrow() => Assert.NotNull(StoreLibrary.Scan());
}
