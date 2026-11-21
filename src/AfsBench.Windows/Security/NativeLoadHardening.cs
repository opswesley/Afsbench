using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]

namespace AfsBench.Windows.Security;

/// <summary>
/// O programa roda como administrador: DLLs nativas só podem vir da pasta do programa ou do System32,
/// nunca da pasta atual, de pastas temporárias ou do PATH (evita sequestro de DLL).
/// </summary>
public static partial class NativeLoadHardening
{
    private const uint LoadLibrarySearchApplicationDir = 0x00000200;
    private const uint LoadLibrarySearchSystem32 = 0x00000800;

    public static void Apply()
    {
        if (!SetDefaultDllDirectories(LoadLibrarySearchApplicationDir | LoadLibrarySearchSystem32))
            throw new InvalidOperationException("Não foi possível restringir a busca de DLLs nativas.");
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetDefaultDllDirectories(uint directoryFlags);
}
