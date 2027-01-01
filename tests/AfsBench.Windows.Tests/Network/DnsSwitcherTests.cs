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
    public void RestoreOriginal_AlsoRemembersAConnectionThatAppearedAfterTheFirstChange()
    {
        var s = Switcher();
        s.Apply("1.1.1.1", null);
        // O cabo foi ligado depois: a segunda troca também muda essa conexão.
        current = [new("{A}", 12, "Ethernet", "Cabo", false, ["1.1.1.1"]), new("{B}", 7, "Wi-Fi", "Wi-Fi", false, ["9.9.9.9"])];
        s.Apply("8.8.8.8", null);
        commands.Clear();
        Assert.Null(s.RestoreOriginal());
        Assert.Contains("netsh.exe interface ipv4 set dnsservers name=12 source=dhcp", commands);
        Assert.Contains("netsh.exe interface ipv4 set dnsservers name=7 source=static address=9.9.9.9 register=primary validate=no", commands);
    }

    [Fact]
    public void RestoreOriginal_UsesTheCurrentNumberOfTheConnection()
    {
        var s = Switcher();
        s.Apply("1.1.1.1", null);
        current = [new("{A}", 30, "Ethernet", "Cabo", false, ["1.1.1.1"])];
        commands.Clear();
        Assert.Null(s.RestoreOriginal());
        Assert.Equal("netsh.exe interface ipv4 set dnsservers name=30 source=dhcp", commands[0]);
    }

    [Fact]
    public void RestoreOriginal_MissingConnection_WritesNothingAndKeepsTheNote()
    {
        var s = Switcher();
        s.Apply("1.1.1.1", null);
        // Outra conexão ficou com o número 12.
        current = [new("{Z}", 12, "USB", "Cabo", true, [])];
        commands.Clear();
        Assert.Contains("não encontrada", s.RestoreOriginal());
        Assert.DoesNotContain(commands, c => c.StartsWith("netsh"));
        Assert.True(s.HasBackup);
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

    [Fact]
    public void Automatic_KeepsTheNoteOfADisconnectedConnection()
    {
        current = [new("{A}", 12, "Ethernet", "Cabo", true, []), new("{B}", 7, "Wi-Fi", "Wi-Fi", false, ["9.9.9.9"])];
        var s = new DnsSwitcher(paths, (exe, args) => { commands.Add($"{exe} {args}"); return (0, ""); }, () => current,
            id => id == "{B}" ? (7, 0) : null);
        s.Apply("1.1.1.1", null);
        // O Wi-Fi foi desligado antes do "Automático": ele não foi mexido agora.
        current = [current[0]];
        Assert.Null(s.Automatic());
        Assert.True(s.HasBackup);
        commands.Clear();
        Assert.Null(s.RestoreOriginal());
        Assert.Equal("netsh.exe interface ipv4 set dnsservers name=7 source=static address=9.9.9.9 register=primary validate=no", commands[0]);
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

public sealed class DnsSwitcherIpv6Tests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-dns6", Guid.NewGuid().ToString("N")));
    private readonly List<string> commands = [];

    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    private DnsSwitcher Switcher(IReadOnlyList<DnsAdapter> list) => new(paths, (exe, args) => { commands.Add($"{exe} {args}"); return (0, ""); }, () => list);

    [Fact]
    public void Apply_WithIpv6_SetsIpv6Too_AndRestoreGoesBackToAutomatic()
    {
        var s = Switcher([new("{A}", 12, "Ethernet", "Cabo", true, ["192.168.0.1"], 13, true, [])]);
        Assert.Null(s.Apply("1.1.1.1", "1.0.0.1", "2606:4700:4700::1111", "2606:4700:4700::1001"));
        Assert.Contains("netsh.exe interface ipv6 set dnsservers name=13 source=static address=2606:4700:4700::1111 register=primary validate=no", commands);
        Assert.Contains("netsh.exe interface ipv6 add dnsservers name=13 address=2606:4700:4700::1001 index=2 validate=no", commands);
        commands.Clear();
        Assert.Null(s.RestoreOriginal());
        Assert.Contains("netsh.exe interface ipv6 set dnsservers name=13 source=dhcp", commands);
    }

    [Fact]
    public void NoIpv6OnAdapter_OrBadAddress_IsHandled()
    {
        var s = Switcher([new("{A}", 12, "Ethernet", "Cabo", true, [])]);
        Assert.Null(s.Apply("1.1.1.1", null, "2606:4700:4700::1111", null));
        Assert.DoesNotContain(commands, c => c.Contains("ipv6"));
        Assert.NotNull(s.Apply("1.1.1.1", null, "1.1.1.1", null));
        Assert.Null(DnsSwitcher.Ipv6("fe80::1%12"));
        Assert.Null(DnsSwitcher.Ipv6(" 2606::1"));
    }
}

/// <summary>Erro no meio da troca ou da volta: nada fica pela metade. Os comandos só são anotados.</summary>
public sealed class DnsSwitcherRollbackTests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-dns", Guid.NewGuid().ToString("N")));
    private readonly List<string> commands = [];
    private IReadOnlyList<DnsAdapter> current = [];

    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    private DnsSwitcher Switcher() => new(paths, (exe, args) => { commands.Add($"{exe} {args}"); return (0, ""); }, () => current);

    // Erro na segunda placa: a primeira, que já tinha trocado, volta como estava (nada fica pela metade).
    [Fact]
    public void Apply_FailingMidway_PutsBackTheOnesAlreadyChanged()
    {
        current = [new("{A}", 12, "Ethernet", "Cabo", true, ["192.168.0.1"]), new("{B}", 7, "Wi-Fi", "Wi-Fi", false, ["9.9.9.9"])];
        var s = new DnsSwitcher(paths, (exe, args) =>
        {
            commands.Add($"{exe} {args}");
            return (exe == "netsh.exe" && args.Contains("name=7 source=static address=1.1.1.1") ? 1 : 0, "Acesso negado.");
        }, () => current);
        var error = s.Apply("1.1.1.1", null);
        Assert.StartsWith("Wi-Fi: Acesso negado.", error);
        Assert.Contains("voltaram como estavam", error);
        Assert.Contains("netsh.exe interface ipv4 set dnsservers name=12 source=dhcp", commands);
        Assert.Contains("netsh.exe interface ipv4 set dnsservers name=7 source=static address=9.9.9.9 register=primary validate=no", commands);
    }

    // Uma placa com erro não impede as outras de voltar; a anotação fica para tentar de novo.
    [Fact]
    public void RestoreOriginal_KeepsGoingPastAFailingAdapter()
    {
        current = [new("{A}", 12, "Ethernet", "Cabo", true, ["192.168.0.1"]), new("{B}", 7, "Wi-Fi", "Wi-Fi", true, ["192.168.0.1"])];
        Switcher().Apply("1.1.1.1", null);
        commands.Clear();
        var s = new DnsSwitcher(paths, (exe, args) =>
        {
            commands.Add($"{exe} {args}");
            return (exe == "netsh.exe" && args.Contains("name=12") ? 1 : 0, "Acesso negado.");
        }, () => current);
        Assert.StartsWith("Ethernet:", s.RestoreOriginal());
        Assert.Contains("netsh.exe interface ipv4 set dnsservers name=7 source=dhcp", commands);
        Assert.True(s.HasBackup);
    }

    [Fact]
    public void Backup_IsWrittenWithoutLeftovers()
    {
        current = [new("{A}", 12, "Ethernet", "Cabo", true, ["192.168.0.1"])];
        Switcher().Apply("1.1.1.1", null);
        Assert.True(Switcher().HasBackup);
        Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
    }
}
