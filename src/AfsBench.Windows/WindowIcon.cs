using System.Runtime.InteropServices;

namespace AfsBench.Windows;

/// <summary>Ícone do AfsBench.exe para as janelas Win32 próprias (testes de GPU), igual ao da janela principal.</summary>
public static partial class WindowIcon
{
    private static readonly Lazy<(nint Large, nint Small)> Icons = new(() =>
    {
        if (Environment.ProcessPath is not { } exe)
            return (0, 0);
        nint large = 0, small = 0;
        // Fica carregado enquanto o programa roda (é o mesmo para todas as janelas).
        return ExtractIconExW(exe, 0, ref large, ref small, 1) > 0 ? (large, small) : (0, 0);
    });

    public static nint Large => Icons.Value.Large;
    public static nint Small => Icons.Value.Small;

    private const int GclpHIcon = -14;
    private const int GclpHIconSm = -34;
    private const uint WmGetIcon = 0x007F;
    private const uint MsgfltAllow = 1;

    /// <summary>
    /// Ícone na barra de tarefas de uma janela que já existe. O AfsBench roda como administrador, e o Windows
    /// não deixa a barra de tarefas (sem administrador) pedir o ícone à janela: sem isto aparece o ícone genérico.
    /// Libera o pedido do ícone e também põe o ícone na classe da janela, que a barra usa como reserva.
    /// </summary>
    public static void ApplyToTaskbar(nint hwnd)
    {
        if (hwnd == 0)
            return;
        ChangeWindowMessageFilterEx(hwnd, WmGetIcon, MsgfltAllow, 0);
        if (Large != 0)
            SetClassLongPtrW(hwnd, GclpHIcon, Large);
        if (Small != 0)
            SetClassLongPtrW(hwnd, GclpHIconSm, Small);
    }

    [LibraryImport("user32.dll")]
    private static partial nint SetClassLongPtrW(nint hwnd, int index, nint value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChangeWindowMessageFilterEx(nint hwnd, uint message, uint action, nint changeInfo);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint ExtractIconExW(string file, int index, ref nint large, ref nint small, uint count);
}
