// Adaptado de ResetExplode (MIT): OverlayWindow.xaml.cs (gancho de troca de janela ativa).
using System.Runtime.InteropServices;

namespace AfsBench.Windows.Games;

/// <summary>
/// Avisa na hora em que outra janela vira a ativa (Alt+Tab, jogo voltando para a frente). É um evento do
/// Windows recebido fora do processo do jogo (WINEVENT_OUTOFCONTEXT): não é injeção. Precisa ser criado numa
/// thread com fila de mensagens (a da interface).
/// </summary>
public sealed partial class ForegroundWatcher : IDisposable
{
    private const uint EventSystemForeground = 3, WinEventOutOfContext = 0;

    private readonly WinEventProc proc; // guardado em campo: o Windows chama de volta e o GC não pode recolher
    private nint hook;

    public event Action? Changed;

    public ForegroundWatcher()
    {
        proc = (_, _, _, _, _, _, _) => Changed?.Invoke();
        hook = SetWinEventHook(EventSystemForeground, EventSystemForeground, 0,
            Marshal.GetFunctionPointerForDelegate(proc), 0, 0, WinEventOutOfContext);
    }

    public bool Active => hook != 0;

    public void Dispose()
    {
        if (hook != 0)
            UnhookWinEvent(hook);
        hook = 0;
    }

    private delegate void WinEventProc(nint hook, uint ev, nint hwnd, int idObject, int idChild, uint thread, uint time);

    [LibraryImport("user32.dll")]
    private static partial nint SetWinEventHook(uint min, uint max, nint module, nint callback, uint pid, uint thread, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(nint hook);
}
