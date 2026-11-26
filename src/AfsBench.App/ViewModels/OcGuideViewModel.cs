using AfsBench.Core.Hardware;
using AfsBench.Core.Presentation;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

/// <summary>Linha do quadro de compatibilidade: a marca ("ok", "warn", "bad", "none") e o ícone dela.</summary>
public sealed record OcCheckRow(OcCheckItem Item)
{
    public string What => Item.What;
    public string Why => Item.Why;
    public string Tag => Item.Support switch
    {
        OcSupport.Sim => "Compatível",
        OcSupport.Parcial => "Em parte",
        OcSupport.Nao => "Não compatível",
        _ => "Não sei",
    };
    public string Kind => Item.Support switch { OcSupport.Sim => "ok", OcSupport.Parcial => "warn", OcSupport.Nao => "bad", _ => "none" };
    public bool IsOk => Item.Support == OcSupport.Sim;
    public bool IsWarn => Item.Support == OcSupport.Parcial;
    public bool IsBad => Item.Support == OcSupport.Nao;
    public bool IsUnknown => Item.Support == OcSupport.Desconhecido;
}

/// <summary>
/// Overclock na BIOS: confere se o processador e o chipset deixam (e explica quando não) e mostra só os passos
/// possíveis, com o caminho do menu da marca da placa. Só leitura: o AfsBench não mexe na BIOS.
/// </summary>
public sealed partial class OcGuideViewModel(Func<HardwareInventory?> inventory, Func<IReadOnlyList<string>> pciIds, Func<bool> isLaptop)
    : ObservableObject
{
    /// <summary>O aviso fixo do fim do quadro de compatibilidade.</summary>
    public const string Disclaimer = "Overclock é por sua conta e risco. Os passos são só orientação: o AfsBench e quem o fez não se responsabilizam por defeito, perda de garantia ou dado perdido.";

    [ObservableProperty] public partial string Title { get; private set; } = "Overclock na BIOS";
    [ObservableProperty] public partial string Summary { get; private set; } = "";
    [ObservableProperty] public partial string Platform { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<OcCheckRow> Checks { get; private set; } = [];
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasSteps))] public partial IReadOnlyList<OcStep> Steps { get; private set; } = [];
    public bool HasSteps => Steps.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LevelText), nameof(IsNenhum), nameof(IsLimitado), nameof(IsGood), nameof(Bar1On), nameof(Bar2On), nameof(Bar3On), nameof(Bar4On))]
    public partial OcLevel Level { get; private set; } = OcLevel.Nenhum;

    /// <summary>Falso quando nenhuma checagem deu resposta (processador não reconhecido): o veredito fica neutro.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LevelText), nameof(IsNenhum), nameof(Bar1On))]
    public partial bool Confirmed { get; private set; } = true;

    public string LevelText => Level switch
    {
        OcLevel.Livre => "Overclock livre",
        OcLevel.Bom => "Overclock bom",
        OcLevel.Limitado => "Overclock limitado",
        _ when !Confirmed => "Não reconhecemos este processador",
        _ => "Sem overclock",
    };
    public bool IsNenhum => Level == OcLevel.Nenhum && Confirmed;
    public bool IsLimitado => Level == OcLevel.Limitado;
    public bool IsGood => Level >= OcLevel.Bom;
    // A barra de quatro níveis: a primeira sempre acesa, as outras a partir do nível de cada uma.
    public bool Bar1On => Confirmed;
    public bool Bar2On => Level >= OcLevel.Limitado;
    public bool Bar3On => Level >= OcLevel.Bom;
    public bool Bar4On => Level >= OcLevel.Livre;

    // Quadro do processador
    [ObservableProperty] public partial CpuArtSpec? CpuSpec { get; private set; }
    [ObservableProperty] public partial string CpuName { get; private set; } = "Processador";
    [ObservableProperty] public partial string CpuNote { get; private set; } = "";
    // Quadro da placa-mãe
    [ObservableProperty] public partial string BoardName { get; private set; } = "Placa-mãe";
    [ObservableProperty] public partial string BoardNote { get; private set; } = "";
    [ObservableProperty] public partial string BoardBios { get; private set; } = "";
    [ObservableProperty] public partial string BoardBiosVersion { get; private set; } = "";
    [ObservableProperty] public partial string CpuCores { get; private set; } = "";
    [ObservableProperty] public partial string CpuClock { get; private set; } = "";

    public void Refresh()
    {
        var inv = inventory();
        var cpuInfo = inv?.Cpus.FirstOrDefault();
        var cpu = cpuInfo?.Name;
        var board = inv?.Board;
        IReadOnlyList<string> ids;
        try { ids = pciIds(); }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { ids = []; }
        var chipset = OcGuide.Chipset(board?.Model, ids);
        var r = OcGuide.Build(cpu, board?.Manufacturer, board?.Model, chipset, isLaptop());
        Title = r.Title;
        Summary = r.Summary;
        Level = r.Level;
        Confirmed = r.Confirmed;
        Checks = [.. r.Checks.Select(c => new OcCheckRow(c))];
        Steps = r.Steps;

        var cpuSpec = PartArtSpec.Cpu(cpu);
        CpuSpec = cpuSpec;
        CpuName = CleanCpu(cpu) is { Length: > 0 } n ? n : "Processador não identificado";
        CpuNote = r.Checks.Count > 0 ? r.Checks[0].Why : "";
        var maker = board?.Manufacturer?.Trim();
        var model = board?.Model?.Trim();
        BoardName = $"{maker} {model}".Trim() is { Length: > 0 } b ? b : "Placa-mãe não identificada";
        BoardNote = chipset is null ? "Chipset não identificado." : $"Chipset {chipset}.";
        BoardBios = string.IsNullOrWhiteSpace(board?.BiosVendor) ? "sem leitura" : board!.BiosVendor!.Trim();
        BoardBiosVersion = string.IsNullOrWhiteSpace(board?.BiosVersion) ? "sem leitura"
            : board!.BiosVersion!.Trim() + (board.BiosDate is { } d ? $", {d:dd/MM/yyyy}" : "");
        CpuCores = cpuInfo is null ? "sem leitura"
            : $"{cpuInfo.Cores} {(cpuInfo.Cores == 1 ? "núcleo" : "núcleos")}, {cpuInfo.Threads} {(cpuInfo.Threads == 1 ? "thread" : "threads")}";
        CpuClock = cpuInfo is null ? "sem leitura"
            : (cpuInfo.BaseClockMhz, cpuInfo.MaxClockMhz) switch
            {
                ({ } bs, { } m) when m > bs => $"{bs / 1000.0:0.0#} a {m / 1000.0:0.0#} GHz",
                ({ } bs, _) => $"{bs / 1000.0:0.0#} GHz",
                (_, { } m) => $"{m / 1000.0:0.0#} GHz",
                _ => "sem leitura",
            } + (string.IsNullOrWhiteSpace(cpuInfo.Socket) ? "" : $", {cpuInfo.Socket}");
        Platform = $"{CpuName}, {BoardName}, {BoardNote}";
    }

    /// <summary>"Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz" vira "Intel Xeon E5-2667 v4".</summary>
    internal static string CleanCpu(string? name) =>
        System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace((name ?? "").Replace("(R)", "").Replace("(TM)", ""), @"\s*@.*$|\s+\d+-Core Processor$|\s+Processor$", ""),
            @"\s+CPU\b", "").Trim();
}
