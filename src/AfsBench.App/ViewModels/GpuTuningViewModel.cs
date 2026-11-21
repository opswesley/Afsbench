using AfsBench.Core.Optimization;
using AfsBench.Windows.Sensors;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Perfis da placa NVIDIA (lógica do ResetExplode): limite de energia e teto de clock pelo driver. Temporário de
/// propósito: fechar o AfsBench volta ao padrão, e se ele fechar errado, a próxima abertura volta. Reiniciar o PC também.
/// </summary>
/// <param name="tuner">Null enquanto o driver ainda não abriu ou sem NVIDIA.</param>
/// <param name="isProtected">Placa marcada como protegida (aba Testes ao vivo): o Parrudo não roda nela.</param>
/// <param name="journal">Anota que há um perfil aplicado (true) ou que voltou ao padrão (false).</param>
public sealed partial class GpuTuningViewModel(Func<NvmlTuner?> tuner, Func<bool> isProtected, Action<bool> journal) : ObservableObject
{
    [ObservableProperty] public partial string State { get; private set; } = "Lendo a placa...";
    [ObservableProperty] public partial string? Message { get; private set; }
    [ObservableProperty] public partial bool Available { get; private set; }
    [ObservableProperty] public partial string EconomicoText { get; private set; } = "";
    [ObservableProperty] public partial string EquilibradoText { get; private set; } = "";
    [ObservableProperty] public partial string PadraoText { get; private set; } = "";
    [ObservableProperty] public partial string ParrudoText { get; private set; } = "";

    public void Refresh()
    {
        if (tuner()?.Limits() is not { } l)
        {
            Available = false;
            State = "Perfis só para placas NVIDIA, pelo driver oficial (igual ao ResetExplode). AMD fica para depois.";
            return;
        }
        Available = true;
        EconomicoText = GpuProfiles.Describe(GpuProfiles.Plan(GpuProfileKind.Economico, l));
        EquilibradoText = GpuProfiles.Describe(GpuProfiles.Plan(GpuProfileKind.Equilibrado, l));
        PadraoText = GpuProfiles.Describe(GpuProfiles.Plan(GpuProfileKind.Padrao, l));
        ParrudoText = l.MaxPowerMw <= l.DefaultPowerMw
            ? "igual ao padrão: esta placa não deixa subir a energia"
            : GpuProfiles.Describe(GpuProfiles.Plan(GpuProfileKind.Parrudo, l));
        var now = tuner()?.PowerLimitMw();
        State = $"Energia agora: {(now is { } w ? $"{w / 1000.0:0} W" : "-")} (padrão {l.DefaultPowerMw / 1000.0:0} W, o driver aceita de {l.MinPowerMw / 1000.0:0} a {l.MaxPowerMw / 1000.0:0} W) · clock máximo {l.MaxClockMhz} MHz";
    }

    [RelayCommand]
    private void Apply(string kindName)
    {
        if (!Enum.TryParse<GpuProfileKind>(kindName, out var kind) || tuner() is not { } t || t.Limits() is not { } l)
            return;
        if (kind == GpuProfileKind.Parrudo && isProtected())
        {
            Message = "A placa está marcada como protegida (aba Testes ao vivo): o Parrudo não roda nela.";
            return;
        }
        var plan = GpuProfiles.Plan(kind, l);
        var problems = t.Apply(plan);
        journal(kind != GpuProfileKind.Padrao);
        Message = problems.Count == 0
            ? $"{GpuProfiles.Name(kind)} aplicado: {GpuProfiles.Describe(plan)}." +
              (kind == GpuProfileKind.Padrao ? " A placa está como veio de fábrica." : " Volta ao padrão quando você fechar o AfsBench ou reiniciar o PC.")
            : $"{GpuProfiles.Name(kind)}: parte não foi aplicada ({string.Join("; ", problems)}).";
        Refresh();
    }
}
