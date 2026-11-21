using AfsBench.Windows.Games;

namespace AfsBench.Windows.Tests.Games;

public class KeyPressFilterTests
{
    private const int Insert = 0x2D;

    [Fact]
    public void HoldingTheKey_FiresOnce()
    {
        var f = new KeyPressFilter();
        Assert.True(f.Down(Insert, extended: true, nowMs: 0));
        Assert.False(f.Down(Insert, extended: true, nowMs: 30));
        Assert.False(f.Down(Insert, extended: true, nowMs: 60));
        f.Up(Insert);
        Assert.True(f.Down(Insert, extended: true, nowMs: 500));
    }

    [Fact]
    public void LostKeyUp_DoesNotBlockTheNextPress()
    {
        var f = new KeyPressFilter();
        Assert.True(f.Down(Insert, extended: true, nowMs: 0));
        // O "soltar" se perdeu (tela do UAC, Ctrl+Alt+Del). Um aperto 2 s depois tem que valer.
        Assert.True(f.Down(Insert, extended: true, nowMs: 2000));
    }

    [Fact]
    public void NumpadZero_IsNotInsert() => Assert.False(new KeyPressFilter().Down(Insert, extended: false, nowMs: 0));

    [Fact]
    public void NumpadSeven_IsNotHome_ButScrollLockAndLettersCount()
    {
        var f = new KeyPressFilter();
        Assert.False(f.Down(0x24, extended: false, nowMs: 0));
        Assert.True(f.Down(0x24, extended: true, nowMs: 0));
        Assert.True(f.Down(0x91, extended: false, nowMs: 0));
        Assert.True(f.Down(0x41, extended: false, nowMs: 0));
    }
}
