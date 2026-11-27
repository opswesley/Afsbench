using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;

namespace AfsBench.Core.Tests.Hardware;

public class DiskSensorEnricherTests
{
    private static SensorReading Disk(string model, SensorKind kind, string name, double? value, string id = "/ssd/0") =>
        new($"{id}/{name}", id, model, "Disco", kind, name, value, "");

    private static HardwareInventory Inventory(params DiskInfo[] disks) => SampleInventory.Create() with { Disks = disks };

    private static DiskInfo Ssd() => new("GIGABYTE GP-GSTFS31480GNTD", "SN1", 480_103_981_056, "SSD", "SATA", "Saudável", null, null, null);
    private static DiskInfo Hdd() => new("ST2000DM008-2UB102", "ZFL", 2_000_398_934_016, "HDD", "SATA", "Saudável", null, null, null);

    [Fact]
    public void Enrich_FillsSsdDataFromSensors()
    {
        var snapshot = new SensorSnapshot(DateTimeOffset.Now,
        [
            Disk("GIGABYTE GP-GSTFS31480GNTD", SensorKind.Other, "Life", 88),
            Disk("GIGABYTE GP-GSTFS31480GNTD", SensorKind.Temperature, "Temperature", 33),
            Disk("GIGABYTE GP-GSTFS31480GNTD", SensorKind.Other, "Power On Hours", 11893),
            Disk("GIGABYTE GP-GSTFS31480GNTD", SensorKind.Data, "Data Written", 48687),
        ]);

        var disk = DiskSensorEnricher.Enrich(Inventory(Ssd()), snapshot).Disks[0];

        Assert.Equal(88, disk.LifePercent);
        Assert.Equal(33, disk.TemperatureC);
        Assert.Equal(11893, disk.PowerOnHours);
        Assert.Equal(48687, disk.DataWrittenGb);
    }

    [Fact]
    public void Enrich_MatchesByModel_CaseInsensitive()
    {
        var snapshot = new SensorSnapshot(DateTimeOffset.Now, [Disk("st2000dm008-2ub102 ", SensorKind.Temperature, "Temperature", 35, "/hdd/1")]);
        var result = DiskSensorEnricher.Enrich(Inventory(Ssd(), Hdd()), snapshot);
        Assert.Null(result.Disks[0].TemperatureC);
        Assert.Equal(35, result.Disks[1].TemperatureC);
    }

    // HD numa case USB: o Windows chama de "Mass Storage Device", os sensores leem o modelo real.
    [Fact]
    public void Enrich_UsbGenericName_MatchesBySize_AndUsesRealModel()
    {
        var usb = new DiskInfo("Mass Storage Device", null, 500_107_862_016, null, "USB", "Saudável", null, null, null);
        var snapshot = new SensorSnapshot(DateTimeOffset.Now,
        [
            Disk("WDC WD5000BEVT-00A0RT0", SensorKind.Data, "Total Space", 500.10785, "/hdd/2"),
            Disk("WDC WD5000BEVT-00A0RT0", SensorKind.Temperature, "Temperature", 35, "/hdd/2"),
            Disk("WDC WD5000BEVT-00A0RT0", SensorKind.Other, "Power On Hours", 19436, "/hdd/2"),
        ]);

        var disk = DiskSensorEnricher.Enrich(Inventory(usb), snapshot).Disks[0];

        Assert.Equal("WDC WD5000BEVT-00A0RT0", disk.Model);
        Assert.Equal(35, disk.TemperatureC);
        Assert.Equal(19436, disk.PowerOnHours);
    }

    // Dois discos sem nome casando e do mesmo tamanho: ambíguo, não liga nenhum (melhor "sem leitura" que dado trocado).
    [Fact]
    public void Enrich_AmbiguousSize_DoesNotGuess()
    {
        var a = new DiskInfo("Mass Storage Device", null, 500_107_862_016, null, "USB", null, null, null, null);
        var b = new DiskInfo("Mass Storage Device", null, 500_107_862_016, null, "USB", null, null, null, null);
        var snapshot = new SensorSnapshot(DateTimeOffset.Now,
        [
            Disk("WDC A", SensorKind.Data, "Total Space", 500.10785, "/hdd/2"),
            Disk("WDC A", SensorKind.Temperature, "Temperature", 35, "/hdd/2"),
            Disk("WDC B", SensorKind.Data, "Total Space", 500.10785, "/hdd/3"),
            Disk("WDC B", SensorKind.Temperature, "Temperature", 40, "/hdd/3"),
        ]);

        var result = DiskSensorEnricher.Enrich(Inventory(a, b), snapshot);

        Assert.All(result.Disks, d => Assert.Null(d.TemperatureC));
    }

    [Fact]
    public void Enrich_NoSnapshot_KeepsInventory()
    {
        var inv = Inventory(Ssd());
        Assert.Same(inv, DiskSensorEnricher.Enrich(inv, null));
    }

    [Fact]
    public void Enrich_NullSensorValue_KeepsWmiValue()
    {
        var snapshot = new SensorSnapshot(DateTimeOffset.Now, [Disk("GIGABYTE GP-GSTFS31480GNTD", SensorKind.Temperature, "Temperature", null)]);
        var disk = DiskSensorEnricher.Enrich(Inventory(Ssd() with { TemperatureC = 30 }), snapshot).Disks[0];
        Assert.Equal(30, disk.TemperatureC);
    }

    [Fact]
    public void Enrich_DoisDiscosDoMesmoModelo_NaoTrocaNemAtribui()
    {
        var snapshot = new SensorSnapshot(DateTimeOffset.Now,
        [
            Disk("GIGABYTE GP-GSTFS31480GNTD", SensorKind.Temperature, "Temperature", 33, "/ssd/0"),
            Disk("GIGABYTE GP-GSTFS31480GNTD", SensorKind.Temperature, "Temperature", 70, "/ssd/1"),
        ]);
        var result = DiskSensorEnricher.Enrich(Inventory(Ssd(), Ssd() with { SerialNumber = "SN2" }), snapshot);
        Assert.All(result.Disks, d => Assert.Null(d.TemperatureC));
    }
}

public class DiskHealthTests
{
    private static DiskInfo Disk(string? windows = "Saudável", int? life = null) =>
        new("SSD", null, 1, "SSD", "SATA", windows, null, null, null) { LifePercent = life };

    [Fact] public void Healthy() => Assert.Equal("Saudável", DiskHealth.Evaluate(Disk(life: 88)).Status);
    [Fact] public void LowLife_IsAttention() => Assert.Equal("Atenção", DiskHealth.Evaluate(Disk(life: 15)).Status);
    [Fact] public void VeryLowLife_IsCritical() => Assert.Equal("Crítico", DiskHealth.Evaluate(Disk(life: 4)).Status);
    [Fact] public void WindowsWarning_Wins() => Assert.Equal("Atenção", DiskHealth.Evaluate(Disk("Atenção", 90)).Status);
    [Fact] public void Reason_MentionsLife() => Assert.Equal("vida restante baixa (15%)", DiskHealth.Evaluate(Disk(life: 15)).Reason);
    [Fact] public void Unknown_WhenNothingReported() => Assert.Null(DiskHealth.Evaluate(Disk(windows: null)).Status);
}
