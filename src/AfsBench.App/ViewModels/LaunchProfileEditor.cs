using System.Collections.ObjectModel;
using AfsBench.Core.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Opção de uma caixa de escolha: o valor salvo e o texto na tela.</summary>
public sealed record Choice<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>Programa auxiliar na lista do editor (o caminho e se fecha junto com o jogo).</summary>
public sealed partial class HelperRow(string path, bool closeWithGame) : ObservableObject
{
    public string Path { get; } = path;
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
    [ObservableProperty] public partial bool CloseWithGame { get; set; } = closeWithGame;
}

/// <summary>Editor do jeito de abrir um jogo (aberto pelo botão PERFIL de um jogo da Biblioteca).</summary>
public sealed partial class LaunchProfileEditor : ObservableObject
{
    public static IReadOnlyList<Choice<string>> PriorityChoices { get; } =
        [new("normal", "Normal"), new("above", "Acima do normal"), new("high", "Alta")];
    public static IReadOnlyList<Choice<string>> WinModeChoices { get; } =
        [new("default", "Do jogo"), new("full", "Tela cheia"), new("borderless", "Sem borda"), new("window", "Janela")];
    public static IReadOnlyList<Choice<string>> ResChoices { get; } =
        [.. LaunchProfile.Resolutions.Select(r => new Choice<string>(r, r == "default" ? "Do jogo" : r))];
    public static IReadOnlyList<Choice<int>> HzChoices { get; } =
        [new(0, "Do jogo"), new(60, "60 Hz"), new(75, "75 Hz"), new(120, "120 Hz"), new(144, "144 Hz"), new(165, "165 Hz"), new(180, "180 Hz"), new(240, "240 Hz")];
    public static IReadOnlyList<Choice<string>> StyleChoices { get; } =
        [new("auto", "Automático (pela pasta)"), new("source", "Source / Valve (CS2, Dota 2)"), new("unity", "Unity"), new("unreal", "Unreal")];
    /// <summary>Atalhos da engine escolhida (no automático, todos), em grupos.</summary>
    public IReadOnlyList<PresetGroup> PresetGroups => LaunchArgs.GroupsFor(EffectiveStyle);

    /// <summary>Engine em uso: a escolhida ou, no automático, a que a pasta do jogo mostrou ("generic" = nenhuma).</summary>
    public string EffectiveStyle => Style.Value == "auto" ? Detected : Style.Value;

    /// <summary>Engine achada na pasta ("generic" quando nenhuma).</summary>
    public string Detected { get; }

    public bool HasPresets => PresetGroups.Count > 0;

    /// <summary>Aviso no topo: o perfil é opcional e cada jogo entende argumentos diferentes.</summary>
    public const string Note = "Opcional. Só mexa se souber o que o jogo aceita; cada jogo entende argumentos diferentes.";

    public string NoteText => Note;

    public string EngineNote => EffectiveStyle == "generic"
        ? "Não reconheci a engine deste jogo: só os itens de tela e o campo Extras valem."
        : "Engine: " + StyleChoices.First(c => c.Value == EffectiveStyle).Label + ".";

    public LaunchProfileEditor(LibraryRow row, LaunchProfile profile, string detected = "generic")
    {
        Row = row;
        Detected = string.IsNullOrWhiteSpace(detected) ? "generic" : detected;
        var p = profile.Normalize();
        Priority = PriorityChoices.First(c => c.Value == p.Priority);
        HighPerfPlan = p.HighPerfPlan;
        GpuHigh = p.GpuHigh;
        DisableFso = p.DisableFso;
        WinMode = WinModeChoices.First(c => c.Value == p.WinMode);
        Res = ResChoices.First(c => c.Value == p.Res);
        Hz = HzChoices.FirstOrDefault(c => c.Value == p.Hz) ?? HzChoices[0];
        Style = StyleChoices.First(c => c.Value == p.Style);
        Extra = p.Extra;
        foreach (var h in p.Helpers)
            Helpers.Add(new HelperRow(h.Path, h.CloseWithGame));
    }

    public LibraryRow Row { get; }
    public string Title => "Perfil de " + Row.Name;

    [ObservableProperty] public partial Choice<string> Priority { get; set; }
    [ObservableProperty] public partial bool HighPerfPlan { get; set; }
    [ObservableProperty] public partial bool GpuHigh { get; set; }
    [ObservableProperty] public partial bool DisableFso { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ArgsPreview))] public partial Choice<string> WinMode { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ArgsPreview))] public partial Choice<string> Res { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ArgsPreview))] public partial Choice<int> Hz { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ArgsPreview), nameof(PresetGroups), nameof(EffectiveStyle), nameof(HasPresets), nameof(EngineNote))] public partial Choice<string> Style { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ArgsPreview), nameof(ExtraError))] public partial string Extra { get; set; }

    public ObservableCollection<HelperRow> Helpers { get; } = [];

    /// <summary>Texto de erro quando os extras têm algo que não é argumento de jogo.</summary>
    public string? ExtraError => LaunchProfile.SafeExtra(Extra) is null
        ? $"Só opções de jogo (letras, números, - + = . : , /), até {LaunchProfile.MaxExtra} letras. Aspas, &, | e % não."
        : null;

    /// <summary>Como os argumentos vão ficar (no automático, mostra no jeito Source).</summary>
    public string ArgsPreview => LaunchArgs.Build(ToProfile(), EffectiveStyle) is { Length: > 0 } a
        ? a : "(sem argumentos: abre como sempre)";

    [RelayCommand]
    private void AddPreset(ExtraPreset preset) => Extra = LaunchArgs.AddToken(Extra, preset.Token);

    [RelayCommand]
    private void RemoveHelper(HelperRow row)
    {
        Helpers.Remove(row);
        OnPropertyChanged(nameof(CanAddHelper));
    }

    public bool CanAddHelper => Helpers.Count < LaunchProfile.MaxHelpers;

    public void AddHelper(string path)
    {
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !CanAddHelper
            || Helpers.Any(h => h.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
            return;
        Helpers.Add(new HelperRow(path, true));
        OnPropertyChanged(nameof(CanAddHelper));
    }

    public LaunchProfile ToProfile() => new LaunchProfile
    {
        Priority = Priority.Value,
        HighPerfPlan = HighPerfPlan,
        GpuHigh = GpuHigh,
        DisableFso = DisableFso,
        WinMode = WinMode.Value,
        Res = Res.Value,
        Hz = Hz.Value,
        Style = Style.Value,
        Extra = LaunchProfile.SafeExtra(Extra) ?? "",
        Helpers = [.. Helpers.Select(h => new HelperProgram(h.Path, h.CloseWithGame))],
    }.Normalize();
}
