// Adaptado de ResetExplode (MIT): Optimizer.cs (CleanMemory, só a parte da memória em espera).
// Mudanças: não "enxuga" a memória dos programas abertos (isso faz eles engasgarem depois), estrutura do privilégio
// com o alinhamento certo do Windows (LUID de 4 em 4 bytes).
using System.ComponentModel;
using System.Runtime.InteropServices;
using AfsBench.Windows.Testing;

namespace AfsBench.Windows.Optimization;

/// <summary>
/// Libera a memória em espera (o mesmo que o ISLC faz): o Windows guarda arquivos lidos recentemente na RAM "por via
/// das dúvidas"; em PC com pouca RAM isso pode faltar para o jogo e causar travadinhas. Não fecha nada, não muda
/// configuração e não precisa desfazer: o Windows volta a encher aos poucos sozinho. Precisa de administrador.
/// </summary>
public static partial class StandbyMemory
{
    private const int SystemMemoryListInformation = 80, MemoryPurgeStandbyList = 4;

    /// <summary>Quanto ficou livre a mais (bytes), ou o motivo de não ter dado.</summary>
    public static (long FreedBytes, string? Error) Purge()
    {
        var before = MemoryStatus.AvailablePhysicalBytes();
        try
        {
            EnablePrivilege("SeProfileSingleProcessPrivilege");
            var command = MemoryPurgeStandbyList;
            var status = NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int));
            if (status != 0)
                return (0, $"o Windows recusou (código 0x{status:X8})");
        }
        catch (Win32Exception ex)
        {
            return (0, ex.Message);
        }
        return (Math.Max(0, MemoryStatus.AvailablePhysicalBytes() - before), null);
    }

    /// <summary>Quanto está na memória em espera agora (o "Em cache" do Gerenciador de Tarefas), ou null se o Windows não disser.</summary>
    public static long? StandbyBytes()
    {
        var info = new MemoryListInfo();
        if (NtQuerySystemInformation(SystemMemoryListInformation, ref info, Marshal.SizeOf<MemoryListInfo>(), out _) != 0)
            return null;
        ulong pages = 0;
        for (var i = 0; i < 8; i++)
            pages += (ulong)info.StandbyByPriority(i);
        return (long)pages * Environment.SystemPageSize;
    }

    // SYSTEM_MEMORY_LIST_INFORMATION (contagens em páginas).
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryListInfo
    {
        public nuint Zero, Free, Modified, ModifiedNoWrite, Bad;
        public nuint S0, S1, S2, S3, S4, S5, S6, S7;
        public nuint R0, R1, R2, R3, R4, R5, R6, R7;
        public nuint ModifiedPageFile;

        public readonly nuint StandbyByPriority(int i) => i switch
        {
            0 => S0, 1 => S1, 2 => S2, 3 => S3, 4 => S4, 5 => S5, 6 => S6, _ => S7,
        };
    }

    [LibraryImport("ntdll.dll")]
    private static partial int NtQuerySystemInformation(int infoClass, ref MemoryListInfo info, int length, out int returned);

    private static void EnablePrivilege(string name)
    {
        if (!OpenProcessToken(GetCurrentProcess(), 0x0020 | 0x0008, out var token)) // TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY
            throw new Win32Exception();
        try
        {
            if (!LookupPrivilegeValueW(null, name, out var luid))
                throw new Win32Exception();
            var tp = new TokenPrivileges { Count = 1, Luid = luid, Attributes = 2 }; // SE_PRIVILEGE_ENABLED
            if (!AdjustTokenPrivileges(token, false, ref tp, 0, 0, 0) || Marshal.GetLastPInvokeError() != 0)
                throw new Win32Exception("o Windows não deu a permissão para liberar memória (é preciso administrador)");
        }
        finally
        {
            CloseHandle(token);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct Luid { public uint Low; public int High; }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct TokenPrivileges { public uint Count; public Luid Luid; public uint Attributes; }

    [LibraryImport("ntdll.dll")]
    private static partial int NtSetSystemInformation(int infoClass, ref int info, int length);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint access, out nint token);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool LookupPrivilegeValueW(string? system, string name, out Luid luid);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustTokenPrivileges(nint token, [MarshalAs(UnmanagedType.Bool)] bool disableAll, ref TokenPrivileges state,
        uint length, nint previous, nint returnLength);
}
