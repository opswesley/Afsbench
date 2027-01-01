using AfsBench.Core.Optimization;

namespace AfsBench.Core.Tests.Updates;

public class GpuRestoreTests
{
    private sealed class Falsa(bool responde, bool recusa) : IGpuTuner
    {
        public GpuLimits? Limits() => responde ? new GpuLimits(100_000, 200_000, 150_000, 2500) : null;
        public uint? PowerLimitMw() => null;
        public IReadOnlyList<string> Apply(GpuProfilePlan plan) => recusa ? ["o driver recusou"] : [];
    }

    // A marca do perfil só pode ser apagada quando a placa voltou mesmo ao padrão.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void SoContaComoRestauradaSemProblemaNenhum(bool responde, bool recusa, bool esperado) =>
        Assert.Equal(esperado, GpuProfiles.TryRestoreDefault(new Falsa(responde, recusa)));
}
