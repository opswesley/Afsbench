using AfsBench.App.ViewModels;
using AfsBench.Core.Drivers;
using AfsBench.Core.Network;
using AfsBench.Core.Storage;
using AfsBench.Windows.Network;
using Microsoft.Extensions.Logging.Abstractions;

namespace AfsBench.App.Tests;

/// <summary>Correções do QA: tudo com falsos, nada toca no sistema.</summary>
public sealed class QaAtualizacaoTests : IDisposable
{
    private readonly TempPaths temp = new();

    public void Dispose() => temp.Dispose();

    private sealed class InstaladorPreso : IDriverInstaller
    {
        public readonly TaskCompletionSource<DriverInstallResult> Fim = new();
        public int Pedidos;
        public bool IsInstalled() => false;
        public Task<DriverInstallResult> InstallAsync(CancellationToken ct)
        {
            Pedidos++;
            return Fim.Task;
        }
    }

    private ShellViewModel Shell(IDriverInstaller? pawnIo = null, NetworkViewModel? network = null, DriversViewModel? drivers = null) =>
        new(() => true, new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance),
            new SensorsViewModel(a => a()), pawnIo, network: network, drivers: drivers);

    [Fact]
    public async Task InstalandoPawnIo_NaoComecaOutra_EAtualizacaoEspera()
    {
        var falso = new InstaladorPreso();
        var shell = Shell(falso);
        Assert.False(shell.HasWorkInProgress);
        var primeira = shell.InstallPawnIoCommand.ExecuteAsync(null);
        Assert.True(shell.HasWorkInProgress);
        Assert.Contains("já está em andamento", shell.RunAiAction(AfsBench.Core.Ai.AiActions.Find("instalar_sensores")!));
        await shell.InstallPawnIoCommand.ExecuteAsync(null);
        Assert.Equal(1, falso.Pedidos);
        falso.Fim.SetResult(DriverInstallResult.NotInstalled);
        await primeira;
        Assert.False(shell.HasWorkInProgress);
    }

    [Fact]
    public void DriversOcupados_ChatPedeParaEsperar_EAtualizacaoEspera()
    {
        var drivers = new DriversViewModel(new DriversViewTests.FakeDrivers());
        var shell = Shell(drivers: drivers);
        typeof(DriversViewModel).GetProperty(nameof(DriversViewModel.IsBusy))!.SetValue(drivers, true);
        Assert.True(shell.HasWorkInProgress);
        Assert.Contains("Espere a operação atual", shell.RunAiAction(AfsBench.Core.Ai.AiActions.Find("instalar_driver_video")!));
    }

    [Fact]
    public void TesteDeDnsRodando_ChatNaoDizQueComecouOutroTeste()
    {
        var fim = new TaskCompletionSource<DnsTestResult>();
        var switcher = new DnsSwitcher(temp.Paths, (_, _) => (0, ""), () => []);
        var rede = new NetworkViewModel((_, _) => throw new NotSupportedException(), (_, _) => fim.Task,
            _ => Task.FromResult<IReadOnlyList<RouteHop>>([]), switcher, a => a());
        var shell = Shell(network: rede);
        _ = rede.TestAllDnsCommand.ExecuteAsync(null);
        Assert.True(rede.IsBusy);
        Assert.True(shell.HasWorkInProgress);
        Assert.Contains("Já tem um teste de rede", shell.RunAiAction(AfsBench.Core.Ai.AiActions.Find("testar_rede")!));
    }

    [Fact]
    public void GavetaDeAjustesAberta_AtualizacaoEspera()
    {
        var shell = Shell();
        shell.IsSettingsOpen = true;
        Assert.True(shell.HasWorkInProgress);
    }
}
