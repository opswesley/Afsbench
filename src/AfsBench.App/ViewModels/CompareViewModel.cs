using System.Collections.ObjectModel;
using AfsBench.Core.Sharing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Uma situação para comparar: este PC agora (sem arquivo), uma guardada aqui pelo "Guardar situação de agora" ou um
/// pacote importado de outro lugar.
/// </summary>
public sealed record CompareChoice(string Label, ResultBundle Bundle, string? File)
{
    /// <summary>Veio de um arquivo importado (e não do "Guardar situação de agora" deste PC).</summary>
    public bool IsImported { get; init; }

    public bool IsNow => File is null;

    /// <summary>Nome grande do cartão da situação.</summary>
    public string Name => IsNow ? "Este PC agora" : Bundle.Name;

    /// <summary>Etiqueta ao lado do nome: "este PC, 21/11/2026", "importado, 05/11/2026" ou "este PC, agora".</summary>
    public string Tag => IsNow ? "este PC, agora" : $"{(IsImported ? "importado" : "este PC")}, {Bundle.ExportedAt.ToLocalTime():dd/MM/yyyy}";

    /// <summary>Só as guardadas e as importadas saem da lista (a de agora sempre existe).</summary>
    public bool CanDelete => File is not null;

    public SituationParts Parts { get; } = SituationParts.From(Bundle.Inventory);

    public override string ToString() => Label;
}

/// <summary>Uma peça no topo da situação; a que mudou de uma situação para a outra fica em amarelo.</summary>
public sealed record PartCell(string Label, string Value, string Tip, bool Changed);

/// <summary>O cartão de uma situação: nome, etiqueta e as 4 peças.</summary>
public sealed record SituationView(string Name, string Tag, IReadOnlyList<PartCell> Parts, bool CanDelete);

public sealed record CompareLine(CompareRow Row)
{
    public string Item => Row.Item;
    public string Left => Row.Left;
    public string Right => Row.Right;
    public string Diff => Row.DiffPct is { } d ? (Math.Abs(d) < 1 ? "igual" : (d > 0 ? "+" : "") + Math.Round(d).ToString("0") + "%") : "-";
    /// <summary>Melhor, Pior, Igual ou SemDado (para a cor, via ChangeIs). Até 3% para cima ou para baixo é igual.</summary>
    public string Change => Row.DiffPct is not { } d ? "SemDado" : Math.Abs(d) < 3 ? "Igual" : d > 0 ? "Melhor" : "Pior";

    public bool IsBetter => Change == "Melhor";
    public bool IsWorse => Change == "Pior";
    public bool IsChanged => IsBetter || IsWorse;
    public bool IsSame => !IsChanged;

    /// <summary>"melhorou +12%", "piorou 9%", "igual" ou "sem dado" (a pílula da direita).</summary>
    public string ChangeText => Change switch
    {
        "Melhor" => "melhorou +" + Math.Round(Row.DiffPct!.Value).ToString("0") + "%",
        "Pior" => "piorou " + Math.Round(-Row.DiffPct!.Value).ToString("0") + "%",
        "Igual" => "igual",
        _ => "sem dado",
    };

    public string Label => Row.Label.Length > 0 ? Row.Label : Row.Item;

    /// <summary>Linha de baixo do nome: "menor é melhor" e a unidade de disco onde o teste rodou.</summary>
    public string? Sub
    {
        get
        {
            static string Drive(string? n) => n is null or "unidade?" ? "?" : n;
            var parts = new List<string>();
            if (Row.LowerIsBetter)
                parts.Add("menor é melhor");
            if (Row.LeftNote is not null || Row.RightNote is not null)
                parts.Add(Row.LeftNote == Row.RightNote ? $"unidade {Drive(Row.LeftNote)}" : $"unidades {Drive(Row.LeftNote)} e {Drive(Row.RightNote)}");
            return parts.Count == 0 ? null : string.Join(", ", parts);
        }
    }

    public string LeftNumber => Row.LeftNumber;
    public string RightNumber => Row.RightNumber;
    public string Unit => Row.Unit.Length > 0 ? " " + Row.Unit : "";

    private double Max => Math.Max(Row.LeftValue ?? 0, Row.RightValue ?? 0);
    public double LeftBar => Max > 0 ? Math.Clamp((Row.LeftValue ?? 0) / Max, 0, 1) : 0;
    public double RightBar => Max > 0 ? Math.Clamp((Row.RightValue ?? 0) / Max, 0, 1) : 0;

    public string Tip => $"{Row.Item}: {Row.Left} e {Row.Right}";
}

/// <summary>Um grupo da tabela: a peça (cpu, ram, gpu, disk ou game) e as linhas dela.</summary>
public sealed record CompareGroup(string Title, IReadOnlyList<CompareLine> Lines, string Part = "")
{
    /// <summary>Nome do ícone (Theme/Icons.axaml).</summary>
    public string Icon => Part switch { "cpu" => "cpu", "ram" => "memory", "gpu" => "gpu", "disk" => "disk", _ => "gamepad" };
    public bool IsCpu => Part == "cpu";
    public bool IsRam => Part == "ram";
    public bool IsGpu => Part == "gpu";
    public bool IsDisk => Part == "disk";
    public bool IsGame => Part == "game";
}

/// <summary>
/// Resultados: guarda tudo o que este PC mediu com um nome (tipo "Xeon com SSD") e salva uma cópia .afsbench para
/// levar a outro PC, importa arquivos de outras situações ou de outros PCs e mostra as duas lado a lado. A situação A
/// (à esquerda) é a de antes; a B (à direita) é a de agora. A diferença diz quanto a B é melhor que a A.
/// </summary>
public sealed partial class CompareViewModel : ObservableObject
{
    /// <summary>Frase da faixa de cima quando não há aviso.</summary>
    public const string Subtitle =
        "Guarde a situação de agora com um nome (ex.: com HD), troque a peça, rode os benchmarks e jogue de novo e compare aqui. Nada vai para a internet.";

    public const string EmptyText =
        "Ainda não há o que comparar. Rode um benchmark ou jogue um pouco com o AfsBench aberto, guarde a situação de agora e importe ou guarde outra.";

    private static readonly string[] LeftParts = ["cpu", "ram", "gpu"];

    private readonly Func<string, ResultBundle> current;
    private readonly BundleStore store;
    private readonly Func<string> exportFolder;
    private readonly Func<Task<string?>> pickFile;
    private readonly Action<string> reveal;
    private bool building;

    public CompareViewModel(Func<string, ResultBundle> current, BundleStore store, Func<string> exportFolder,
        Func<Task<string?>> pickFile, Action<string> reveal)
    {
        this.current = current;
        this.store = store;
        this.exportFolder = exportFolder;
        this.pickFile = pickFile;
        this.reveal = reveal;
    }

    public ObservableCollection<CompareChoice> Choices { get; } = [];

    /// <summary>Todos os grupos, na ordem da tela.</summary>
    public ObservableCollection<CompareGroup> Groups { get; } = [];

    /// <summary>Coluna da esquerda da tabela: processador, memória e placa de vídeo.</summary>
    public ObservableCollection<CompareGroup> LeftGroups { get; } = [];

    /// <summary>Coluna da direita: disco e jogos.</summary>
    public ObservableCollection<CompareGroup> RightGroups { get; } = [];

    [ObservableProperty] public partial string ExportName { get; set; } = Environment.MachineName;
    [ObservableProperty] public partial CompareChoice? Left { get; set; }
    [ObservableProperty] public partial CompareChoice? Right { get; set; }
    [ObservableProperty] public partial string? Message { get; private set; }
    [ObservableProperty] public partial bool HasRows { get; private set; }
    [ObservableProperty] public partial SituationView? LeftSide { get; private set; }
    [ObservableProperty] public partial SituationView? RightSide { get; private set; }

    public bool CanDelete => Left?.CanDelete == true || Right?.CanDelete == true;
    public bool CanSwap => Left is not null && Right is not null;
    public string LeftName => Left?.Name ?? "A";
    public string RightName => Right?.Name ?? "B";

    partial void OnLeftChanged(CompareChoice? value) => Changed();
    partial void OnRightChanged(CompareChoice? value) => Changed();

    private void Changed()
    {
        OnPropertyChanged(nameof(CanDelete));
        OnPropertyChanged(nameof(CanSwap));
        OnPropertyChanged(nameof(LeftName));
        OnPropertyChanged(nameof(RightName));
        SwapCommand.NotifyCanExecuteChanged();
        if (!building)
            Build();
    }

    /// <summary>
    /// Monta a lista de novo (a situação de agora é lida outra vez). Fica com as mesmas escolhas; sem escolha, A é a
    /// guardada ou importada mais nova e B é este PC agora.
    /// </summary>
    public void Refresh()
    {
        var keepLeft = Left;
        var keepRight = Right;
        building = true;
        try
        {
            Choices.Clear();
            Choices.Add(new CompareChoice("Este PC (agora)", current("Este PC"), null));
            var all = store.Saved().Select(x => (x.File, x.Bundle, Imported: false))
                .Concat(store.Imported().Select(x => (x.File, x.Bundle, Imported: true)))
                .OrderByDescending(x => x.Bundle.ExportedAt);
            foreach (var (file, b, imported) in all)
                Choices.Add(new CompareChoice($"{b.Name} ({b.ExportedAt.ToLocalTime():dd/MM/yyyy})", b, file) { IsImported = imported });
            Left = Match(keepLeft) ?? Choices.Skip(1).FirstOrDefault() ?? Choices[0];
            Right = Match(keepRight) ?? Choices[0];
        }
        finally
        {
            building = false;
        }
        Build();
    }

    private CompareChoice? Match(CompareChoice? c) => c is null ? null : Choices.FirstOrDefault(x => x.File == c.File);

    /// <summary>Guardar situação de agora: entra na lista para comparar depois e uma cópia vai para Documentos\AfsBench.</summary>
    [RelayCommand]
    private void Export()
    {
        var name = ExportName.Trim().Length == 0 ? Environment.MachineName : ExportName.Trim();
        if (name.Length > ResultBundle.MaxNameLength)
            name = name[..ResultBundle.MaxNameLength].TrimEnd();
        try
        {
            var bundle = current(name);
            var file = BundleStore.Write(bundle, exportFolder());
            var saved = store.Save(bundle);
            Message = $"Guardado: {bundle.Name}. A cópia {Path.GetFileName(file)} serve para levar a outro PC.";
            reveal(file);
            Refresh();
            Choose(Choices.FirstOrDefault(c => c.File == saved), Choices[0]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = "Não deu para guardar agora. Tente de novo.";
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (await pickFile() is { } file)
            ImportFile(file);
    }

    /// <summary>Importa um .afsbench escolhido ou arrastado para a janela. Ele vira a situação A e este PC agora a B.</summary>
    public void ImportFile(string file)
    {
        try
        {
            if (store.Import(file) is not { } b)
            {
                Message = "Esse arquivo não é um resultado do AfsBench.";
                return;
            }
            Message = $"Importado: {b.Name}.";
            Refresh();
            Choose(Choices.FirstOrDefault(c => c.File is not null && BundleStore.Same(c.Bundle, b)), Choices[0]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Message = "Não deu para importar esse arquivo.";
        }
    }

    private void Choose(CompareChoice? left, CompareChoice right)
    {
        building = true;
        try
        {
            Left = left ?? Left;
            Right = right;
        }
        finally
        {
            building = false;
        }
        Build();
    }

    /// <summary>Tira da lista a situação dada; sem nenhuma, a A (ou a B, se a A for a de agora).</summary>
    [RelayCommand]
    private void Delete(CompareChoice? choice)
    {
        choice ??= Left?.CanDelete == true ? Left : Right;
        if (choice?.File is not { } file)
            return;
        try
        {
            store.Delete(file);
            Message = $"Removido da lista: {choice.Bundle.Name}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = "Não deu para remover agora.";
        }
        building = true;
        try
        {
            if (Left == choice)
                Left = null;
            if (Right == choice)
                Right = null;
        }
        finally
        {
            building = false;
        }
        Refresh();
    }

    /// <summary>Troca A e B de lugar (a diferença vira para o outro lado).</summary>
    [RelayCommand(CanExecute = nameof(CanSwap))]
    private void Swap() => Choose(Right, Left!);

    private void Build()
    {
        Groups.Clear();
        LeftGroups.Clear();
        RightGroups.Clear();
        if (Left is null || Right is null)
        {
            HasRows = false;
            LeftSide = RightSide = null;
            return;
        }
        var changed = Left.Parts.Changed(Right.Parts);
        LeftSide = Side(Left, changed);
        RightSide = Side(Right, changed);
        foreach (var g in BundleComparison.Compare(Left.Bundle, Right.Bundle).GroupBy(r => r.Part))
        {
            var group = new CompareGroup(BundleComparison.PartNames.GetValueOrDefault(g.Key) ?? g.First().Group, [.. g.Select(r => new CompareLine(r))], g.Key);
            Groups.Add(group);
            (LeftParts.Contains(g.Key) ? LeftGroups : RightGroups).Add(group);
        }
        HasRows = Groups.Count > 0;
    }

    private static SituationView Side(CompareChoice c, bool[] changed)
    {
        var p = c.Parts;
        PartCell Cell(string label, string value, string tip, bool ch) => new(ch ? label + ", mudou" : label, value, tip, ch);
        return new(c.Name, c.Tag,
        [
            Cell("Processador", p.Cpu, p.Cpu, changed[0]),
            Cell("Memória", p.Ram, p.Ram, changed[1]),
            Cell("Placa de vídeo", p.Gpu, p.Gpu, changed[2]),
            Cell("Disco", p.Disk, p.DiskAll, changed[3]),
        ], c.CanDelete);
    }
}
