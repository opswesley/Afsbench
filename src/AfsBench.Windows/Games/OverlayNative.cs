using System.Diagnostics;
using System.Runtime.InteropServices;
using AfsBench.Core.Games;

namespace AfsBench.Windows.Games;

/// <summary>
/// Estilos Win32 do overlay: o mouse e o teclado passam para o jogo, a janela não aparece na barra de
/// tarefas nem no Alt+Tab e fica sempre por cima. Também acha a área útil do monitor onde o jogo está.
/// </summary>
public static partial class OverlayNative
{
    private const int GwlExStyle = -20;
    private const long WsExTransparent = 0x20, WsExToolWindow = 0x80, WsExLayered = 0x80000, WsExNoActivate = 0x8000000, WsExTopmost = 0x8;
    private const long ClickThrough = WsExTransparent | WsExToolWindow | WsExLayered | WsExNoActivate;
    private static readonly nint HwndTopmost = -1;
    private const uint SwpNoSize = 0x1, SwpNoMove = 0x2, SwpNoActivate = 0x10;
    private const uint MonitorDefaultToNearest = 2;

    public static void MakeClickThrough(nint hwnd)
    {
        var ex = (long)GetWindowLongPtrW(hwnd, GwlExStyle);
        SetWindowLongPtrW(hwnd, GwlExStyle, (nint)(ex | ClickThrough | WsExTopmost));
        SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    /// <summary>
    /// Põe a janela de novo por cima de tudo. Jogos que viram tela cheia ou outro programa "sempre no topo"
    /// podem passar na frente; repetir isso a cada atualização faz o overlay voltar sozinho.
    /// </summary>
    public static void KeepOnTop(nint hwnd) =>
        SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);

    /// <summary>A janela ainda está marcada como "sempre no topo" (o Windows tira a marca quando outra janela toma o topo).</summary>
    public static bool IsTopmost(nint hwnd) => ((long)GetWindowLongPtrW(hwnd, GwlExStyle) & WsExTopmost) != 0;

    public static bool IsClickThrough(nint hwnd) => ((long)GetWindowLongPtrW(hwnd, GwlExStyle) & ClickThrough) == ClickThrough;

    /// <summary>Área útil do monitor da janela principal do processo (ou da janela em primeiro plano dele).</summary>
    public static PixelRect? WorkAreaOfProcessWindow(int pid) => AreaOfProcessWindow(pid, full: false);

    /// <param name="full">true: o monitor inteiro (jogo em tela cheia cobre a barra de tarefas); false: só a área útil.</param>
    public static PixelRect? AreaOfProcessWindow(int pid, bool full)
    {
        nint hwnd;
        try
        {
            using var p = Process.GetProcessById(pid);
            hwnd = p.MainWindowHandle;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return null;
        }
        var fg = GetForegroundWindow();
        if (fg != 0 && GetWindowThreadProcessId(fg, out var fgPid) != 0 && fgPid == pid)
            hwnd = fg;
        return hwnd == 0 ? null : WorkArea(MonitorFromWindow(hwnd, MonitorDefaultToNearest), full);
    }

    public static PixelRect PrimaryWorkArea() => WorkArea(MonitorFromWindow(GetDesktopWindow(), MonitorDefaultToNearest)) ?? new PixelRect(0, 0, 1920, 1040);

    private static PixelRect? WorkArea(nint monitor, bool full = false)
    {
        var mi = new MonitorInfo { cbSize = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (monitor == 0 || !GetMonitorInfoW(monitor, ref mi))
            return null;
        var r = full ? mi.rcMonitor : mi.rcWork;
        return new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public uint cbSize; public Rect rcMonitor, rcWork; public uint dwFlags; }

    [LibraryImport("user32.dll")] private static partial nint GetWindowLongPtrW(nint hwnd, int index);
    [LibraryImport("user32.dll")] private static partial nint SetWindowLongPtrW(nint hwnd, int index, nint value);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);
    [LibraryImport("user32.dll")] private static partial nint GetForegroundWindow();
    [LibraryImport("user32.dll")] private static partial nint GetDesktopWindow();
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [LibraryImport("user32.dll")] private static partial nint MonitorFromWindow(nint hwnd, uint flags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
}
