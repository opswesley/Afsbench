using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Formatting;
using AfsBench.Core.Sensors;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed partial class SensorRowViewModel(string id, string name) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    [ObservableProperty] public partial string ValueText { get; set; } = Units.NoReading;

    /// <summary>Grupo da leitura dentro do cartão (temperatura, clock, uso...).</summary>
    [ObservableProperty] public partial SensorDisplayKind Kind { get; set; }
    /// <summary>Nome na tela: com o nome da peça na frente quando o cartão junta mais de uma (dois discos, por exemplo).</summary>
    [ObservableProperty] public partial string DisplayName { get; set; } = name;
    /// <summary>O dispositivo, pequeno embaixo do nome, só quando o cartão junta mais de um. Null nos outros casos.</summary>
    [ObservableProperty] public partial string? DeviceName { get; set; }
    [ObservableProperty] public partial double? Value { get; set; }
    /// <summary>Menor e maior valor desde que o AfsBench abriu ou desde o último "Zerar". Null = ainda sem leitura.</summary>
    [ObservableProperty] public partial double? Min { get; set; }
    [ObservableProperty] public partial double? Max { get; set; }
    /// <summary>O número de agora, sem a unidade ("3.400"), ou "sem leitura".</summary>
    [ObservableProperty] public partial string ValueNumber { get; set; } = Units.NoReading;
    /// <summary>A unidade, pequena ao lado do número. Vazia sem leitura.</summary>
    [ObservableProperty] public partial string UnitText { get; set; } = "";
    [ObservableProperty] public partial string MinText { get; set; } = "-";
    [ObservableProperty] public partial string MaxText { get; set; } = "-";
    [ObservableProperty] public partial bool HasReading { get; set; }
    [ObservableProperty] public partial bool IsVisible { get; set; } = true;

    internal string Unit { get; set; } = "";
    internal SensorKind SourceKind { get; set; }
}

/// <summary>Um dispositivo (como antes): as leituras dele, na ordem em que o hardware informa.</summary>
public sealed class SensorGroup(string componentId, string componentName, string componentType)
{
    public string ComponentId { get; } = componentId;
    public string ComponentName { get; } = componentName;
    public string ComponentType { get; } = componentType;
    public string Title { get; } = $"{componentType} · {componentName}";
    public ObservableCollection<SensorRowViewModel> Rows { get; } = [];
}

/// <summary>Um grupo dentro do cartão da peça: "Temperaturas", "Clocks"...</summary>
public sealed partial class SensorSection(SensorDisplayKind kind) : ObservableObject
{
    public SensorDisplayKind Kind { get; } = kind;
    public string Title { get; } = SensorKinds.Title(kind);
    public ObservableCollection<SensorRowViewModel> Rows { get; } = [];
    [ObservableProperty] public partial bool IsVisible { get; set; } = true;
}

/// <summary>O cartão de uma peça na tela: junta os dispositivos do mesmo tipo (todos os discos num cartão só).</summary>
public sealed partial class SensorPart(string title, string plural, params string[] componentTypes) : ObservableObject
{
    public string Title { get; } = title;
    internal string Plural { get; } = plural;
    internal IReadOnlyList<string> ComponentTypes { get; } = componentTypes;
    public ObservableCollection<SensorSection> Sections { get; } = [];
    [ObservableProperty] public partial string Model { get; set; } = Units.NoReading;
    [ObservableProperty] public partial bool HasRows { get; set; }
    [ObservableProperty] public partial bool HasVisibleRows { get; set; }
    /// <summary>Texto do cartão vazio: sem leitura nenhuma, ou nada com o que foi procurado.</summary>
    [ObservableProperty] public partial string? EmptyText { get; set; } = "O hardware não informou leituras desta peça.";
    internal string SearchText { get; set; } = "";
}

/// <summary>
/// Sensores ao vivo, por peça, com o valor agora, o mínimo e o máximo. A cada leitura só os textos das linhas
/// existentes mudam; as listas não são recriadas (sem piscar, sem custo de layout).
/// </summary>
public sealed partial class SensorsViewModel(Action<Action> postToUi) : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private MonitoringEngine? engine;

    /// <summary>Um grupo por dispositivo, como sempre foi (outras partes e os testes usam).</summary>
    public ObservableCollection<SensorGroup> Groups { get; } = [];

    // Os seis cartões da tela, nas três colunas do modelo. Tipo que não é nenhum destes vai para a placa-mãe.
    public SensorPart Cpu { get; } = new("Processador", "processadores", "CPU");
    public SensorPart Gpu { get; } = new("Placa de vídeo", "placas de vídeo", "GPU");
    public SensorPart Disks { get; } = new("Discos", "discos", "Disco");
    public SensorPart Board { get; } = new("Placa-mãe", "chips", "Placa-mãe");
    public SensorPart Ram { get; } = new("Memória RAM", "partes", "Memória");
    public SensorPart Net { get; } = new("Rede", "placas de rede", "Rede");

    public IReadOnlyList<SensorPart> Parts => [Cpu, Gpu, Disks, Board, Ram, Net];

    /// <summary>Procurar leitura: filtra pelo nome da leitura, do dispositivo ou da peça (sem diferença de acento).</summary>
    [ObservableProperty] public partial string Search { get; set; } = "";

    partial void OnSearchChanged(string value) => ApplyFilter();

    public void Attach(MonitoringEngine monitoringEngine)
    {
        engine = monitoringEngine;
        engine.SnapshotReady += snapshot => postToUi(() => Apply(snapshot));
        engine.PollFailed += _ => postToUi(MarkNoReading);
    }

    /// <summary>A leitura falhou: valores antigos não podem continuar parecendo atuais. Mínimo e máximo ficam.</summary>
    public void MarkNoReading()
    {
        foreach (var row in Groups.SelectMany(g => g.Rows))
            SetValue(row, null, Units.NoReading);
    }

    /// <summary>Zerar mínimo e máximo: os dois passam a ser o valor de agora.</summary>
    [RelayCommand]
    private void ResetMinMax()
    {
        foreach (var row in Groups.SelectMany(g => g.Rows))
        {
            row.Min = row.Max = row.Value;
            UpdateMinMaxText(row);
        }
    }

    public void Apply(SensorSnapshot snapshot)
    {
        var byComponent = snapshot.Readings.GroupBy(r => r.ComponentId).ToList();

        foreach (var stale in Groups.Where(g => byComponent.All(c => c.Key != g.ComponentId)).ToList())
            Groups.Remove(stale);

        foreach (var component in byComponent)
        {
            var group = Groups.FirstOrDefault(g => g.ComponentId == component.Key);
            if (group is null)
            {
                var first = component.First();
                group = new SensorGroup(component.Key, first.ComponentName, first.ComponentType);
                Groups.Add(group);
            }
            UpdateRows(group, component.ToList());
        }

        SyncParts();
    }

    private static void UpdateRows(SensorGroup group, List<SensorReading> readings)
    {
        var ids = readings.Select(r => r.Id).ToHashSet();
        for (var i = group.Rows.Count - 1; i >= 0; i--)
            if (!ids.Contains(group.Rows[i].Id))
                group.Rows.RemoveAt(i);

        // Na ordem em que o hardware informa (pacote antes dos núcleos, núcleo 10 depois do 9).
        foreach (var reading in readings)
        {
            var row = group.Rows.FirstOrDefault(r => r.Id == reading.Id);
            if (row is null)
            {
                row = new SensorRowViewModel(reading.Id, reading.Name)
                {
                    Unit = reading.Unit,
                    SourceKind = reading.Kind,
                    Kind = SensorKinds.Of(reading.Unit, reading.Name),
                };
                group.Rows.Add(row);
            }
            SetValue(row, reading.Value, Format(reading));
        }
    }

    private static void SetValue(SensorRowViewModel row, double? value, string text)
    {
        if (value is { } v && (double.IsNaN(v) || double.IsInfinity(v)))
            value = null;
        row.ValueText = text;
        row.Value = value;
        row.HasReading = value is not null;
        if (value is { } x)
        {
            row.Min = row.Min is { } mn ? Math.Min(mn, x) : x;
            row.Max = row.Max is { } mx ? Math.Max(mx, x) : x;
            var (number, unit) = Split(row, x);
            row.ValueNumber = number;
            row.UnitText = unit;
        }
        else
        {
            row.ValueNumber = Units.NoReading;
            row.UnitText = "";
        }
        UpdateMinMaxText(row);
    }

    private static void UpdateMinMaxText(SensorRowViewModel row)
    {
        row.MinText = MinMaxText(row, row.Min);
        row.MaxText = MinMaxText(row, row.Max);
    }

    // Mínimo e máximo saem só com o número; a vazão muda de unidade (KB/s, MB/s), então vai com ela.
    private static string MinMaxText(SensorRowViewModel row, double? value)
    {
        if (value is not { } v)
            return "-";
        var (number, unit) = Split(row, v);
        return row.SourceKind == SensorKind.Throughput ? $"{number} {unit}" : number;
    }

    private static (string Number, string Unit) Split(SensorRowViewModel row, double v)
    {
        if (row.SourceKind == SensorKind.Throughput)
        {
            var text = Units.FormatBytes((long)Math.Max(0, v));
            var space = text.LastIndexOf(' ');
            return space < 0 ? (text, "/s") : (text[..space], text[(space + 1)..] + "/s");
        }
        var decimals = Decimals(row.SourceKind);
        // Temperatura inteira sai sem ",0" (46 °C); a quebrada mostra a casa (63,5 °C).
        if (row.SourceKind == SensorKind.Temperature && Math.Abs(v - Math.Round(v)) < 0.05)
            decimals = 0;
        return (v.ToString("N" + decimals, PtBr), row.Unit);
    }

    private static int Decimals(SensorKind kind) => kind switch
    {
        SensorKind.Temperature or SensorKind.Power or SensorKind.Data => 1,
        SensorKind.Voltage => 3,
        _ => 0,
    };

    private static string Format(SensorReading r) => r.Kind switch
    {
        SensorKind.Temperature => Units.Format(r.Value, r.Unit, 1),
        SensorKind.Power or SensorKind.Data => Units.Format(r.Value, r.Unit, 1),
        SensorKind.Voltage => Units.Format(r.Value, r.Unit, 3),
        SensorKind.Throughput => r.Value is { } v ? Units.FormatBytes((long)v) + "/s" : Units.NoReading,
        _ => Units.Format(r.Value, r.Unit),
    };

    private SensorPart PartOf(string componentType) =>
        Parts.FirstOrDefault(p => p.ComponentTypes.Contains(componentType)) ?? Board;

    /// <summary>
    /// Arruma os cartões: cada linha no grupo do seu tipo, na ordem dos dispositivos. Só mexe nas listas
    /// quando alguma leitura apareceu ou sumiu; no dia a dia nada é trocado.
    /// </summary>
    private void SyncParts()
    {
        foreach (var part in Parts)
        {
            var groups = Groups.Where(g => PartOf(g.ComponentType) == part).ToList();
            var several = groups.Count > 1;
            foreach (var g in groups)
                foreach (var row in g.Rows)
                {
                    row.DisplayName = several ? $"{g.ComponentName}: {row.Name}" : row.Name;
                    row.DeviceName = several ? g.ComponentName : null;
                }

            var wanted = groups.SelectMany(g => g.Rows).GroupBy(r => r.Kind).OrderBy(k => k.Key).ToList();
            for (var i = part.Sections.Count - 1; i >= 0; i--)
                if (wanted.All(w => w.Key != part.Sections[i].Kind))
                    part.Sections.RemoveAt(i);
            for (var i = 0; i < wanted.Count; i++)
            {
                var section = part.Sections.FirstOrDefault(s => s.Kind == wanted[i].Key);
                if (section is null)
                    part.Sections.Insert(i, section = new SensorSection(wanted[i].Key));
                var rows = wanted[i].ToList();
                if (!section.Rows.SequenceEqual(rows))
                {
                    section.Rows.Clear();
                    foreach (var row in rows)
                        section.Rows.Add(row);
                }
            }

            part.Model = groups.Count switch
            {
                0 => Units.NoReading,
                1 => groups[0].ComponentName,
                _ => $"{groups.Count} {part.Plural}",
            };
            part.SearchText = string.Join(' ', groups.Select(g => g.ComponentName).Prepend(part.Title));
            part.HasRows = groups.Any(g => g.Rows.Count > 0);
        }
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = (Search ?? "").Trim();
        foreach (var part in Parts)
        {
            var partMatches = query.Length > 0 && Contains(part.SearchText, query);
            foreach (var section in part.Sections)
            {
                foreach (var row in section.Rows)
                    row.IsVisible = query.Length == 0 || partMatches || Contains(row.DisplayName, query);
                section.IsVisible = section.Rows.Any(r => r.IsVisible);
            }
            part.HasVisibleRows = part.Sections.Any(s => s.IsVisible);
            part.EmptyText = part.HasVisibleRows ? null
                : part.HasRows ? "Nenhuma leitura com esse nome nesta peça."
                : "O hardware não informou leituras desta peça.";
        }
    }

    private static bool Contains(string text, string query) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
