// Adaptado de ResetExplode (MIT): Nvml.cs (SetPowerLimitMw, LockGpuClocks, ResetGpuClocks, PowerConstraintsMw, Explain).
// Mudanças: a nvml.dll é a que o NvmlReader já abriu por caminho absoluto; só a primeira placa NVIDIA (como no Reset).
using System.Runtime.InteropServices;
using AfsBench.Core.Optimization;

namespace AfsBench.Windows.Sensors;

/// <summary>
/// Limite de energia e teto de clock da placa NVIDIA pelo driver (NVML). Tudo dentro do que o driver aceita, e o
/// próprio driver volta ao padrão ao reiniciar o PC. Precisa de administrador.
/// </summary>
public sealed unsafe class NvmlTuner(NvmlReader reader) : IGpuTuner
{
    private nint Dev => reader.FirstDevice;

    private bool Fn(string name, out nint f) => NativeLibrary.TryGetExport(reader.Library, name, out f);

    /// <summary>Limites da placa; null se não for NVIDIA ou o driver não responder.</summary>
    public GpuLimits? Limits()
    {
        if (Dev == 0 || !Fn("nvmlDeviceGetPowerManagementLimitConstraints", out var cons) || !Fn("nvmlDeviceGetPowerManagementDefaultLimit", out var def)
            || !Fn("nvmlDeviceGetMaxClockInfo", out var clock))
            return null;
        uint min, max, dflt, mhz;
        if (((delegate* unmanaged<nint, uint*, uint*, int>)cons)(Dev, &min, &max) != 0 || ((delegate* unmanaged<nint, uint*, int>)def)(Dev, &dflt) != 0)
            return null;
        if (((delegate* unmanaged<nint, uint, uint*, int>)clock)(Dev, 0, &mhz) != 0)
            mhz = 3000;
        return new GpuLimits(min, max, dflt, mhz);
    }

    /// <summary>Limite de energia aplicado agora (mW).</summary>
    public uint? PowerLimitMw()
    {
        if (Dev == 0 || !Fn("nvmlDeviceGetEnforcedPowerLimit", out var f))
            return null;
        uint v;
        return ((delegate* unmanaged<nint, uint*, int>)f)(Dev, &v) == 0 ? v : null;
    }

    /// <summary>Aplica o perfil; devolve os problemas (lista vazia = tudo certo).</summary>
    public IReadOnlyList<string> Apply(GpuProfilePlan plan)
    {
        var problems = new List<string>();
        if (Explain(Call("nvmlDeviceSetPowerManagementLimit", f => ((delegate* unmanaged<nint, uint, int>)f)(Dev, plan.PowerMw))) is { } e1)
            problems.Add("energia: " + e1);
        var e2 = plan.ClockCapMhz is { } cap
            ? Explain(Call("nvmlDeviceSetGpuLockedClocks", f => ((delegate* unmanaged<nint, uint, uint, int>)f)(Dev, 210, cap)))
            : Explain(Call("nvmlDeviceResetGpuLockedClocks", f => ((delegate* unmanaged<nint, int>)f)(Dev)));
        if (e2 is not null)
            problems.Add("teto de clock: " + e2);
        return problems;
    }

    private int Call(string name, Func<nint, int> call) => Dev != 0 && Fn(name, out var f) ? call(f) : 13; // 13 = função não existe

    /// <summary>Traduz o código da NVML; null = deu certo.</summary>
    public static string? Explain(int code) => code switch
    {
        0 => null,
        2 => "valor fora do que a placa aceita",
        3 => "a placa não deixa mudar isso",
        4 => "precisa de administrador",
        13 => "o driver não tem essa função (driver antigo?)",
        _ => $"o driver recusou (código {code})",
    };
}
