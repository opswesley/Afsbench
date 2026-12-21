using System.Collections.ObjectModel;
using AfsBench.Windows.Inventory;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Uma bateria na tela: os textos prontos para os seis quadros (saúde, carga, ciclos, autonomia, tomada, capacidade) e a lista de números.</summary>
public sealed record BatteryCard(BatteryReport Report)
{
    private const string NoReading = "sem leitura";

    public string Title => Report.Title;
    public string Meta => Report.Meta;
    public string Label => Report.Label;
    public string Kind => Report.Kind;
    public string Reasons => Report.Reasons;
    public IReadOnlyList<MetricRow> Metrics => [.. Report.Metrics.Select(m => new MetricRow(m.Key, m.Value))];

    /// <summary>Etiqueta do veredito em letra normal.</summary>
    public string VerdictText => Kind switch { "Estavel" => "Saudável", "Atencao" => "Atenção", "Ruim" => "Desgastada", _ => "Sem dados" };

    public bool HasMetrics => Report.Metrics.Count > 0;
    public bool IsOk => Kind == "Estavel";
    public bool IsWarn => Kind == "Atencao";
    public bool IsBad => Kind == "Ruim";

    // Saúde: o que sobrou da capacidade de projeto.
    public bool HasHealth => Report.WearPercent != null;
    public double HealthPercent => HasHealth ? Math.Clamp(100 - Report.WearPercent!.Value, 0, 100) : 0;
    public string HealthText => HasHealth ? $"{HealthPercent:0}" : NoReading;
    public string HealthSub => HasHealth ? $"desgaste de {Report.WearPercent!.Value:0.#}%" : "o Windows não informou a capacidade";

    // Carga de agora.
    public bool HasCharge => Report.ChargePercent != null;
    public double ChargePercent => Report.ChargePercent ?? 0;
    public string ChargeText => HasCharge ? $"{Report.ChargePercent}" : NoReading;
    public string ChargeSub => Metric("Estado") ?? "estado sem leitura";

    // Ciclos de carga: muitos fabricantes não informam.
    public bool HasCycles => Report.Cycles != null;
    public string CyclesText => HasCycles ? $"{Report.Cycles}" : NoReading;
    public string CyclesSub => !HasCycles ? "o fabricante não informa"
        : Report.Cycles >= 800 ? "perto do fim da vida útil" : "vida útil típica: 500 a 1000 ciclos";
    public string CyclesUnit => Report.Cycles == 1 ? "ciclo" : "ciclos";

    // Tempo estimado: só vale fora da tomada.
    public bool HasRuntime => Report.RunMinutes != null && Report.OnAc != true;
    public string RuntimeText => HasRuntime ? $"{Report.RunMinutes / 60}h {Report.RunMinutes % 60:00}min" : NoReading;
    public string RuntimeSub => HasRuntime ? (Report.RunFromConsumption ? "pelo consumo de agora (muda com o uso)" : "autonomia estimada") : Report.OnAc == true ? "na tomada, sem estimativa" : "o Windows não estimou";

    // Na tomada ou na bateria.
    public bool HasPlug => Report.OnAc != null;
    public string PlugText => Report.OnAc switch { true => "Na tomada", false => "Na bateria", _ => NoReading };
    public string PlugSub => Report.OnAc switch { true => "carregador ligado", false => "usando a carga guardada", _ => "estado da tomada sem leitura" };

    // Capacidade em Wh: a de agora e a de projeto.
    public bool HasCapacity => Report.FullWh != null;
    public string CapacityText => HasCapacity ? $"{Report.FullWh:0.0}" : NoReading;
    public string CapacitySub => Report.DesignWh != null ? $"de {Report.DesignWh:0.0} Wh de projeto" : "capacidade de projeto sem leitura";

    private string? Metric(string key) => Report.Metrics.FirstOrDefault(m => m.Key == key).Value;
}

/// <summary>Aba Bateria (só em notebook): desgaste, ciclos, carga e consumo, lidos do Windows.</summary>
public sealed partial class BatteryViewModel(Func<IReadOnlyList<BatteryReport>> read) : ObservableObject
{
    public ObservableCollection<BatteryCard> Cards { get; } = [];
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    /// <summary>Frase da caixa vazia: "nenhuma bateria" ou o motivo de não ter conseguido ler.</summary>
    [ObservableProperty] public partial string EmptyText { get; private set; } = "Nenhuma bateria encontrada (PC de mesa).";

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (IsBusy)
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var list = await Task.Run(read);
                Cards.Clear();
                foreach (var r in list)
                    Cards.Add(new BatteryCard(r));
                EmptyText = "Nenhuma bateria encontrada (PC de mesa).";
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException
                                           or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException
                                           or NotSupportedException or TimeoutException)
            {
                Cards.Clear();
                EmptyText = "Não deu para ler a bateria agora. Toque em Atualizar para tentar de novo.";
            }
        }, m => EmptyText = m, "ler a bateria", b => IsBusy = b);
    }
}
