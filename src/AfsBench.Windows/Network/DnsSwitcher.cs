using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using AfsBench.Core.Storage;
using Microsoft.Win32;

namespace AfsBench.Windows.Network;

/// <summary>Conexão ativa (com roteador) e o DNS que ela usa agora.</summary>
/// <param name="Automatic">true = DNS do provedor (DHCP); false = DNS escolhido à mão.</param>
public sealed record DnsAdapter(string Id, int Index, string Name, string Kind, bool Automatic, IReadOnlyList<string> Servers);

/// <summary>Como cada conexão estava antes da primeira troca (para "voltar ao que era").</summary>
public sealed record DnsBackup(string Id, int Index, string Name, bool Automatic, IReadOnlyList<string> Servers);

[JsonSerializable(typeof(List<DnsBackup>))]
internal sealed partial class DnsJsonContext : JsonSerializerContext;

/// <summary>
/// Troca o DNS das conexões ativas (IPv4), no estilo DNS Jumper, pelo netsh do Windows (pelo número da conexão, sem
/// depender do nome). Antes da primeira troca, anota como estava em dns-original.json; "voltar ao que era" usa essa
/// anotação, e "automático" devolve o DNS do provedor (DHCP). Limpa o cache de DNS depois de cada mudança.
/// </summary>
public sealed class DnsSwitcher
{
    private const string InterfacesKey = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\";
    private readonly string backupFile;
    private readonly Func<string, string, (int Code, string Output)> run;
    private readonly Func<IReadOnlyList<DnsAdapter>> adapters;

    public DnsSwitcher(AppPaths paths) : this(paths, RunTool, ActiveAdapters) { }

    /// <summary>Comandos e conexões trocáveis: os testes nunca rodam o netsh de verdade.</summary>
    public DnsSwitcher(AppPaths paths, Func<string, string, (int Code, string Output)> run, Func<IReadOnlyList<DnsAdapter>> adapters)
    {
        backupFile = Path.Combine(paths.Root, "dns-original.json");
        this.run = run;
        this.adapters = adapters;
    }

    public bool HasBackup => File.Exists(backupFile);

    public IReadOnlyList<DnsAdapter> Adapters() => adapters();

    /// <summary>Coloca o DNS escolhido em todas as conexões ativas; devolve null ou o motivo de não ter dado.</summary>
    public string? Apply(string primary, string? secondary)
    {
        if (Ipv4(primary) is not { } p || (secondary is not null && Ipv4(secondary) is null))
            return "endereço de DNS inválido (use os quatro números, como 1.1.1.1)";
        var list = adapters();
        if (list.Count == 0)
            return "nenhuma conexão ativa encontrada";
        // Anota o original só na primeira troca: trocar de novo não apaga como era antes de tudo.
        if (!HasBackup)
            SaveBackup([.. list.Select(a => new DnsBackup(a.Id, a.Index, a.Name, a.Automatic, a.Servers))]);
        foreach (var a in list)
        {
            if (Netsh($"interface ipv4 set dnsservers name={a.Index} source=static address={p} register=primary validate=no") is { } e1)
                return $"{a.Name}: {e1}";
            if (secondary is not null && Netsh($"interface ipv4 add dnsservers name={a.Index} address={secondary} index=2 validate=no") is { } e2)
                return $"{a.Name}: {e2}";
        }
        Flush();
        return null;
    }

    /// <summary>DNS do provedor (automático) em todas as conexões ativas. O "reset caso dê problema".</summary>
    public string? Automatic()
    {
        foreach (var a in adapters())
            if (Netsh($"interface ipv4 set dnsservers name={a.Index} source=dhcp") is { } e)
                return $"{a.Name}: {e}";
        TryDeleteBackup();
        Flush();
        return null;
    }

    /// <summary>Volta cada conexão exatamente como estava antes da primeira troca.</summary>
    public string? RestoreOriginal()
    {
        if (LoadBackup() is not { } saved)
            return "não há DNS anterior anotado (nada foi trocado pelo AfsBench)";
        foreach (var b in saved)
        {
            string? error;
            if (b.Automatic || b.Servers.Count == 0)
                error = Netsh($"interface ipv4 set dnsservers name={b.Index} source=dhcp");
            else
            {
                error = Netsh($"interface ipv4 set dnsservers name={b.Index} source=static address={b.Servers[0]} register=primary validate=no");
                for (var i = 1; error is null && i < b.Servers.Count; i++)
                    error = Netsh($"interface ipv4 add dnsservers name={b.Index} address={b.Servers[i]} index={i + 1} validate=no");
            }
            if (error is not null)
                return $"{b.Name}: {error}";
        }
        TryDeleteBackup();
        Flush();
        return null;
    }

    /// <summary>Só aceita IPv4 completo e já no formato final ("1.1.1" ou texto extra são recusados antes do netsh).</summary>
    public static IPAddress? Ipv4(string text) =>
        IPAddress.TryParse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && ip.ToString() == text.Trim() ? ip : null;

    private string? Netsh(string args)
    {
        var (code, output) = run("netsh.exe", args);
        return code == 0 ? null : (output.Trim() is { Length: > 0 } o ? o : $"o Windows recusou (código {code})");
    }

    private void Flush() => run("ipconfig.exe", "/flushdns");

    private void SaveBackup(List<DnsBackup> list)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(backupFile)!);
        File.WriteAllText(backupFile, JsonSerializer.Serialize(list, DnsJsonContext.Default.ListDnsBackup));
    }

    private List<DnsBackup>? LoadBackup()
    {
        try { return File.Exists(backupFile) ? JsonSerializer.Deserialize(File.ReadAllText(backupFile), DnsJsonContext.Default.ListDnsBackup) : null; }
        catch (JsonException) { return null; }
    }

    private void TryDeleteBackup()
    {
        try { File.Delete(backupFile); }
        catch (IOException) { }
    }

    /// <summary>Programas do Windows pelo caminho completo (nunca pelo PATH).</summary>
    private static (int, string) RunTool(string exe, string args)
    {
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        using var p = Process.Start(psi)!;
        var output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        if (!p.WaitForExit(15_000))
        {
            p.Kill();
            return (-1, "o Windows demorou demais para responder");
        }
        return (p.ExitCode, output);
    }

    /// <summary>Conexões ligadas com roteador (as que levam à internet), com o DNS de agora.</summary>
    public static IReadOnlyList<DnsAdapter> ActiveAdapters()
    {
        var list = new List<DnsAdapter>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            try
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                    continue;
                var props = nic.GetIPProperties();
                if (!props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
                    continue;
                var index = props.GetIPv4Properties().Index;
                using var key = Registry.LocalMachine.OpenSubKey(InterfacesKey + nic.Id);
                var manual = key?.GetValue("NameServer") as string;
                var servers = props.DnsAddresses.Where(d => d.AddressFamily == AddressFamily.InterNetwork).Select(d => d.ToString()).ToList();
                var kind = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Cabo";
                list.Add(new DnsAdapter(nic.Id, index, nic.Name, kind, string.IsNullOrWhiteSpace(manual), servers));
            }
            catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException) { }
        }
        return list;
    }
}
