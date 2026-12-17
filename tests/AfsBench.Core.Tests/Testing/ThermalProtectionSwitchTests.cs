using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Testing;

/// <summary>A chave "Proteção de temperatura": ligada de fábrica; desligada, o teste nunca para por calor nem por falta de leitura.</summary>
public class ThermalProtectionSwitchTests
{
    private static readonly TestLoads All = new(Cpu: true, Ram: false, Gpu: true);

    private static GuardReadings Quente(double cpu, double gpu) => new(cpu, gpu, 0, 0, false);

    [Fact]
    public void Settings_VemLigada_ESalva()
    {
        Assert.True(new AppSettings().ThermalProtection);
        Assert.False(new AppSettings { ThermalProtection = false }.Normalize().ThermalProtection);
    }

    [Fact]
    public void Ligada_ParaNoLimite()
    {
        var guard = new SafetyGuard(All, new GuardLimits(85, 83));
        Assert.Equal(GuardLevel.Stop, guard.Evaluate(Quente(86, 60)).Level);
        Assert.Equal(GuardLevel.Stop, guard.Evaluate(Quente(60, 90)).Level);
    }

    [Fact]
    public void Desligada_NaoParaPorCalor_SoAvisa()
    {
        var guard = new SafetyGuard(All, new GuardLimits(85, 83, Enforce: false));
        var d = guard.Evaluate(Quente(99, 99));
        Assert.Equal(GuardLevel.Warning, d.Level);
        Assert.Contains("proteção desligada", d.Message);
    }

    [Fact]
    public void Desligada_NaoParaPorFaltaDeLeitura()
    {
        var guard = new SafetyGuard(All, new GuardLimits(85, 83, Enforce: false));
        for (var i = 0; i < 10; i++)
            Assert.NotEqual(GuardLevel.Stop, guard.Evaluate(new GuardReadings(null, null, 0, 0, false)).Level);
    }

    [Fact]
    public void Desligada_ErrosDeCalculoOuMemoriaContinuamParando()
    {
        var guard = new SafetyGuard(All, new GuardLimits(85, 83, Enforce: false));
        Assert.Equal(GuardLevel.Stop, guard.Evaluate(new GuardReadings(60, 60, 0, 0, false, CpuErrors: 1)).Level);
        Assert.Equal(GuardLevel.Stop, guard.Evaluate(new GuardReadings(60, 60, 3, 0, false)).Level);
    }

    [Fact]
    public void Preflight_Ligada_RecusaPecaQuente_Desligada_Libera()
    {
        var quente = ThermalLimitsTests.Snap(
            ThermalLimitsTests.R("c", "CPU", SensorKind.Temperature, "Core (Tctl/Tdie)", 84),
            ThermalLimitsTests.R("g", "GPU", SensorKind.Temperature, "GPU Core", 80));
        Assert.NotNull(TestRunner.Preflight(All, new RunOptions(), quente, new GuardLimits(85, 83)));
        Assert.Null(TestRunner.Preflight(All, new RunOptions(), quente, new GuardLimits(85, 83, Enforce: false)));
        // Sem nenhuma leitura de temperatura também libera quando desligada.
        Assert.Null(TestRunner.Preflight(All, new RunOptions(), ThermalLimitsTests.Snap(), new GuardLimits(85, 83, Enforce: false)));
    }

    [Fact]
    public void Preflight_PlacaMarcadaComoProtegida_ContinuaBloqueando()
    {
        Assert.NotNull(TestRunner.Preflight(All, new RunOptions(GpuProtected: true), ThermalLimitsTests.Snap(), new GuardLimits(85, 83, Enforce: false)));
    }
}
