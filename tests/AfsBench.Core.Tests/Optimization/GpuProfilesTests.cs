using AfsBench.Core.Optimization;

namespace AfsBench.Core.Tests.Optimization;

/// <summary>Só as contas dos perfis: nenhuma placa é tocada.</summary>
public sealed class GpuProfilesTests
{
    // RX/RTX genérica: o driver aceita de 100 a 160 W, padrão 145 W, clock máximo 3.090 MHz.
    private static readonly GpuLimits L = new(100_000, 160_000, 145_000, 3090);

    [Fact]
    public void Profiles_StayInsideWhatTheDriverAccepts()
    {
        Assert.Equal(new GpuProfilePlan(GpuProfileKind.Economico, 116_000, 2290), GpuProfiles.Plan(GpuProfileKind.Economico, L));
        Assert.Equal(new GpuProfilePlan(GpuProfileKind.Equilibrado, 130_500, 2590), GpuProfiles.Plan(GpuProfileKind.Equilibrado, L));
        Assert.Equal(new GpuProfilePlan(GpuProfileKind.Padrao, 145_000, null), GpuProfiles.Plan(GpuProfileKind.Padrao, L));
        Assert.Equal(new GpuProfilePlan(GpuProfileKind.Parrudo, 160_000, null), GpuProfiles.Plan(GpuProfileKind.Parrudo, L));
    }

    [Fact]
    public void EconomicalPower_NeverBelowTheMinimum_AndNoSillyClockCap()
    {
        var weak = new GpuLimits(140_000, 150_000, 145_000, 900); // placa que quase não deixa baixar, clock baixo
        var p = GpuProfiles.Plan(GpuProfileKind.Economico, weak);
        Assert.Equal(140_000u, p.PowerMw);
        Assert.Null(p.ClockCapMhz);
        Assert.Equal("140 W · sem teto de clock", GpuProfiles.Describe(p));
    }
}
