using System.Collections.ObjectModel;
using AfsBench.Core.Formatting;
using AfsBench.Core.Sensors;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

public sealed partial class SensorRowViewModel(string id, string name) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    [ObservableProperty] public partial string ValueText { get; set; } = Units.NoReading;
}

public sealed class SensorGroup(string componentName, string componentType)
{
    public string ComponentName { get; } = componentName;
    public string Title { get; } = $"{componentType} · {componentName}";
    public ObservableCollection<SensorRowViewModel> Rows { get; } = [];
}

/// <summary>
/// Lista de sensores ao vivo. A cada leitura só o texto das linhas existentes muda;
/// a lista não é recriada (sem piscar, sem custo de layout).
/// </summary>
public sealed class SensorsViewModel(Action<Action> postToUi) : ObservableObject
{
    private MonitoringEngine? engine;

    public ObservableCollection<SensorGroup> Groups { get; } = [];

    public void Attach(MonitoringEngine monitoringEngine)
    {
        engine = monitoringEngine;
        engine.SnapshotReady += snapshot => postToUi(() => Apply(snapshot));
    }

    public void Apply(SensorSnapshot snapshot)
    {
        var byComponent = snapshot.Readings.GroupBy(r => r.ComponentName).ToList();

        foreach (var stale in Groups.Where(g => byComponent.All(c => c.Key != g.ComponentName)).ToList())
            Groups.Remove(stale);

        foreach (var component in byComponent)
        {
            var group = Groups.FirstOrDefault(g => g.ComponentName == component.Key);
            if (group is null)
            {
                group = new SensorGroup(component.Key, component.First().ComponentType);
                Groups.Add(group);
            }
            UpdateRows(group, component.ToList());
        }
    }

    private static void UpdateRows(SensorGroup group, List<SensorReading> readings)
    {
        var ids = readings.Select(r => r.Id).ToHashSet();
        for (var i = group.Rows.Count - 1; i >= 0; i--)
            if (!ids.Contains(group.Rows[i].Id))
                group.Rows.RemoveAt(i);

        foreach (var reading in readings.OrderBy(r => r.Kind).ThenBy(r => r.Name, StringComparer.Ordinal))
        {
            var row = group.Rows.FirstOrDefault(r => r.Id == reading.Id);
            if (row is null)
            {
                row = new SensorRowViewModel(reading.Id, reading.Name);
                group.Rows.Add(row);
            }
            row.ValueText = Format(reading);
        }
    }

    private static string Format(SensorReading r) => r.Kind switch
    {
        SensorKind.Temperature => Units.Format(r.Value, r.Unit, 1),
        SensorKind.Power or SensorKind.Data => Units.Format(r.Value, r.Unit, 1),
        SensorKind.Voltage => Units.Format(r.Value, r.Unit, 3),
        SensorKind.Throughput => r.Value is { } v ? Units.FormatBytes((long)v) + "/s" : Units.NoReading,
        _ => Units.Format(r.Value, r.Unit),
    };
}
