using AfsBench.App.ViewModels;
using AfsBench.Core.Network;
using AfsBench.Core.Storage;
using AfsBench.Windows.Network;

namespace AfsBench.App.Tests;

/// <summary>DNS falso: nada vai para a rede e o netsh nunca roda.</summary>
public sealed class NetworkViewModelTests
{
    [Fact]
    public async Task DnsTest_ColorsBySpeed_AndSortsFastestFirst()
    {
        var times = new Dictionary<string, double?> { ["Google"] = 45, ["Cloudflare"] = 12, ["OpenDNS (Cisco)"] = 130 };
        var switcher = new DnsSwitcher(new AppPaths(Path.Combine(Path.GetTempPath(), "afsbench-netvm", Guid.NewGuid().ToString("N"))),
            (_, _) => (0, ""), () => []);
        var vm = new NetworkViewModel((_, _) => throw new NotSupportedException(),
            (p, _) => Task.FromResult(times.TryGetValue(p.Name, out var ms) && ms is { } t
                ? new DnsTestResult(p, t, 0, 6) : new DnsTestResult(p, null, 6, 6)),
            _ => Task.FromResult<IReadOnlyList<RouteHop>>([]), switcher, a => a());

        Assert.Equal("Google", vm.DnsList[0].Name); // antes do teste: o mais conhecido primeiro
        await vm.TestAllDnsCommand.ExecuteAsync(null);

        Assert.Equal(["Cloudflare", "Google", "OpenDNS (Cisco)"], vm.DnsList.Take(3).Select(d => d.Name));
        Assert.Equal(["Rapido", "Medio", "Lento"], vm.DnsList.Take(3).Select(d => d.Speed));
        Assert.True(vm.DnsList[0].IsBest);
        Assert.Equal("Lento", vm.DnsList[^1].Speed); // sem resposta vai para o fim, em vermelho
    }
}
