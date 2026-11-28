using AfsBench.Windows.Benchmarks;
using SharpGen.Runtime;
using Vortice.DXGI;

namespace AfsBench.Windows.Tests.Benchmarks;

public class GpuDeviceLostTests
{
    // Driver reiniciado, placa travada ou reiniciada: o teste para com a explicação, em vez de esperar para sempre.
    [Fact]
    public void DriverReset_IsTreatedAsLost()
    {
        Assert.True(GpuDeviceLostException.IsLost(ResultCode.DeviceRemoved));
        Assert.True(GpuDeviceLostException.IsLost(ResultCode.DeviceReset));
        Assert.True(GpuDeviceLostException.IsLost(ResultCode.DeviceHung));
        Assert.Throws<GpuDeviceLostException>(() => GpuDeviceLostException.ThrowIfLost(ResultCode.DeviceRemoved));
    }

    // "Ainda desenhando" (a tela não liberou o quadro) é normal e não pode parar o teste.
    [Fact]
    public void NormalResults_AreNotLost()
    {
        Assert.False(GpuDeviceLostException.IsLost(Result.Ok));
        Assert.False(GpuDeviceLostException.IsLost(ResultCode.WasStillDrawing));
    }
}
