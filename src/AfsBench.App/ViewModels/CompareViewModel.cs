using System.Collections.ObjectModel;
using AfsBench.Core.Sharing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Uma configuração para comparar: este PC agora ou um pacote importado.</summary>
public sealed record CompareChoice(string Label, ResultBundle Bundle, string? File)
{
    public override string ToString() => Label;
}

public sealed record CompareLine(CompareRow Row)
{
    public string Item => Row.Item;
    public string Left => Row.Left;
    public string Right => Row.Right;
    public string Diff => Row.DiffPct is { } d ? (Math.Abs(d) < 1 ? "igual" : (d > 0 ? "+" : "") + Math.Round(d).ToString("0") + "%") : "-";
    /// <summary>Melhor, Pior, Igual ou SemDado (para a cor, via ChangeIs).</summary>
    public string Change => Row.DiffPct is not { } d ? "SemDado" : Math.Abs(d) < 3 ? "Igual" : d > 0 ? "Melhor" : "Pior";
}

public sealed record CompareGroup(string Title, IReadOnlyList<CompareLine> Lines);

/// <summary>
/// Resultados: exporta tudo o que este PC mediu num arquivo .afsbench (com um nome, tipo "Xeon com SSD"), importa
/// arquivos de outras situações ou de outros PCs e mostra os dois lado a lado.
/// </summary>
public sealed partial class CompareViewModel : ObservableObject
{
    private readonly Func<string, ResultBundle> current;
    private readonly BundleStore store;
    private readonly Func<string> exportFolder;
    private readonly Func<Task<string?>> pickFile;
    private readonly Action<string> reveal;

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
    public ObservableCollection<CompareGroup> Groups { get; } = [];

    [ObservableProperty] public partial string ExportName { get; set; } = Environment.MachineName;
    [ObservableProperty] public partial CompareChoice? Left { get; set; }
    [ObservableProperty] public partial CompareChoice? Right { get; set; }
    [ObservableProperty] public partial string? Message { get; private set; }
    [ObservableProperty] public partial bool HasRows { get; private set; }

    public bool CanDelete => Right?.File is not null;

    partial void OnLeftChanged(CompareChoice? value) => Build();
    partial void OnRightChanged(CompareChoice? value)
    {
        OnPropertyChanged(nameof(CanDelete));
        Build();
    }

    public void Refresh()
    {
        var keepRight = Right?.File;
        Choices.Clear();
        Choices.Add(new CompareChoice("Este PC (agora)", current("Este PC"), null));
        foreach (var (file, b) in store.Imported())
            Choices.Add(new CompareChoice($"{b.Name} ({b.ExportedAt.ToLocalTime():dd/MM/yyyy})", b, file));
        Left = Choices[0];
        Right = Choices.FirstOrDefault(c => c.File is not null && c.File == keepRight) ?? Choices.Skip(1).FirstOrDefault() ?? Choices[0];
    }

    [RelayCommand]
    private void Export()
    {
        var name = ExportName.Trim().Length == 0 ? Environment.MachineName : ExportName.Trim();
        try
        {
            var file = BundleStore.Write(current(name), exportFolder());
            Message = $"Salvo: {Path.GetFileName(file)}. Leve o arquivo para outro PC ou guarde para comparar depois.";
            reveal(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = "Não deu para salvar o arquivo agora. Tente de novo.";
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (await pickFile() is { } file)
            ImportFile(file);
    }

    /// <summary>Importa um .afsbench escolhido ou arrastado para a janela.</summary>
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
            Right = Choices.FirstOrDefault(c => c.Bundle.Name == b.Name && c.Bundle.ExportedAt == b.ExportedAt) ?? Right;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = "Não deu para importar esse arquivo.";
        }
    }

    [RelayCommand]
    private void Delete()
    {
        if (Right?.File is not { } file)
            return;
        try
        {
            store.Delete(file);
            Message = $"Removido da lista: {Right.Bundle.Name}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = "Não deu para remover agora.";
        }
        Right = null;
        Refresh();
    }

    private void Build()
    {
        Groups.Clear();
        if (Left is null || Right is null)
        {
            HasRows = false;
            return;
        }
        foreach (var g in BundleComparison.Compare(Left.Bundle, Right.Bundle).GroupBy(r => r.Group))
            Groups.Add(new CompareGroup(g.Key, [.. g.Select(r => new CompareLine(r))]));
        HasRows = Groups.Count > 0;
    }
}
