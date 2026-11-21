using System.Collections.ObjectModel;
using AfsBench.Windows.Inventory;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed record BatteryCard(BatteryReport Report)
{
    public string Title => Report.Title;
    public string Meta => Report.Meta;
    public string Label => Report.Label;
    public string Kind => Report.Kind;
    public string Reasons => Report.Reasons;
    public IReadOnlyList<MetricRow> Metrics => [.. Report.Metrics.Select(m => new MetricRow(m.Key, m.Value))];
}

/// <summary>Aba Bateria (só em notebook): desgaste, ciclos, carga e consumo, lidos do Windows.</summary>
public sealed partial class BatteryViewModel(Func<IReadOnlyList<BatteryReport>> read) : ObservableObject
{
    public ObservableCollection<BatteryCard> Cards { get; } = [];
    [ObservableProperty] public partial bool IsBusy { get; private set; }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (IsBusy)
            return;
        IsBusy = true;
        try
        {
            var list = await Task.Run(read);
            Cards.Clear();
            foreach (var r in list)
                Cards.Add(new BatteryCard(r));
        }
        finally
        {
            IsBusy = false;
        }
    }
}
