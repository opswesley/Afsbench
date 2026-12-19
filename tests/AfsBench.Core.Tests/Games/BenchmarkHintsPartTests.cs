using AfsBench.Core.Benchmarks;
using AfsBench.Core.Hardware;
using Xunit;

namespace AfsBench.Core.Tests.Games;

public class BenchmarkHintsPartTests
{
    private const long Gb = 1L << 30;
    private static readonly DateTimeOffset T0 = new(2026, 12, 18, 22, 0, 0, TimeSpan.Zero);

    private static HardwareInventory Inv() => new(T0, null!, null!, [new CpuInfo("CPU", null, 4, 8, null, null, null, null, null, ["AVX2"])],
        [new MemoryModule("D0", 8 * Gb, "DDR4", 3200, 2133, null, null, null)], [new DiskInfo("HD", null, 1000 * Gb, "HDD", "SATA", null, null, null, null)],
        [new GpuInfo("NVIDIA GeForce RTX 5060", null, 8 * Gb, "560.00", new DateOnly(2026, 1, 10))], []);

    private static BenchmarkResult R(string testId, double score = 1000) => new("id", testId, "t", "c", T0, T0.AddMinutes(2), "Concluido", null,
        [score, score, score], score, 0.5, 60, 55, null, "CPU", "GPU");

    [Fact]
    public void TesteDeMemoria_LigaANotaAoXmpEAoPenteUnico()
    {
        var id = BenchmarkCatalog.All.First(b => b.Part == BenchmarkPart.Memoria).Id;
        var hints = BenchmarkHints.For(R(id), [], Inv());
        Assert.Contains(hints, h => h.StartsWith("Pode explicar a nota da memória") && h.Contains("XMP"));
        Assert.Contains(hints, h => h.Contains("canal único"));
    }

    [Fact]
    public void TesteDeDisco_ComHd_EDeGpu_ComDriverAntigo_EDeCpu_ComPoucosNucleos()
    {
        var disk = BenchmarkCatalog.All.First(b => b.Part == BenchmarkPart.Disco).Id;
        Assert.Contains(BenchmarkHints.For(R(disk), [], Inv()), h => h.StartsWith("Pode explicar a nota do disco"));
        var gpu = BenchmarkCatalog.All.First(b => b.Part == BenchmarkPart.Gpu).Id;
        Assert.Contains(BenchmarkHints.For(R(gpu), [], Inv()), h => h.Contains("driver da placa de vídeo é de 10/01/2026"));
        var cpu = BenchmarkCatalog.All.First(b => b.Part == BenchmarkPart.Cpu).Id;
        Assert.Contains(BenchmarkHints.For(R(cpu), [], Inv()), h => h.Contains("4 núcleos"));
    }

    [Fact]
    public void SemPecas_NaoAcrescentaNada_EResultadoBomContinuaSemAvisos()
    {
        var id = BenchmarkCatalog.All.First(b => b.Part == BenchmarkPart.Cpu).Id;
        Assert.Empty(BenchmarkHints.For(R(id), []));
    }
}
