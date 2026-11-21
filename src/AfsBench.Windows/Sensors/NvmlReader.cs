// Adaptado de ResetExplode (MIT): Nvml.cs (só leitura do motivo de corte de clock).
using System.Runtime.InteropServices;

namespace AfsBench.Windows.Sensors;

/// <summary>
/// Pergunta ao driver da NVIDIA (NVML) se a placa está cortando clock por calor. Só leitura: nada de mudar
/// limite de energia ou clock. A DLL é carregada por caminho absoluto (System32 ou a pasta NVSMI do driver),
/// nunca pela busca padrão do Windows. Sem NVIDIA ou sem NVML: tudo devolve null.
/// </summary>
public sealed unsafe class NvmlReader : IDisposable
{
    // Bits de nvmlClocksEventReasons: 0x20 = térmico por software, 0x40 = térmico por hardware;
    // 0x04 = limite de energia (power cap), 0x80 = freio de energia por hardware.
    private const ulong ThermalReasons = 0x20 | 0x40;
    private const ulong PowerReasons = 0x04 | 0x80;

    private readonly nint lib;
    private readonly delegate* unmanaged<int> shutdown;
    private readonly delegate* unmanaged<nint, ulong*, int> reasons;
    private readonly nint[] devices = [];

    private NvmlReader(nint lib, delegate* unmanaged<int> shutdown, delegate* unmanaged<nint, ulong*, int> reasons, nint[] devices)
    {
        this.lib = lib;
        this.shutdown = shutdown;
        this.reasons = reasons;
        this.devices = devices;
    }

    public static NvmlReader? TryOpen()
    {
        foreach (var path in Candidates())
        {
            if (!File.Exists(path) || !NativeLibrary.TryLoad(path, out var lib))
                continue;
            try
            {
                if (Open(lib) is { } reader)
                    return reader;
            }
            catch (Exception) { /* DLL velha ou diferente: tenta a próxima */ }
            NativeLibrary.Free(lib);
        }
        return null;
    }

    private static IEnumerable<string> Candidates()
    {
        yield return Path.Combine(Environment.SystemDirectory, "nvml.dll");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvml.dll");
    }

    private static NvmlReader? Open(nint lib)
    {
        if (!NativeLibrary.TryGetExport(lib, "nvmlInit_v2", out var init)
            || !NativeLibrary.TryGetExport(lib, "nvmlShutdown", out var shut)
            || !NativeLibrary.TryGetExport(lib, "nvmlDeviceGetCount_v2", out var count)
            || !NativeLibrary.TryGetExport(lib, "nvmlDeviceGetHandleByIndex_v2", out var byIndex))
            return null;
        // Nome novo (drivers recentes) e antigo; os bits são os mesmos.
        if (!NativeLibrary.TryGetExport(lib, "nvmlDeviceGetCurrentClocksEventReasons", out var why)
            && !NativeLibrary.TryGetExport(lib, "nvmlDeviceGetCurrentClocksThrottleReasons", out why))
            return null;

        if (((delegate* unmanaged<int>)init)() != 0)
            return null;
        uint n;
        if (((delegate* unmanaged<uint*, int>)count)(&n) != 0 || n == 0)
        {
            ((delegate* unmanaged<int>)shut)();
            return null;
        }
        var handles = new List<nint>();
        for (uint i = 0; i < n && i < 8; i++)
        {
            nint h;
            if (((delegate* unmanaged<uint, nint*, int>)byIndex)(i, &h) == 0)
                handles.Add(h);
        }
        return new NvmlReader(lib, (delegate* unmanaged<int>)shut, (delegate* unmanaged<nint, ulong*, int>)why, [.. handles]);
    }

    /// <summary>A nvml.dll aberta (por caminho absoluto) e a primeira placa NVIDIA, para o <see cref="NvmlTuner"/>.</summary>
    internal nint Library => lib;
    internal nint FirstDevice => devices.Length > 0 ? devices[0] : 0;

    /// <summary>Alguma placa NVIDIA está cortando clock por calor agora? null quando o driver não responde.</summary>
    public bool? ThermalThrottle() => AnyReason(ThermalReasons);

    /// <summary>Alguma placa NVIDIA está segurando o clock no limite de energia? null quando o driver não responde.</summary>
    public bool? PowerLimited() => AnyReason(PowerReasons);

    private bool? AnyReason(ulong mask)
    {
        bool? any = null;
        foreach (var d in devices)
        {
            ulong r;
            if (reasons(d, &r) != 0)
                continue;
            any = (any ?? false) || (r & mask) != 0;
        }
        return any;
    }

    /// <summary>
    /// Ficha da primeira placa NVIDIA (só leitura, para a aba da placa de vídeo). Cada campo é null quando o driver
    /// não tem a função ou não respondeu.
    /// </summary>
    public NvmlDetails? Details()
    {
        if (devices.Length == 0)
            return null;
        var d = devices[0];
        uint? U(string export)
        {
            if (!NativeLibrary.TryGetExport(lib, export, out var f))
                return null;
            uint v;
            return ((delegate* unmanaged<nint, uint*, int>)f)(d, &v) == 0 ? v : null;
        }
        uint? Clock(uint type)
        {
            if (!NativeLibrary.TryGetExport(lib, "nvmlDeviceGetMaxClockInfo", out var f))
                return null;
            uint v;
            return ((delegate* unmanaged<nint, uint, uint*, int>)f)(d, type, &v) == 0 ? v : null;
        }
        string? vbios = null;
        if (NativeLibrary.TryGetExport(lib, "nvmlDeviceGetVbiosVersion", out var vb))
        {
            var buffer = stackalloc byte[64];
            if (((delegate* unmanaged<nint, byte*, uint, int>)vb)(d, buffer, 64) == 0)
                vbios = Marshal.PtrToStringAnsi((nint)buffer);
        }
        // Clocks: 0 = núcleo, 2 = memória. Limites de energia em miliwatts.
        return new NvmlDetails(U("nvmlDeviceGetCurrPcieLinkGeneration"), U("nvmlDeviceGetCurrPcieLinkWidth"),
            U("nvmlDeviceGetMaxPcieLinkGeneration"), U("nvmlDeviceGetMaxPcieLinkWidth"),
            U("nvmlDeviceGetPowerManagementLimit") / 1000.0, U("nvmlDeviceGetPowerManagementDefaultLimit") / 1000.0,
            vbios, Clock(0), Clock(2));
    }

    public void Dispose()
    {
        try { shutdown(); }
        catch (Exception) { /* já fechada */ }
        NativeLibrary.Free(lib);
    }
}

/// <summary>Ficha da placa NVIDIA lida do driver. PCIe: geração e largura (x8, x16) agora e no máximo.</summary>
public sealed record NvmlDetails(uint? PcieGen, uint? PcieWidth, uint? PcieGenMax, uint? PcieWidthMax,
    double? PowerLimitW, double? PowerDefaultW, string? Vbios, uint? MaxCoreMHz, uint? MaxMemMHz);
