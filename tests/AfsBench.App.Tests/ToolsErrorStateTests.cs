using AfsBench.App.ViewModels;
using AfsBench.Core.Network;
using AfsBench.Core.Storage;
using AfsBench.Windows.Drivers;
using AfsBench.Windows.Network;

namespace AfsBench.App.Tests;

/// <summary>Ferramentas: estados da tela quando o teste é parado, a internet cai ou a leitura falha. Tudo com falsos.</summary>
public sealed class ToolsErrorStateTests
{
    private static DnsSwitcher Switcher() => new(new AppPaths(Path.Combine(Path.GetTempPath(), "afsbench-toolserr", Guid.NewGuid().ToString("N"))),
        (_, _) => (0, ""), () => []);

    [Fact]
    public async Task DnsTest_Cancelled_ResetsUnfinishedRows()
    {
        var vm = new NetworkViewModel((_, _) => throw new NotSupportedException(),
            async (p, ct) =>
            {
                await Task.Yield();
                if (p.Name != "Google")
                    throw new OperationCanceledException(ct);
                return new DnsTestResult(p, 10, 0, 6);
            },
            _ => Task.FromResult<IReadOnlyList<RouteHop>>([]), Switcher(), a => a());
        await vm.TestAllDnsCommand.ExecuteAsync(null);
        Assert.DoesNotContain(vm.DnsList, d => d.Result is "na fila" or "testando...");
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task DnsTest_NoInternet_ShowsMessage_AndApplyIsDisabledWhileBusy()
    {
        var gate = new TaskCompletionSource();
        var vm = new NetworkViewModel((_, _) => throw new NotSupportedException(),
            async (p, _) => { await gate.Task; throw new HttpRequestException("sem rede"); },
            _ => Task.FromResult<IReadOnlyList<RouteHop>>([]), Switcher(), a => a());
        var run = vm.TestAllDnsCommand.ExecuteAsync(null);
        Assert.False(vm.ApplyCommand.CanExecute(vm.DnsList[0]));
        gate.SetResult();
        await run;
        Assert.True(vm.ApplyCommand.CanExecute(vm.DnsList[0]));
        Assert.StartsWith("Sem internet", vm.Message);
        Assert.DoesNotContain(vm.DnsList, d => d.Result is "na fila" or "testando...");
    }

    [Fact]
    public async Task Connection_NoInternet_DoesNotThrow()
    {
        var vm = new NetworkViewModel((_, _) => throw new HttpRequestException("sem rede"),
            (p, _) => throw new NotSupportedException(), _ => Task.FromResult<IReadOnlyList<RouteHop>>([]), Switcher(), a => a());
        await vm.TestConnectionCommand.ExecuteAsync(null);
        Assert.StartsWith("Sem internet", vm.Message);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Battery_ReadFails_ShowsTextInsteadOfCrashing()
    {
        var vm = new BatteryViewModel(() => throw new InvalidOperationException("wmi"));
        await vm.RefreshAsync();
        Assert.Empty(vm.Cards);
        Assert.StartsWith("Não deu para ler", vm.EmptyText);
        Assert.False(vm.IsBusy);
    }

    private sealed class FakeDrivers : IDriverService
    {
        public bool FailRead;
        public Exception? CheckError;
        public Action? OnCheck;
        public IReadOnlyList<GpuDriverStatus> ReadGpus() => FailRead ? throw new InvalidOperationException("x")
            : [new GpuDriverStatus { Vendor = "NVIDIA", GpuName = "RTX", Installed = "1" }];
        public BoardInfo ReadBoard() => new("A", "B", "1", "", "");
        public IReadOnlyList<DriverRow> Inventory() => [];
        public BackupInfo? LastBackup() => null;
        public Task CheckNvidiaAsync(GpuDriverStatus gpu, bool studio, CancellationToken ct)
        {
            if (CheckError is not null)
                throw CheckError;
            OnCheck?.Invoke();
            gpu.Latest = studio ? "S" : "G";
            return Task.CompletedTask;
        }
        public Task CheckAmdAsync(GpuDriverStatus gpu, CancellationToken ct) => Task.CompletedTask;
        public Task<string> DownloadAndLaunchAsync(GpuDriverStatus gpu, Action<string, double> progress, CancellationToken ct) => Task.FromResult("");
        public Task<IReadOnlyList<WuDriver>> SearchWindowsUpdateAsync() => Task.FromResult<IReadOnlyList<WuDriver>>([]);
        public Task<string> InstallWindowsUpdateAsync(IReadOnlyList<WuDriver> items, Action<string> progress, CancellationToken ct) => Task.FromResult("");
        public Task<string> BackupAsync(Action<string> progress, CancellationToken ct) => Task.FromResult("");
        public void OpenUrl(string url) { }
    }

    [Fact]
    public async Task Drivers_ReadFails_ShowsFailureAndRetryWorks()
    {
        var fake = new FakeDrivers { FailRead = true };
        var vm = new DriversViewModel(fake);
        await vm.LoadAsync();
        Assert.True(vm.LoadFailed);
        Assert.StartsWith("Não deu", vm.BoardText);
        fake.FailRead = false;
        await vm.RetryLoadCommand.ExecuteAsync(null);
        Assert.False(vm.LoadFailed);
        Assert.Equal("A B", vm.BoardText);
        Assert.NotNull(vm.Main);
    }

    [Fact]
    public async Task Drivers_Check_NoInternet_ShowsMessage()
    {
        var fake = new FakeDrivers { CheckError = new HttpRequestException("sem rede") };
        var vm = new DriversViewModel(fake);
        await vm.LoadAsync();
        await vm.CheckCommand.ExecuteAsync(vm.Main);
        Assert.StartsWith("Sem internet", vm.Main!.Message);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Drivers_ChannelSwitchDuringCheck_DiscardsStaleResult()
    {
        var fake = new FakeDrivers();
        var vm = new DriversViewModel(fake);
        await vm.LoadAsync();
        fake.OnCheck = () => vm.Studio = true;
        await vm.CheckCommand.ExecuteAsync(vm.Main);
        Assert.Null(vm.Main!.Latest);
        Assert.False(vm.Main.UpdateAvailable);
    }
}
