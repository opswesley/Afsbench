using System.Runtime.InteropServices;

namespace AfsBench.Windows.Devices;

/// <summary>
/// Arrastar arquivos do Explorer para a janela. O AfsBench roda como administrador e o Windows bloqueia o arrastar
/// normal (OLE) de um programa comum para um de administrador. Aqui a janela usa o jeito antigo (WM_DROPFILES) e libera
/// só essa mensagem e as duas que o Windows usa para entregá-la; nenhuma outra mensagem de fora passa.
/// </summary>
public static partial class FileDropNative
{
    public const uint WmDropFiles = 0x0233;
    private const uint WmCopyData = 0x004A, WmCopyGlobalData = 0x0049, MsgfltAllow = 1;

    public static void Enable(nint hwnd)
    {
        // Sem o alvo OLE da janela o Explorer entrega pelo WM_DROPFILES.
        _ = RevokeDragDrop(hwnd);
        foreach (var msg in new[] { WmDropFiles, WmCopyData, WmCopyGlobalData })
            ChangeWindowMessageFilterEx(hwnd, msg, MsgfltAllow, 0);
        DragAcceptFiles(hwnd, true);
    }

    /// <summary>Caminhos de um WM_DROPFILES (no máximo 50) e libera a memória da mensagem.</summary>
    public static unsafe IReadOnlyList<string> Read(nint hDrop)
    {
        var files = new List<string>();
        try
        {
            var count = DragQueryFileW(hDrop, 0xFFFFFFFF, null, 0);
            for (uint i = 0; i < count && i < 50; i++)
            {
                var len = DragQueryFileW(hDrop, i, null, 0);
                if (len == 0 || len > 32_767)
                    continue;
                var buffer = new char[len + 1];
                fixed (char* p = buffer)
                {
                    if (DragQueryFileW(hDrop, i, p, (uint)buffer.Length) > 0)
                        files.Add(new string(p, 0, (int)len));
                }
            }
        }
        finally
        {
            DragFinish(hDrop);
        }
        return files;
    }

    [LibraryImport("ole32.dll")]
    private static partial int RevokeDragDrop(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChangeWindowMessageFilterEx(nint hwnd, uint message, uint action, nint changeInfo);

    [LibraryImport("shell32.dll")]
    private static partial void DragAcceptFiles(nint hwnd, [MarshalAs(UnmanagedType.Bool)] bool accept);

    [LibraryImport("shell32.dll", EntryPoint = "DragQueryFileW")]
    private static unsafe partial uint DragQueryFileW(nint hDrop, uint index, char* file, uint size);

    [LibraryImport("shell32.dll")]
    private static partial void DragFinish(nint hDrop);
}
