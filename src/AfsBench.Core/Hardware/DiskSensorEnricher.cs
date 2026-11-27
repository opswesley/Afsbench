using AfsBench.Core.Sensors;

namespace AfsBench.Core.Hardware;

/// <summary>
/// Completa os discos do inventário com o que os sensores leem direto do disco (SMART):
/// vida restante, temperatura, horas ligado e total gravado — a mesma fonte da tela de Sensores.
/// Liga disco e sensores pelo modelo; se o nome não bater (HD em case USB vira "Mass Storage Device"),
/// tenta pelo tamanho, mas só quando há um único candidato — na dúvida, não liga.
/// </summary>
public static class DiskSensorEnricher
{
    private const double SizeTolerance = 0.01;

    public static HardwareInventory Enrich(HardwareInventory inventory, SensorSnapshot? snapshot)
    {
        if (snapshot is null)
            return inventory;

        var devices = snapshot.Readings
            .Where(r => r.ComponentType == "Disco")
            .GroupBy(r => r.ComponentId)
            .Select(g => g.ToList())
            .ToList();

        var matches = new Dictionary<int, List<SensorReading>>();
        var used = new HashSet<List<SensorReading>>();

        for (var i = 0; i < inventory.Disks.Count; i++)
        {
            var model = inventory.Disks[i].Model.Trim();
            bool SameModel(string other) => string.Equals(other.Trim(), model, StringComparison.OrdinalIgnoreCase);
            // Dois discos do mesmo modelo: o nome não diz qual é qual (temperatura e vida trocariam de lugar). Sem serial
            // nos sensores, só liga por nome quando o modelo é único dos dois lados; senão fica para o tamanho.
            var byName = inventory.Disks.Count(x => SameModel(x.Model)) == 1 && devices.Count(d => SameModel(d[0].ComponentName)) == 1
                ? devices.FirstOrDefault(d => !used.Contains(d) && SameModel(d[0].ComponentName))
                : null;
            if (byName is not null)
            {
                matches[i] = byName;
                used.Add(byName);
            }
        }

        var unmatchedDisks = Enumerable.Range(0, inventory.Disks.Count).Where(i => !matches.ContainsKey(i)).ToList();
        var unmatchedDevices = devices.Where(d => !used.Contains(d)).ToList();
        foreach (var i in unmatchedDisks)
        {
            var sizeGb = inventory.Disks[i].SizeBytes / 1e9;
            var candidates = unmatchedDevices.Where(d => SameSize(d, sizeGb)).ToList();
            var rivals = unmatchedDisks.Count(j => unmatchedDevices.Any(d => SameSize(d, inventory.Disks[j].SizeBytes / 1e9)
                                                                            && candidates.Contains(d)));
            if (candidates.Count == 1 && rivals == 1)
                matches[i] = candidates[0];
        }

        return inventory with
        {
            Disks = inventory.Disks.Select((d, i) => matches.TryGetValue(i, out var r) ? Apply(d, r) : d).ToList(),
        };
    }

    private static bool SameSize(List<SensorReading> device, double sizeGb) =>
        device.FirstOrDefault(r => r.Name == "Total Space")?.Value is { } total && sizeGb > 0 &&
        Math.Abs(total - sizeGb) / sizeGb <= SizeTolerance;

    private static DiskInfo Apply(DiskInfo disk, List<SensorReading> readings)
    {
        double? Value(string name) => readings.FirstOrDefault(r => r.Name == name)?.Value;

        return disk with
        {
            Model = readings[0].ComponentName.Trim(),
            LifePercent = (int?)Value("Life") ?? disk.LifePercent,
            TemperatureC = (int?)Value("Temperature") ?? disk.TemperatureC,
            PowerOnHours = (int?)Value("Power On Hours") ?? disk.PowerOnHours,
            DataWrittenGb = Value("Data Written") ?? disk.DataWrittenGb,
        };
    }
}
