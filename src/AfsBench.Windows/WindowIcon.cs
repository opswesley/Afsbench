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

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint ExtractIconExW(string file, int index, ref nint large, ref nint small, uint count);
}
