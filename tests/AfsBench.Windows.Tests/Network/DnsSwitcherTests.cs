using AfsBench.Core.Storage;
using AfsBench.Windows.Network;

namespace AfsBench.Windows.Tests.Network;

/// <summary>Os comandos são só anotados (o netsh de verdade nunca roda nos testes) e o DNS do PC não muda.</summary>
public sealed class DnsSwitcherTests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-dns", Guid.NewGuid().ToString("N")));
    private readonly List<string> commands = [];
    private IReadOnlyList<DnsAdapter> current = [new("{A}", 12, "Ethernet", "Cabo", true, ["192.168.0.1"])];

    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    private DnsSwitcher Switcher(int code = 0) => new(paths, (exe, args) =>
    {
        commands.Add($"{exe} {args}");
        return (exe == "netsh.exe" ? code : 0, code == 0 ? "" : "Acesso negado.");
    }, () => current);

    [Fact]
    public void Apply_SetsBothServers_ByInterfaceNumber_AndFlushes()
    {
        Assert.Null(Switcher().Apply("1.1.1.1", "1.0.0.1"));
        Assert.Equal([
            "netsh.exe interface ipv4 set dnsservers name=12 source=static address=1.1.1.1 register=primary validate=no",
            "netsh.exe interface ipv4 add dnsservers name=12 address=1.0.0.1 index=2 validate=no",
            "ipconfig.exe /flushdns"], commands);
    }

    [Fact]
    public void RestoreOriginal_PutsBackTheAutomaticDns_FromBeforeTheFirstChange()
    {
        var s = Switcher();
        s.Apply("1.1.1.1", null);
        // Já estava trocado quando trocou de novo: o "antes" continua sendo o do provedor.
        current = [new("{A}", 12, "Ethernet", "Cabo", false, ["1.1.1.1"])];
        s.Apply("8.8.8.8", null);
        commands.Clear();
        Assert.Null(s.RestoreOriginal());
        Assert.Equal("netsh.exe interface ipv4 set dnsservers name=12 source=dhcp", commands[0]);
        Assert.False(s.HasBackup);
    }

    [Fact]
    public void RestoreOriginal_ManualDnsComesBackInOrder()
    {
        current = [new("{A}", 7, "Wi-Fi", "Wi-Fi", false, ["9.9.9.9", "149.112.112.112"])];
        var s = Switcher();
        s.Apply("1.1.1.1", null);
        commands.Clear();
        s.RestoreOriginal();
        Assert.Equal("netsh.exe interface ipv4 set dnsservers name=7 source=static address=9.9.9.9 register=primary validate=no", commands[0]);
        Assert.Equal("netsh.exe interface ipv4 add dnsservers name=7 address=149.112.112.112 index=2 validate=no", commands[1]);
    }

    [Fact]
    public void Automatic_IsTheResetButton()
    {
        var s = Switcher();
        s.Apply("1.1.1.1", null);
        commands.Clear();
        Assert.Null(s.Automatic());
        Assert.Equal("netsh.exe interface ipv4 set dnsservers name=12 source=dhcp", commands[0]);
        Assert.False(s.HasBackup);
    }

    [Theory]
    [InlineData("1.1.1", null)]
    [InlineData("1.1.1.1; calc", null)]
    [InlineData("1.1.1.1", "abc")]
    [InlineData("2606:4700::1111", null)]
    public void InvalidAddresses_AreRefused_WithoutRunningAnything(string primary, string? secondary)
    {
        Assert.NotNull(Switcher().Apply(primary, secondary));
        Assert.Empty(commands);
    }

    [Fact]
    public void WindowsRefuses_ReasonComesBack() => Assert.Contains("Acesso negado", Switcher(code: 1).Apply("1.1.1.1", null));
}
