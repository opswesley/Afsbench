using System.Runtime.InteropServices;

namespace AfsBench.Windows.Games;

/// <summary>
/// Escuta o teclado sem tirar a tecla de ninguém: Raw Input com RIDEV_INPUTSINK numa janela só de mensagens.
/// Não é gancho em outros programas e não bloqueia a tecla (o jogo continua recebendo o Insert).
/// <see cref="KeyDown"/> dispara na thread própria do listener, uma vez por aperto (segurar não repete).
/// </summary>
public sealed unsafe partial class RawKeyListener : IDisposable
{
    private const uint WmInput = 0x00FF, WmClose = 0x0010, WmKeyDown = 0x0100, WmSysKeyDown = 0x0104, WmKeyUp = 0x0101, WmSysKeyUp = 0x0105;
    private const uint RidevInputSink = 0x00000100, RidInput = 0x10000003, RimTypeKeyboard = 1;
    private const ushort RiKeyE0 = 0x02;
    private static readonly nint HwndMessage = -3;

    private readonly KeyPressFilter filter = new();
    private Thread? thread;
    private nint hwnd;
    private WndProc? proc; // mantém o delegate vivo enquanto a janela existir

    public event Action<int>? KeyDown;

    /// <summary>false quando o Windows não deixou criar a janela ou registrar o teclado (as teclas não chegam).</summary>
    public bool Listening { get; private set; }

    private static int instances;

    public void Start()
    {
        if (thread is not null)
            return;
        var ready = new ManualResetEventSlim();
        thread = new Thread(() => Loop(ready)) { IsBackground = true, Name = "Tecla de captura" };
        thread.Start();
        ready.Wait(TimeSpan.FromSeconds(5));
    }

    private void Loop(ManualResetEventSlim ready)
    {
        proc = Proc;
        // Nome único por instância: reaproveitar a classe usaria a função de uma janela antiga.
        var className = $"AfsBenchRawKeys{Environment.ProcessId}-{Interlocked.Increment(ref instances)}";
        fixed (char* name = className)
        {
            var wc = new WndClassEx
            {
                cbSize = (uint)sizeof(WndClassEx),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
                hInstance = GetModuleHandleW(null),
                lpszClassName = name,
            };
            if (RegisterClassExW(ref wc) != 0)
                hwnd = CreateWindowExW(0, name, name, 0, 0, 0, 0, 0, HwndMessage, 0, wc.hInstance, 0);
        }
        var device = new RawInputDevice { usUsagePage = 0x01, usUsage = 0x06, dwFlags = RidevInputSink, hwndTarget = hwnd };
        // Sem janela ou sem registro não há o que escutar: a thread termina em vez de esperar para sempre.
        Listening = hwnd != 0 && RegisterRawInputDevices(ref device, 1, (uint)sizeof(RawInputDevice));
        ready.Set();
        if (!Listening)
        {
            if (hwnd != 0)
                DestroyWindow(hwnd);
            hwnd = 0;
            return;
        }

        while (GetMessageW(out var msg, 0, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }
    }

    private nint Proc(nint h, uint msg, nint w, nint l)
    {
        if (msg == WmInput)
        {
            RawInputKeyboard input;
            var size = (uint)sizeof(RawInputKeyboard);
            if (GetRawInputData(l, RidInput, &input, ref size, (uint)sizeof(RawInputHeader)) != uint.MaxValue
                && input.header.dwType == RimTypeKeyboard)
            {
                int vk = input.VKey;
                if (input.Message is WmKeyDown or WmSysKeyDown)
                {
                    if (filter.Down(vk, (input.Flags & RiKeyE0) != 0, Environment.TickCount64))
                    {
                        // Erro de quem ouve a tecla não pode atravessar a janela nativa e derrubar o programa.
                        try { KeyDown?.Invoke(vk); }
                        catch (Exception) { }
                    }
                }
                else if (input.Message is WmKeyUp or WmSysKeyUp)
                {
                    filter.Up(vk);
                }
            }
        }
        if (msg == WmClose)
        {
            DestroyWindow(h);
            PostQuitMessage(0);
            return 0;
        }
        return DefWindowProcW(h, msg, w, l);
    }

    public void Dispose()
    {
        if (hwnd != 0)
            PostMessageW(hwnd, WmClose, 0, 0);
        hwnd = 0;
    }

    private delegate nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct WndClassEx
    {
        public uint cbSize, style;
        public nint lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public nint hInstance, hIcon, hCursor, hbrBackground;
        public char* lpszMenuName, lpszClassName;
        public nint hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice { public ushort usUsagePage, usUsage; public uint dwFlags; public nint hwndTarget; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader { public uint dwType, dwSize; public nint hDevice, wParam; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputKeyboard
    {
        public RawInputHeader header;
        public ushort MakeCode, Flags, Reserved, VKey;
        public uint Message, ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg { public nint hwnd; public uint message; public nint wParam, lParam; public uint time; public int x, y; }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial nint GetModuleHandleW(string? name);
    [LibraryImport("user32.dll")] private static partial ushort RegisterClassExW(ref WndClassEx wc);
    [LibraryImport("user32.dll")] private static partial nint CreateWindowExW(uint exStyle, char* cls, char* name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool RegisterRawInputDevices(ref RawInputDevice devices, uint count, uint size);
    [LibraryImport("user32.dll")] private static partial uint GetRawInputData(nint hRawInput, uint command, void* data, ref uint size, uint headerSize);
    [LibraryImport("user32.dll")] private static partial int GetMessageW(out Msg msg, nint hwnd, uint min, uint max);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool TranslateMessage(ref Msg msg);
    [LibraryImport("user32.dll")] private static partial nint DispatchMessageW(ref Msg msg);
    [LibraryImport("user32.dll")] private static partial nint DefWindowProcW(nint hwnd, uint msg, nint w, nint l);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DestroyWindow(nint hwnd);
    [LibraryImport("user32.dll")] private static partial void PostQuitMessage(int code);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool PostMessageW(nint hwnd, uint msg, nint w, nint l);
}
