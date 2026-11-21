using AfsBench.Core.Hardware;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

/// <summary>Linha do quadro de compatibilidade, com a cor do selo ("sim", "parcial", "nao", "?").</summary>
public sealed record OcCheckRow(OcCheckItem Item)
{
    public string What => Item.What;
    public string Why => Item.Why;
    public string Tag => Item.Support switch
    {
        OcSupport.Sim => "COMPATÍVEL",
        OcSupport.Parcial => "EM PARTE",
        OcSupport.Nao => "NÃO COMPATÍVEL",
        _ => "NÃO SEI",
    };
    public string Kind => Item.Support switch { OcSupport.Sim => "Rapido", OcSupport.Parcial => "Medio", OcSupport.Nao => "Lento", _ => "Nada" };
}

/// <summary>
/// Overclock na BIOS: confere se o processador e o chipset deixam (e explica quando não) e mostra só os passos
/// possíveis, com o caminho do menu da marca da placa. Só leitura: o AfsBench não mexe na BIOS.
/// </summary>
public sealed partial class OcGuideViewModel(Func<HardwareInventory?> inventory, Func<IReadOnlyList<string>> pciIds, Func<bool> isLaptop)
    : ObservableObject
{
    [ObservableProperty] public partial string Title { get; private set; } = "Overclock na BIOS";
    [ObservableProperty] public partial string Summary { get; private set; } = "";
    [ObservableProperty] public partial string Platform { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<OcCheckRow> Checks { get; private set; } = [];
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasSteps))] public partial IReadOnlyList<OcStep> Steps { get; private set; } = [];
    public bool HasSteps => Steps.Count > 0;

    public void Refresh()
    {
        var inv = inventory();
        var cpu = inv?.Cpus.FirstOrDefault()?.Name;
        var board = inv?.Board;
        IReadOnlyList<string> ids;
        try { ids = pciIds(); }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { ids = []; }
        var chipset = OcGuide.Chipset(board?.Model, ids);
        var r = OcGuide.Build(cpu, board?.Manufacturer, board?.Model, chipset, isLaptop());
        Title = r.Title;
        Summary = r.Summary;
        Platform = $"Processador: {cpu ?? "?"}  ·  Placa-mãe: {board?.Manufacturer} {board?.Model}".Trim()
                   + $"  ·  Chipset: {chipset ?? "não identificado"}";
        Checks = [.. r.Checks.Select(c => new OcCheckRow(c))];
        Steps = r.Steps;
    }
}
