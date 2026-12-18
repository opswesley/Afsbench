using AfsBench.Core.Ai;
using AfsBench.Core.Sensors;
using Xunit;

namespace AfsBench.Core.Tests.Ai;

public class AiLiveContextTests
{
    private static SensorReading R(string type, SensorKind kind, string name, double? v, string unit) =>
        new($"{type}/{name}", type, type, type, kind, name, v, unit);

    [Fact]
    public void Live_ResumeTemperaturaEUsoDeCpuGpuEMemoria()
    {
        var snap = new SensorSnapshot(DateTimeOffset.Now,
        [
            R("CPU", SensorKind.Temperature, "CPU Package", 61, "°C"),
            R("CPU", SensorKind.Load, "CPU Total", 23, "%"),
            R("GPU", SensorKind.Temperature, "GPU Core", 55, "°C"),
            R("GPU", SensorKind.Load, "GPU Core", 8, "%"),
            R("Memória", SensorKind.Load, "Memory", 47, "%"),
        ]);
        var t = AiContext.Live(snap);
        Assert.Contains("CPU temperatura 61", t);
        Assert.Contains("CPU uso 23%", t);
        Assert.Contains("Placa de vídeo temperatura 55", t);
        Assert.Contains("Memória em uso 47%", t);
    }

    [Fact]
    public void Live_SemLeituras_FicaVazio()
    {
        Assert.Equal("", AiContext.Live(null));
        Assert.Equal("", AiContext.Live(new SensorSnapshot(DateTimeOffset.Now, [])));
    }
}
