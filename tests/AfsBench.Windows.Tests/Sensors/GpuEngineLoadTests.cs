using AfsBench.Windows.Sensors;

namespace AfsBench.Windows.Tests.Sensors;

public class GpuEngineLoadTests
{
    [Fact]
    public void SomaOsProcessosDeCadaMotor_EFicaComOMotorMaisOcupado()
    {
        var r = GpuEngineLoad.Compute(
        [
            ("pid_10_luid_0x00000000_0x0000AAAA_phys_0_eng_0_engtype_3D", 30.0),
            ("pid_20_luid_0x00000000_0x0000AAAA_phys_0_eng_0_engtype_3D", 25.5),
            ("pid_10_luid_0x00000000_0x0000AAAA_phys_0_eng_3_engtype_Copy", 5.0),
        ]);
        Assert.Equal(55.5, r!.Value, 3);
    }

    [Fact]
    public void FicaComAPlacaMaisOcupada_QuandoTemDuas_ENuncaPassaDe100()
    {
        var r = GpuEngineLoad.Compute(
        [
            ("pid_1_luid_0x0_0xAAAA_phys_0_eng_0_engtype_3D", 10.0),
            ("pid_1_luid_0x0_0xBBBB_phys_0_eng_0_engtype_3D", 70.0),
            ("pid_2_luid_0x0_0xBBBB_phys_0_eng_0_engtype_3D", 60.0),
        ]);
        Assert.Equal(100.0, r!.Value, 3);
    }

    [Fact]
    public void SemInstancias_OuNomeEstranho_DevolveNulo()
    {
        Assert.Null(GpuEngineLoad.Compute([]));
        Assert.Null(GpuEngineLoad.Compute([("qualquer coisa", 50.0)]));
    }

    [Fact]
    public async Task LeEmSegundoPlano_ENuncaEspera_EErroNaLeituraNaoDerruba()
    {
        var calls = 0;
        var load = new GpuEngineLoad(() => { calls++; throw new InvalidOperationException("sem contador"); });
        Assert.Null(load.Latest());
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(1, calls);
        Assert.Null(load.Latest()); // dentro do intervalo: não lê de novo
        Assert.Equal(1, calls);
    }
}
