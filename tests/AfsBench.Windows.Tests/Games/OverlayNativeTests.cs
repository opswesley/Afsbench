using System.Runtime.InteropServices;
using AfsBench.Windows.Games;

namespace AfsBench.Windows.Tests.Games;

public class OverlayNativeTests
{
    [Fact]
    public void MakeClickThrough_SetsStyles()
    {
        var hwnd = CreateWindowExW(0, "STATIC", "afsbench-teste", 0, 0, 0, 10, 10, 0, 0, 0, 0);
        Assert.NotEqual(0, hwnd);
        try
        {
            Assert.False(OverlayNative.IsClickThrough(hwnd));
            OverlayNative.MakeClickThrough(hwnd);
            Assert.True(OverlayNative.IsClickThrough(hwnd));
        }
        finally
        {
            DestroyWindow(hwnd);
        }
    }

    [Fact]
    public void WorkArea_DeadPid_IsNull() => Assert.Null(OverlayNative.WorkAreaOfProcessWindow(int.MaxValue - 7));

    [Fact]
    public void PrimaryWorkArea_HasSize()
    {
        var a = OverlayNative.PrimaryWorkArea();
        Assert.True(a.Width > 0 && a.Height > 0);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint hwnd);
}
