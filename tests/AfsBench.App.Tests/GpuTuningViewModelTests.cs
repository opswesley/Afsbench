using AfsBench.App.ViewModels;
using AfsBench.Core.Optimization;

namespace AfsBench.App.Tests;

/// <summary>Placa falsa: guarda o que pediram para aplicar e nunca toca numa placa de verdade.</summary>
internal sealed class FakeGpuTuner(GpuLimits limits, uint? nowMw = null) : IGpuTuner
{
    public List<GpuProfilePlan> Applied { get; } = [];
    public uint? NowMw { get; set; } = nowMw ?? limits.DefaultPowerMw;

    public GpuLimits? Limits() => limits;

    public uint? PowerLimitMw() => NowMw;

    public IReadOnlyList<string> Apply(GpuProfilePlan plan)
    {
        Applied.Add(plan);
        NowMw = plan.PowerMw;
        return [];
    }
}

public sealed class GpuTuningViewModelTests
{
    // RTX 5060: o driver aceita de 123 a 145 W, padrão 145 W, clock máximo 3.090 MHz.
    internal static readonly GpuLimits Rtx5060 = new(123_000, 145_000, 145_000, 3090);

    private static GpuTuningViewModel Vm(IGpuTuner? t, bool protegida = false, List<bool>? anotado = null)
    {
        var vm = new GpuTuningViewModel(() => t, () => protegida, on => anotado?.Add(on));
        vm.Refresh();
        return vm;
    }

    [Fact]
    public void Perfis_ParrudoIndisponivel_QuandoMaxIgualPadrao()
    {
        var vm = Vm(new FakeGpuTuner(Rtx5060));
        var parrudo = vm.Stops.Single(s => s.Kind == GpuProfileKind.Parrudo);
        Assert.False(parrudo.IsEnabled);
        Assert.Equal("não disponível nesta placa", parrudo.Hint);

        // Clicar nele não muda a escolha.
        vm.SelectCommand.Execute(parrudo);
        Assert.Equal(GpuProfileKind.Padrao, vm.Selected.Kind);
        Assert.False(parrudo.IsSelected);

        // Placa que deixa subir: o Parrudo acende com o máximo do driver.
        var solta = Vm(new FakeGpuTuner(Rtx5060 with { MaxPowerMw = 160_000 }));
        var p2 = solta.Stops.Single(s => s.Kind == GpuProfileKind.Parrudo);
        Assert.True(p2.IsEnabled);
        Assert.Equal("160 W", p2.Hint);
    }

    [Fact]
    public void Paradas_NaOrdemDoMaisFrioAoMaisForte_ComAsPosicoesDoModelo()
    {
        var vm = Vm(new FakeGpuTuner(Rtx5060));
        Assert.Equal([GpuProfileKind.Economico, GpuProfileKind.Equilibrado, GpuProfileKind.Padrao, GpuProfileKind.Parrudo], vm.Stops.Select(s => s.Kind));
        Assert.Equal([0.08, 0.36, 0.68, 0.92], vm.Stops.Select(s => s.Position));
        Assert.Equal(["Econômico", "Equilibrado", "Padrão", "Parrudo"], vm.Stops.Select(s => s.Name));
        Assert.Equal(["123 W", "131 W", "145 W", "não disponível nesta placa"], vm.Stops.Select(s => s.Hint));
    }

    [Theory]
    [InlineData(123_000u, GpuProfileKind.Economico)]
    [InlineData(130_500u, GpuProfileKind.Equilibrado)]
    [InlineData(145_000u, GpuProfileKind.Padrao)]
    public void Perfil_EmUso_PeloLimiteDeAgora(uint agora, GpuProfileKind esperado)
    {
        Assert.Equal(esperado, GpuTuningViewModel.KindFor(agora, Rtx5060));
        var vm = Vm(new FakeGpuTuner(Rtx5060, agora));
        Assert.Equal(esperado, vm.Active);
        Assert.Equal(esperado, vm.Selected.Kind);
        Assert.True(vm.Stops.Single(s => s.Kind == esperado).IsActive);
    }

    [Fact]
    public void Perfil_EmUso_ForaDosPerfis_NaoMarcaNenhum()
    {
        Assert.Null(GpuTuningViewModel.KindFor(138_000, Rtx5060));
        var vm = Vm(new FakeGpuTuner(Rtx5060, 138_000));
        Assert.Null(vm.Active);
        Assert.Equal("Em uso: 138 W, fora dos perfis", vm.InUseText);
        Assert.Equal(GpuProfileKind.Padrao, vm.Selected.Kind);
    }

    [Fact]
    public void Escolher_MudaOsQuadrosEALinhaDoLimite_SemAplicar()
    {
        var placa = new FakeGpuTuner(Rtx5060);
        var vm = Vm(placa);
        Assert.Equal(145, vm.LimitWatts);
        Assert.Equal("limite do perfil (145 W)", vm.LimitLegend);

        vm.SelectCommand.Execute(vm.Stops[0]);
        Assert.Equal(GpuProfileKind.Economico, vm.Selected.Kind);
        Assert.True(vm.Stops[0].IsSelected);
        Assert.False(vm.Stops[2].IsSelected);
        Assert.Equal(123, vm.LimitWatts);
        Assert.Equal("limite do perfil (123 W)", vm.LimitLegend);
        Assert.Equal("123 W", vm.LimitText);
        Assert.Equal("de 145 W possíveis", vm.LimitSub);
        Assert.Equal("2.290 MHz", vm.ClockText);
        Assert.Equal("máximo da placa 3.090 MHz", vm.ClockSub);
        Assert.Equal("Aplicar Econômico", vm.ApplyText);
        Assert.Empty(placa.Applied);

        vm.SelectCommand.Execute(vm.Stops[1]);
        Assert.Equal(130.5, vm.LimitWatts);
        Assert.Equal("limite do perfil (131 W)", vm.LimitLegend);
        Assert.Equal("2.590 MHz", vm.ClockText);

        vm.SelectCommand.Execute(vm.Stops[2]);
        Assert.Equal("sem teto", vm.ClockText);
        // A escala do gráfico passa um pouco do máximo, para a linha do limite não colar no topo.
        Assert.True(vm.ChartMax > 145);
    }

    [Fact]
    public void Aplicar_UsaOPerfilEscolhido_EVoltarAoPadrao()
    {
        var placa = new FakeGpuTuner(Rtx5060);
        var anotado = new List<bool>();
        var vm = Vm(placa, anotado: anotado);
        vm.SelectCommand.Execute(vm.Stops[1]);
        vm.ApplySelectedCommand.Execute(null);
        Assert.Equal(GpuProfileKind.Equilibrado, placa.Applied.Single().Kind);
        Assert.Equal(130_500u, placa.Applied[0].PowerMw);
        Assert.Equal(2590u, placa.Applied[0].ClockCapMhz);
        Assert.Equal(GpuProfileKind.Equilibrado, vm.Active);
        Assert.Equal("Em uso: Equilibrado, 131 W", vm.InUseText);
        Assert.StartsWith("Equilibrado aplicado", vm.Message);
        Assert.Equal([true], anotado);

        vm.ApplyCommand.Execute("Padrao");
        Assert.Equal(GpuProfileKind.Padrao, placa.Applied[^1].Kind);
        Assert.Equal(GpuProfileKind.Padrao, vm.Active);
        Assert.Equal(GpuProfileKind.Padrao, vm.Selected.Kind);
        Assert.Equal([true, false], anotado);
    }

    [Fact]
    public void Perfil_EmUso_DoisComOMesmoLimite_ValeOUltimoAplicado()
    {
        // O driver não deixa descer de 140 W: Econômico (116) e Equilibrado (130,5) caem os dois em 140 W.
        var apertada = new GpuLimits(140_000, 145_000, 145_000, 3090);
        Assert.Equal(GpuProfileKind.Economico, GpuTuningViewModel.KindFor(140_000, apertada));
        Assert.Equal(GpuProfileKind.Equilibrado, GpuTuningViewModel.KindFor(140_000, apertada, GpuProfileKind.Equilibrado));
        // O preferido só vale se bater com o limite.
        Assert.Equal(GpuProfileKind.Padrao, GpuTuningViewModel.KindFor(145_000, apertada, GpuProfileKind.Equilibrado));

        var vm = Vm(new FakeGpuTuner(apertada));
        vm.SelectCommand.Execute(vm.Stops[1]);
        vm.ApplySelectedCommand.Execute(null);
        Assert.Equal(GpuProfileKind.Equilibrado, vm.Active);
        Assert.Equal(GpuProfileKind.Equilibrado, vm.Selected.Kind);
        Assert.True(vm.Stops[1].IsActive);
        Assert.False(vm.Stops[0].IsActive);
        vm.Refresh();
        Assert.Equal(GpuProfileKind.Equilibrado, vm.Active);
    }

    [Fact]
    public void Aplicar_NaParadaEmUso_DizAplicarDeNovo_EContinuaAtivo()
    {
        var vm = Vm(new FakeGpuTuner(Rtx5060));
        Assert.Equal(GpuProfileKind.Padrao, vm.Active);
        Assert.Equal("Aplicar de novo", vm.ApplyText);
        Assert.True(vm.ApplySelectedCommand.CanExecute(null));
        vm.SelectCommand.Execute(vm.Stops[0]);
        Assert.Equal("Aplicar Econômico", vm.ApplyText);
        vm.ApplySelectedCommand.Execute(null);
        Assert.Equal("Aplicar de novo", vm.ApplyText);
    }

    [Fact]
    public void Parrudo_NaPlacaProtegida_FicaApagado()
    {
        var vm = Vm(new FakeGpuTuner(Rtx5060 with { MaxPowerMw = 160_000 }), protegida: true);
        var parrudo = vm.Stops[3];
        Assert.False(parrudo.IsEnabled);
        Assert.Equal("placa protegida", parrudo.Hint);
        Assert.Contains("protegida", parrudo.Tip);
        vm.SelectCommand.Execute(parrudo);
        Assert.Equal(GpuProfileKind.Padrao, vm.Selected.Kind);
    }

    [Fact]
    public void Parrudo_NaPlacaProtegida_NaoAplica()
    {
        var placa = new FakeGpuTuner(Rtx5060 with { MaxPowerMw = 160_000 });
        var vm = Vm(placa, protegida: true);
        // A parada está apagada; o bloqueio do comando continua valendo mesmo assim.
        vm.ApplyCommand.Execute("Parrudo");
        Assert.Empty(placa.Applied);
        Assert.Contains("protegida", vm.Message);
    }

    [Fact]
    public void SemNvidia_SemPerfis_EOAvisoContinua()
    {
        var vm = Vm(null);
        Assert.False(vm.Available);
        Assert.StartsWith("Perfis só para placas NVIDIA", vm.State);
        Assert.Null(vm.LimitWatts);
        Assert.All(vm.Stops, s => Assert.False(s.IsEnabled));
    }
}
