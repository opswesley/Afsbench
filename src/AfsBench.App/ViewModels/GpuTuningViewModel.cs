using System.Globalization;
using AfsBench.Core.Optimization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Uma parada do seletor deslizante (um perfil). O texto embaixo é o limite em W ou o motivo de estar apagada. O ícone
/// (folha, balança, alvo e chama) fica na tela.
/// </summary>
public sealed partial class GpuProfileStop(GpuProfileKind kind, double position) : ObservableObject
{
    public GpuProfileKind Kind { get; } = kind;
    public string Name { get; } = GpuProfiles.Name(kind);

    /// <summary>Onde a parada fica na linha, de 0 (esquerda) a 1 (direita).</summary>
    public double Position { get; } = position;

    [ObservableProperty] public partial string Hint { get; set; } = "";
    [ObservableProperty] public partial string? Tip { get; set; }
    [ObservableProperty] public partial bool IsEnabled { get; set; }
    [ObservableProperty] public partial bool IsSelected { get; set; }

    /// <summary>É o perfil aplicado agora na placa.</summary>
    [ObservableProperty] public partial bool IsActive { get; set; }
}

/// <summary>
/// Perfis da placa NVIDIA (lógica do ResetExplode): limite de energia e teto de clock pelo driver. Temporário de
/// propósito: fechar o AfsBench volta ao padrão, e se ele fechar errado, a próxima abertura volta. Reiniciar o PC também.
/// Na tela, os perfis são paradas de um seletor deslizante: escolher uma parada só mostra o efeito (os quadros e a
/// linha do limite no gráfico); quem mexe na placa é o botão Aplicar.
/// </summary>
/// <param name="tuner">Null enquanto o driver ainda não abriu ou sem NVIDIA.</param>
/// <param name="isProtected">Placa marcada como protegida (aba Testes ao vivo): o Parrudo não roda nela.</param>
/// <param name="journal">Anota que há um perfil aplicado (true) ou que voltou ao padrão (false).</param>
public sealed partial class GpuTuningViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly Func<IGpuTuner?> tuner;
    private readonly Func<bool> isProtected;
    private readonly Action<bool> journal;
    private GpuLimits? limits;
    // O último perfil aplicado com sucesso: desempata quando dois perfis dão o mesmo limite de energia.
    private GpuProfileKind? lastApplied;

    public GpuTuningViewModel(Func<IGpuTuner?> tuner, Func<bool> isProtected, Action<bool> journal)
    {
        this.tuner = tuner;
        this.isProtected = isProtected;
        this.journal = journal;
        Stops =
        [
            new(GpuProfileKind.Economico, Position(GpuProfileKind.Economico)),
            new(GpuProfileKind.Equilibrado, Position(GpuProfileKind.Equilibrado)),
            new(GpuProfileKind.Padrao, Position(GpuProfileKind.Padrao)),
            new(GpuProfileKind.Parrudo, Position(GpuProfileKind.Parrudo)),
        ];
        Selected = Stops[2];
        Select(GpuProfileKind.Padrao);
    }

    [ObservableProperty] public partial string State { get; private set; } = "Lendo a placa...";
    [ObservableProperty] public partial string? Message { get; private set; }
    [ObservableProperty] public partial bool Available { get; private set; }
    [ObservableProperty] public partial string PadraoText { get; private set; } = "";
    [ObservableProperty] public partial string ParrudoText { get; private set; } = "";

    /// <summary>As 4 paradas, do mais frio ao mais forte.</summary>
    public IReadOnlyList<GpuProfileStop> Stops { get; }

    /// <summary>A parada escolhida no seletor (ainda não aplicada).</summary>
    [ObservableProperty] public partial GpuProfileStop Selected { get; private set; }

    /// <summary>O perfil aplicado agora, pelo limite de energia que o driver informa. Null = fora dos perfis ou sem leitura.</summary>
    [ObservableProperty] public partial GpuProfileKind? Active { get; private set; }
    [ObservableProperty] public partial string InUseText { get; private set; } = "Em uso: sem leitura";

    // Os 4 quadros de efeito da parada escolhida.
    [ObservableProperty] public partial string LimitText { get; private set; } = "-";
    [ObservableProperty] public partial string LimitSub { get; private set; } = "";
    [ObservableProperty] public partial string ClockText { get; private set; } = "-";
    [ObservableProperty] public partial string ClockSub { get; private set; } = "";
    [ObservableProperty] public partial string FpsText { get; private set; } = "";
    [ObservableProperty] public partial string TempText { get; private set; } = "";
    [ObservableProperty] public partial string ApplyText { get; private set; } = "Aplicar";

    /// <summary>Limite (W) da parada escolhida, para a linha tracejada do gráfico. Null sem perfis.</summary>
    [ObservableProperty] public partial double? LimitWatts { get; private set; }
    [ObservableProperty] public partial string LimitLegend { get; private set; } = "";

    /// <summary>Topo da escala do gráfico de consumo (W).</summary>
    [ObservableProperty] public partial double ChartMax { get; private set; } = 160;

    /// <summary>Onde cada perfil fica na linha do seletor (as mesmas posições do modelo aprovado).</summary>
    public static double Position(GpuProfileKind kind) => kind switch
    {
        GpuProfileKind.Economico => 0.08,
        GpuProfileKind.Equilibrado => 0.36,
        GpuProfileKind.Padrao => 0.68,
        _ => 0.92,
    };

    /// <summary>
    /// Qual perfil bate com o limite de energia de agora (com 1 W de folga). Quando dois perfis dão o mesmo limite, vale
    /// o preferido (o último aplicado com sucesso), se ele bater; senão o Padrão vem primeiro (o Parrudo de uma placa que
    /// não deixa subir é igual ao Padrão). O teto de clock não entra: o driver não informa.
    /// </summary>
    public static GpuProfileKind? KindFor(uint powerMw, GpuLimits l, GpuProfileKind? preferred = null)
    {
        bool Bate(GpuProfileKind k) => Math.Abs((double)GpuProfiles.Plan(k, l).PowerMw - powerMw) <= 1000;
        if (preferred is { } p && Bate(p))
            return p;
        foreach (var kind in new[] { GpuProfileKind.Padrao, GpuProfileKind.Economico, GpuProfileKind.Equilibrado, GpuProfileKind.Parrudo })
            if (Bate(kind))
                return kind;
        return null;
    }

    /// <summary>O Parrudo só existe quando o driver deixa passar do padrão.</summary>
    public static bool ParrudoAvailable(GpuLimits l) => l.MaxPowerMw > l.DefaultPowerMw;

    public void Refresh()
    {
        if (tuner()?.Limits() is not { } l)
        {
            limits = null;
            Available = false;
            Active = null;
            InUseText = "Em uso: sem leitura";
            State = "Perfis só para placas NVIDIA, pelo driver oficial (igual ao ResetExplode). AMD fica para depois.";
            foreach (var s in Stops)
            {
                s.IsEnabled = false;
                s.IsActive = false;
                s.Hint = "";
                s.Tip = null;
            }
            Select(GpuProfileKind.Padrao);
            return;
        }
        limits = l;
        Available = true;
        PadraoText = GpuProfiles.Describe(GpuProfiles.Plan(GpuProfileKind.Padrao, l));
        ParrudoText = ParrudoAvailable(l)
            ? GpuProfiles.Describe(GpuProfiles.Plan(GpuProfileKind.Parrudo, l))
            : "igual ao padrão: esta placa não deixa subir a energia";
        ChartMax = Math.Max(l.MaxPowerMw, l.DefaultPowerMw) / 1000.0 * 1.1;

        var now = tuner()?.PowerLimitMw();
        Active = now is { } mw ? KindFor(mw, l, lastApplied) : null;
        var protegida = isProtected();
        InUseText = now is not { } w ? "Em uso: sem leitura"
            : Active is { } a ? $"Em uso: {GpuProfiles.Name(a)}, {Watts(w)}"
            : $"Em uso: {Watts(w)}, fora dos perfis";
        foreach (var s in Stops)
        {
            var plan = GpuProfiles.Plan(s.Kind, l);
            // O Parrudo apaga quando a placa não deixa subir a energia ou quando está protegida (aba Testes ao vivo).
            var semParrudo = s.Kind == GpuProfileKind.Parrudo && !ParrudoAvailable(l);
            var travado = s.Kind == GpuProfileKind.Parrudo && !semParrudo && protegida;
            s.IsEnabled = !semParrudo && !travado;
            s.IsActive = s.Kind == Active;
            s.Hint = semParrudo ? "não disponível nesta placa" : travado ? "placa protegida" : Watts(plan.PowerMw);
            s.Tip = semParrudo ? $"{ParrudoText}."
                : travado ? "A placa está marcada como protegida (aba Testes ao vivo): o Parrudo não roda nela."
                : $"{GpuProfiles.Describe(plan)}: {Effect(s.Kind, l)}.";
        }
        State = $"Energia agora: {(now is { } p ? Watts(p) : "-")} (padrão {Watts(l.DefaultPowerMw)}, o driver aceita de {Watts(l.MinPowerMw)} a {Watts(l.MaxPowerMw)}), clock máximo {l.MaxClockMhz.ToString("N0", PtBr)} MHz";
        Select(Active ?? GpuProfileKind.Padrao);
    }

    /// <summary>Escolhe a parada (sem aplicar). Uma parada apagada não pode ser escolhida.</summary>
    [RelayCommand]
    private void SelectStop(GpuProfileStop? stop)
    {
        if (stop is { IsEnabled: true })
            Select(stop.Kind);
    }

    /// <summary>O mesmo que <see cref="SelectStopCommand"/>; nome curto para a tela.</summary>
    public IRelayCommand<GpuProfileStop?> SelectCommand => SelectStopCommand;

    private void Select(GpuProfileKind kind)
    {
        var stop = Stops.First(s => s.Kind == kind);
        Selected = stop;
        foreach (var s in Stops)
            s.IsSelected = ReferenceEquals(s, stop);
        // Reaplicar a parada em uso continua possível (corrige o teto de clock, que o driver não informa).
        ApplyText = kind == Active ? "Aplicar de novo" : $"Aplicar {stop.Name}";
        if (limits is not { } l)
        {
            LimitWatts = null;
            LimitLegend = "";
            LimitText = ClockText = "-";
            LimitSub = ClockSub = FpsText = TempText = "";
            return;
        }
        var plan = GpuProfiles.Plan(kind, l);
        LimitWatts = plan.PowerMw / 1000.0;
        LimitLegend = $"limite do perfil ({Watts(plan.PowerMw)})";
        LimitText = Watts(plan.PowerMw);
        LimitSub = $"de {Watts(l.MaxPowerMw)} possíveis";
        ClockText = plan.ClockCapMhz is { } cap ? $"{cap.ToString("N0", PtBr)} MHz" : "sem teto";
        ClockSub = $"máximo da placa {l.MaxClockMhz.ToString("N0", PtBr)} MHz";
        (FpsText, TempText) = kind switch
        {
            GpuProfileKind.Economico => ("cerca de 10% menos FPS", "uns 8 °C mais fria"),
            GpuProfileKind.Equilibrado => ("cerca de 3% menos FPS", "uns 4 °C mais fria"),
            GpuProfileKind.Parrudo => ("um pouco mais de FPS", "um pouco mais quente"),
            _ => ("FPS de fábrica", "temperatura de fábrica"),
        };
    }

    // O que muda na prática, para a dica de cada parada.
    private static string Effect(GpuProfileKind kind, GpuLimits l) => kind switch
    {
        GpuProfileKind.Economico => "menos calor e barulho",
        GpuProfileKind.Equilibrado => "quase o mesmo FPS, mais fria",
        GpuProfileKind.Parrudo => ParrudoAvailable(l) ? "mais FPS, mais calor" : $"esta placa não deixa passar de {Watts(l.MaxPowerMw)}",
        _ => "como veio de fábrica",
    };

    private static string Watts(uint mw) => $"{(mw / 1000.0).ToString("0", PtBr)} W";

    /// <summary>Aplica a parada escolhida no seletor.</summary>
    [RelayCommand]
    private void ApplySelected() => Apply(Selected.Kind.ToString());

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
        // Padrão com erro: o perfil antigo pode ter ficado na placa, então a marca continua.
        journal(kind != GpuProfileKind.Padrao || problems.Count > 0);
        if (problems.Count == 0)
            lastApplied = kind;
        Message = problems.Count == 0
            ? $"{GpuProfiles.Name(kind)} aplicado: {GpuProfiles.Describe(plan)}." +
              (kind == GpuProfileKind.Padrao ? " A placa está como veio de fábrica." : " Volta ao padrão quando você fechar o AfsBench ou reiniciar o PC.")
            : $"{GpuProfiles.Name(kind)}: parte não foi aplicada ({string.Join("; ", problems)}).";
        Refresh();
    }
}
