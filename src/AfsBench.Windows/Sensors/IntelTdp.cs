using System.Reflection;
using LibreHardwareMonitor.Hardware;

namespace AfsBench.Windows.Sensors;

/// <summary>
/// TDP que o processador Intel informa (registro MSR_PKG_POWER_INFO, 0x614, em unidades do registro 0x606).
/// O LibreHardwareMonitor não publica esse valor, então usamos o leitor de registros interno dele (via PawnIO).
/// Qualquer falha (AMD, versão nova da biblioteca, sem driver) devolve null e o programa só não confere o consumo.
/// </summary>
internal static class IntelTdp
{
    private const uint PowerUnitMsr = 0x606;
    private const uint PackagePowerInfoMsr = 0x614;

    public static double? Read(IHardware cpu)
    {
        try
        {
            if (cpu.GetType().FullName != "LibreHardwareMonitor.Hardware.Cpu.IntelCpu")
                return null;
            var module = cpu.GetType().GetField("_pawnModule", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(cpu);
            var read = module?.GetType().GetMethod("ReadMsr", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                [typeof(uint), typeof(ulong).MakeByRefType()]);
            if (module is null || read is null)
                return null;

            ulong Msr(uint index)
            {
                var args = new object[] { index, 0UL };
                return read.Invoke(module, args) is true ? (ulong)args[1] : 0;
            }

            var unitBits = (int)(Msr(PowerUnitMsr) & 0xF);
            var tdp = (Msr(PackagePowerInfoMsr) & 0x7FFF) / (double)(1 << unitBits);
            return tdp is >= 1 and <= 1000 ? tdp : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
