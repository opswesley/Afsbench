using AfsBench.App.ViewModels;
using AfsBench.Core.Sensors;

namespace AfsBench.App.Tests;

public class OverviewRefreshPolicyTests
{
    [Fact]
    public void StaticDue_Escondido_NaoLeNemConta()
    {
        var tick = 0;
        for (var i = 0; i < 100; i++)
            Assert.False(OverviewRefreshPolicy.StaticDue(false, ref tick));
        Assert.Equal(0, tick);
    }

    [Fact]
    public void StaticDue_NaTela_ALeituraZeroEDepoisACada30()
    {
        var tick = 0;
        var due = new List<int>();
        for (var i = 0; i < 65; i++)
            if (OverviewRefreshPolicy.StaticDue(true, ref tick))
                due.Add(i);
        Assert.Equal([0, 30, 60], due);
    }

    [Fact]
    public void RareDue_NuncaLido_OuPassouDeCincoMinutos()
    {
        var now = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        Assert.True(OverviewRefreshPolicy.RareDue(null, now));
        Assert.False(OverviewRefreshPolicy.RareDue(now.AddMinutes(-4), now));
        Assert.True(OverviewRefreshPolicy.RareDue(now.AddMinutes(-5), now));
    }

    [Fact]
    public async Task Vm_Escondido_NaoFazLeiturasPesadas_EAoAbrirLeTudo()
    {
        var vm = HomeSamples.Vm();
        var processes = 0;
        var plans = 0;
        vm.Processes = () => ++processes;
        vm.PowerPlan = () => { plans++; return Guid.Empty; };

        vm.Add(new SensorSnapshot(HomeSamples.Now, [])); // leitura inicial, com a tela aberta
        await vm.SlowRead;
        Assert.Equal(1, processes);
        Assert.Equal(1, plans);

        vm.IsShown = false;
        for (var i = 0; i < 70; i++)
            vm.Add(new SensorSnapshot(HomeSamples.Now, []));
        vm.Refresh(); // o aviso de layout mudou com a tela escondida
        await vm.SlowRead;
        Assert.Equal(1, processes);
        Assert.Equal(1, plans);

        vm.IsShown = true;
        await vm.SlowRead;
        Assert.Equal(2, processes);
        Assert.Equal(2, plans);
    }

    [Fact]
    public async Task Vm_NaTela_PlanoDeEnergiaSoDeCincoEmCincoMinutos_ProcessosACada30Leituras()
    {
        var vm = HomeSamples.Vm();
        var processes = 0;
        var plans = 0;
        vm.Processes = () => ++processes;
        vm.PowerPlan = () => { plans++; return Guid.Empty; };

        for (var i = 0; i < 61; i++)
        {
            vm.Add(new SensorSnapshot(HomeSamples.Now, []));
            await vm.SlowRead;
        }
        Assert.Equal(3, processes);
        Assert.Equal(1, plans);
    }
}
