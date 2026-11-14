using System.Diagnostics;
using System.Runtime.InteropServices;
using AfsBench.Core.Games;
using AfsBench.Windows.Inventory;

namespace AfsBench.Windows.Games;

/// <summary>Janela em primeiro plano, nome do jogo, tamanho da área da janela e Hz do monitor onde ela está.</summary>
public sealed partial class GameWindowInfo : IGameWindowInfo
{
    private const uint MonitorDefaultToNearest = 2;

    // Nomes de produto genéricos (motor do jogo, Windows): nesses casos o título da janela diz mais.
    private static readonly string[] GenericProducts = ["Windows", "Unreal", "Unity", "Microsoft", "Java", "Electron", "Godot"];

    public ForegroundApp? Foreground()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == 0)
            return null;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0 || pid == Environment.ProcessId)
            return null;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return new ForegroundApp((int)pid, p.ProcessName);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    public bool IsAlive(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return false; // o processo não existe mais
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Acesso negado (anti-cheat protegendo o jogo): o processo existe. Na dúvida não encerra a partida;
            // o fim vem pelos 10 s sem quadros.
            return true;
        }
    }

    public GameInfo Describe(int pid, string processName)
    {
        string? product = null, title = null;
        nint hwnd = 0;
        try
        {
            using var p = Process.GetProcessById(pid);
            hwnd = p.MainWindowHandle;
            title = p.MainWindowTitle;
            try { product = p.MainModule?.FileVersionInfo.ProductName; }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { }

        var fg = GetForegroundWindow();
        if (fg != 0 && GetWindowThreadProcessId(fg, out var fgPid) != 0 && fgPid == pid)
            hwnd = fg;

        var name = Pick(product) ?? Pick(title) ?? ExeNameCleaner.Clean(processName);
        int? width = null, height = null, hz = null, maxHz = null;
        if (hwnd != 0 && GetClientRect(hwnd, out var rc) && rc.Right > 0 && rc.Bottom > 0)
        {
            width = rc.Right;
            height = rc.Bottom;
            var mon = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
            var mi = MonitorInfoEx.Create();
            if (mon != 0 && GetMonitorInfoW(mon, ref mi))
            {
                hz = DisplayCollector.CurrentRefreshHz(mi.GetDevice());
                maxHz = DisplayCollector.MaxRefreshHz(mi.GetDevice());
            }
        }
        return new GameInfo(processName, name, width, height, hz, maxHz);
    }

    public ScreenMode Screen(int pid)
    {
        var fg = GetForegroundWindow();
        if (fg == 0 || GetWindowThreadProcessId(fg, out var fgPid) == 0 || fgPid != pid)
            return ScreenMode.Windowed;
        // 3 = QUNS_RUNNING_D3D_FULL_SCREEN: um jogo DirectX em tela cheia exclusiva.
        if (SHQueryUserNotificationState(out var state) == 0 && state == 3)
            return ScreenMode.ExclusiveFullscreen;
        if (!GetWindowRect(fg, out var w))
            return ScreenMode.Windowed;
        var mi = MonitorInfoEx.Create();
        if (!GetMonitorInfoW(MonitorFromWindow(fg, MonitorDefaultToNearest), ref mi))
            return ScreenMode.Windowed;
        var m = mi.rcMonitor;
        return w.Left <= m.Left && w.Top <= m.Top && w.Right >= m.Right && w.Bottom >= m.Bottom
            ? ScreenMode.CoversScreen
            : ScreenMode.Windowed;
    }

    private static string? Pick(string? s)
    {
        s = s?.Replace("®", "").Replace("™", "").Trim();
        return string.IsNullOrWhiteSpace(s) || GenericProducts.Any(g => s.Contains(g, StringComparison.OrdinalIgnoreCase)) ? null : s;
    }

    [LibraryImport("user32.dll")] private static partial nint GetForegroundWindow();
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint hWnd, out uint pid);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetClientRect(nint hWnd, out Rect rect);
    [LibraryImport("user32.dll")] private static partial nint MonitorFromWindow(nint hWnd, uint flags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetWindowRect(nint hWnd, out Rect rect);
    [LibraryImport("shell32.dll")] private static partial int SHQueryUserNotificationState(out int state);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetMonitorInfoW(nint monitor, ref MonitorInfoEx info);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct MonitorInfoEx
    {
        public uint cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
        public fixed char szDevice[32];

        public static MonitorInfoEx Create() => new() { cbSize = (uint)sizeof(MonitorInfoEx) };
        public string GetDevice() { fixed (char* p = szDevice) return new string(p); }
    }
}
