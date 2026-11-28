using SharpGen.Runtime;
using Vortice.DXGI;

namespace AfsBench.Windows.Benchmarks;

/// <summary>
/// O driver de vídeo reiniciou no meio do teste (a tela pisca e volta). Depois disso a placa nunca mais termina os
/// quadros: sem esta conferência o teste ficava esperando para sempre com 100% de um núcleo, ou dava nota 0.
/// </summary>
public sealed class GpuDeviceLostException() : Exception(Text)
{
    public const string Text = "O driver de vídeo reiniciou no meio do teste (a tela piscou). O teste foi parado e nenhuma nota foi salva. " +
        "Se acontecer de novo, pode ser driver desatualizado, overclock instável ou a placa esquentando demais.";

    /// <summary>O resultado de uma chamada (ex.: Present) diz que a placa foi perdida.</summary>
    public static bool IsLost(Result result) =>
        result == ResultCode.DeviceRemoved || result == ResultCode.DeviceReset || result == ResultCode.DeviceHung;

    public static void ThrowIfLost(Result result)
    {
        if (IsLost(result))
            throw new GpuDeviceLostException();
    }
}
