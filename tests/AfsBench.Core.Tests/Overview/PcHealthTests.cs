using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Overview;

public sealed class PcHealthTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 21, 12, 0, 0, TimeSpan.Zero);

    private static HardwareInventory Inv(int ramRated = 3200, int ramNow = 2400, int hz = 60, int maxHz = 75, string disk = "Saudável",
        int? life = 88, DateOnly? driver = null) => new(Now,
        new OsInfo("Windows 11", "10", "26200", "x64"), new MotherboardInfo(null, null, null, null, null), [],
        [new MemoryModule("A", 8L << 30, "DDR4", ramRated, ramNow, null, "TEAM", null)],
        [new DiskInfo("SSD X", null, 480_000_000_000, "SSD", "SATA", disk, 33, null, null) { LifePercent = life }],
        [new GpuInfo("RTX 5060", null, 8L << 30, "32.0", driver ?? new DateOnly(2026, 10, 1))],
        [new MonitorInfo("AOC", "24", null, 1920, 1080, hz, maxHz, null)]);

    private static SensorSnapshot Temps(double cpu, double gpu) => new(Now,
    [
        new SensorReading("c", "cpu", "CPU", "CPU", SensorKind.Temperature, "CPU Package", cpu, "°C"),
        new SensorReading("g", "gpu", "GPU", "GPU", SensorKind.Temperature, "GPU Core", gpu, "°C"),
    ]);

    private static IReadOnlyList<HealthItem> Check(HardwareInventory? inv = null, SensorSnapshot? snap = null, IReadOnlyList<TestRecord>? tests = null) =>
        PcHealth.Check(inv ?? Inv(), snap ?? Temps(45, 40), 87, 83, tests ?? [], Now);

    [Fact]
    public void CoolPc_TemperaturesOk_AndTheTipsItShouldGive()
    {
        var items = Check();
        Assert.Equal(HealthLevel.Ok, items.Single(i => i.Title == "Temperatura do processador").Level);
        Assert.Contains(items, i => i.Title == "Monitor" && i.Detail.Contains("75 Hz"));
        Assert.Contains(items, i => i.Title == "Memória RAM" && i.Detail.Contains("3200") && i.Detail.Contains("2400"));
        Assert.Contains(items, i => i.Title == "Discos" && i.Detail.Contains("88% de vida"));
        Assert.Equal(HealthLevel.SemDado, items.Single(i => i.Title == "Erros de hardware").Level);
    }

    [Fact]
    public void HotIdle_IsAttention_NearTheLimit_IsAProblem()
    {
        Assert.Equal(HealthLevel.Atencao, Check(snap: Temps(70, 40)).Single(i => i.Title == "Temperatura do processador").Level);
        Assert.Equal(HealthLevel.Problema, Check(snap: Temps(84, 40)).Single(i => i.Title == "Temperatura do processador").Level);
    }

    [Fact]
    public void NoSensor_SaysSoInsteadOfGuessing()
    {
        var items = PcHealth.Check(Inv(), null, 87, 83, [], Now);
        Assert.All(items.Where(i => i.Title.StartsWith("Temperatura")), i => Assert.Equal(HealthLevel.SemDado, i.Level));
    }

    [Fact]
    public void DiskWarning_OldDriver_AndStressErrors_AreFlagged()
    {
        var test = new TestRecord("x", "Extremo: CPU", "Concluido", null, Now.AddDays(-1), Now.AddDays(-1).AddMinutes(10), 87, 83, 102, 0, 2, 0, [],
            null, null, null, null, null);
        var items = Check(Inv(disk: "Crítico", driver: new DateOnly(2024, 1, 1)), tests: [test]);
        Assert.Contains(items, i => i.Level == HealthLevel.Problema && i.Title == "Disco");
        Assert.Contains(items, i => i.Level == HealthLevel.Atencao && i.Title == "Driver de vídeo");
        Assert.Contains(items, i => i.Level == HealthLevel.Problema && i.Title == "Erros de hardware");
    }

    private static TestRecord Stress(string outcome, string? reason, int daysAgo, double minutes) =>
        new("x", "Extremo: CPU", outcome, reason, Now.AddDays(-daysAgo), Now.AddDays(-daysAgo).AddMinutes(minutes), 87, 83, 102, 0, 0, 0, [],
            null, null, null, null, null);

    private static HealthItem Errors(params TestRecord[] tests) => Check(tests: tests).Single(i => i.Title == "Erros de hardware");

    [Theory]
    [InlineData("Abortado", "A CPU já está quente (80 °C). Espere esfriar abaixo de 75 °C.")]
    [InlineData("Erro", "A memória não foi testada.")]
    [InlineData("Interrompido", "Teste parado pelo usuário.")]
    public void RefusedFailedOrBarelyStartedStress_IsNotGreen(string outcome, string reason)
    {
        var ran = Stress("Concluido", null, daysAgo: 5, minutes: 10);
        var after = Stress(outcome, reason, daysAgo: 1, minutes: 0.1);
        Assert.Equal(HealthLevel.SemDado, Errors(after).Level);
        // Cai no último teste que rodou de verdade.
        Assert.Contains(Now.AddDays(-5).ToLocalTime().ToString("dd/MM"), Errors(ran, after).Detail);
    }

    [Fact]
    public void HeatAbort_IsAttention_AndALongUserStopCounts()
    {
        var hot = Errors(Stress("Abortado", "CPU chegou a 86 °C (limite 85 °C).", 1, 0.7));
        Assert.Equal(HealthLevel.Atencao, hot.Level);
        Assert.Contains("86 °C", hot.Detail);
        Assert.Equal(HealthLevel.Ok, Errors(Stress("Interrompido", "Teste parado pelo usuário.", 1, 5)).Level);
    }

    [Fact]
    public void EverythingSet_NoMonitorOrRamTip()
    {
        var items = Check(Inv(ramRated: 2400, ramNow: 2400, hz: 75, maxHz: 75));
        Assert.DoesNotContain(items, i => i.Title is "Monitor" or "Memória RAM");
    }

    [Theory]
    [InlineData(59, 60)]
    [InlineData(143, 144)]
    [InlineData(1, 60)]
    public void Monitor_MesmaTaxaOuAbsurda_NaoAvisa(int now, int max)
    {
        var items = Check(Inv(ramRated: 2400, ramNow: 2400, hz: now, maxHz: max));
        Assert.DoesNotContain(items, i => i.Title == "Monitor");
    }
}
