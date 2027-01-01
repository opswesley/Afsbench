using AfsBench.Windows.Processes;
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
/// <param name="Index6">Número da conexão no IPv6; 0 = sem IPv6 ligado nela.</param>
public sealed record DnsAdapter(string Id, int Index, string Name, string Kind, bool Automatic, IReadOnlyList<string> Servers,
    int Index6 = 0, bool Automatic6 = true, IReadOnlyList<string>? Servers6 = null)
{
    public bool HasIpv6 => Index6 > 0;
}

/// <summary>Como cada conexão estava antes da primeira troca (para "voltar ao que era").</summary>
public sealed record DnsBackup(string Id, int Index, string Name, bool Automatic, IReadOnlyList<string> Servers,
    int Index6 = 0, bool Automatic6 = true, IReadOnlyList<string>? Servers6 = null);

[JsonSerializable(typeof(List<DnsBackup>))]
internal sealed partial class DnsJsonContext : JsonSerializerContext;

/// <summary>
/// Troca o DNS das conexões ativas (IPv4 e, quando o DNS tem, IPv6), no estilo DNS Jumper, pelo netsh do Windows (pelo número da conexão, sem
/// depender do nome). Antes de trocar cada conexão pela primeira vez, anota como estava em dns-original.json; "voltar ao que era" usa essa
/// anotação, e "automático" devolve o DNS do provedor (DHCP). Limpa o cache de DNS depois de cada mudança.
/// </summary>
public sealed class DnsSwitcher
{
    private const string InterfacesKey = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\";
    private const string Interfaces6Key = @"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces\";
    private readonly string backupFile;
    private readonly Func<string, string, (int Code, string Output)> run;
    private readonly Func<IReadOnlyList<DnsAdapter>> adapters;

    private readonly Func<string, (int Index, int Index6)?> findById;

    public DnsSwitcher(AppPaths paths) : this(paths, RunTool, ActiveAdapters, FindById) { }

    /// <summary>Comandos e conexões trocáveis: os testes nunca rodam o netsh de verdade.</summary>
    /// <param name="findById">Número atual de uma conexão que não está entre as ativas (cabo solto, desligada); null = não existe.</param>
    public DnsSwitcher(AppPaths paths, Func<string, string, (int Code, string Output)> run, Func<IReadOnlyList<DnsAdapter>> adapters,
        Func<string, (int Index, int Index6)?>? findById = null)
    {
        this.findById = findById ?? (_ => null);
        backupFile = Path.Combine(paths.Root, "dns-original.json");
        this.run = run;
        this.adapters = adapters;
    }

    public bool HasBackup => File.Exists(backupFile);

    public IReadOnlyList<DnsAdapter> Adapters() => adapters();

    /// <summary>
    /// Coloca o DNS escolhido em todas as conexões ativas; devolve null ou o motivo de não ter dado. Com endereços IPv6,
    /// troca também o IPv6 das conexões que usam IPv6 (senão o Windows pode continuar perguntando ao DNS do provedor por ele).
    /// Se der erro no meio, as conexões já trocadas voltam como estavam: nunca fica metade com um DNS e metade com outro.
    /// </summary>
    public string? Apply(string primary, string? secondary, string? primary6 = null, string? secondary6 = null)
    {
        if (Ipv4(primary) is not { } p || (secondary is not null && Ipv4(secondary) is null))
            return "endereço de DNS inválido (use os quatro números, como 1.1.1.1)";
        if ((primary6 is not null && Ipv6(primary6) is null) || (secondary6 is not null && Ipv6(secondary6) is null))
            return "endereço IPv6 de DNS inválido";
        var list = adapters();
        if (list.Count == 0)
            return "nenhuma conexão ativa encontrada";
        var before = list.Select(a => new DnsBackup(a.Id, a.Index, a.Name, a.Automatic, a.Servers, a.Index6, a.Automatic6, a.Servers6)).ToList();
        // Anota cada conexão só na primeira troca dela: trocar de novo não apaga como era antes de tudo, e a conexão que
        // apareceu depois (o cabo ligado mais tarde) também fica anotada. Anotação ilegível não é regravada.
        var noted = LoadBackup();
        if (noted is not null || !HasBackup)
        {
            var added = before.Where(b => noted?.Any(s => SameId(s.Id, b.Id)) != true).ToList();
            if (added.Count > 0)
                SaveBackup([.. noted ?? [], .. added]);
        }
        for (var n = 0; n < list.Count; n++)
        {
            if (ApplyOne(list[n], p.ToString(), secondary, primary6, secondary6) is not { } error)
                continue;
            // Volta as que já tinham mudado (e a que falhou no meio) para como estavam agora há pouco.
            var undone = before.Take(n + 1).Select(Restore).ToList().All(e => e is null);
            Flush();
            return $"{error}{(undone ? " (as conexões voltaram como estavam)" : " (não deu para voltar todas; use \"Voltar ao original\")")}";
        }
        Flush();
        return null;
    }

    private string? ApplyOne(DnsAdapter a, string p, string? secondary, string? primary6, string? secondary6)
    {
        if (Netsh($"interface ipv4 set dnsservers name={a.Index} source=static address={p} register=primary validate=no") is { } e1)
            return $"{a.Name}: {e1}";
        if (secondary is not null && Netsh($"interface ipv4 add dnsservers name={a.Index} address={secondary} index=2 validate=no") is { } e2)
            return $"{a.Name}: {e2}";
        if (!a.HasIpv6 || primary6 is null)
            return null;
        if (Netsh($"interface ipv6 set dnsservers name={a.Index6} source=static address={primary6} register=primary validate=no") is { } e3)
            return $"{a.Name} (IPv6): {e3}";
        if (secondary6 is not null && Netsh($"interface ipv6 add dnsservers name={a.Index6} address={secondary6} index=2 validate=no") is { } e4)
            return $"{a.Name} (IPv6): {e4}";
        return null;
    }

    /// <summary>DNS do provedor (automático) em todas as conexões ativas. O "reset caso dê problema". Uma placa com erro não impede as outras.</summary>
    public string? Automatic()
    {
        var errors = new List<string>();
        var list = adapters();
        foreach (var a in list)
        {
            if (Netsh($"interface ipv4 set dnsservers name={a.Index} source=dhcp") is { } e)
                errors.Add($"{a.Name}: {e}");
            if (a.HasIpv6 && Netsh($"interface ipv6 set dnsservers name={a.Index6} source=dhcp") is { } e6)
                errors.Add($"{a.Name} (IPv6): {e6}");
        }
        if (errors.Count == 0)
            ForgetReset(list);
        Flush();
        return errors.Count == 0 ? null : string.Join("; ", errors);
    }

    // Só sai da anotação o que voltou ao automático agora (ou não existe mais): a conexão desligada continua com o DNS
    // trocado e ainda precisa poder voltar.
    private void ForgetReset(IReadOnlyList<DnsAdapter> reset)
    {
        var left = LoadBackup()?.Where(b => !reset.Any(a => SameId(a.Id, b.Id)) && findById(b.Id) is not null).ToList();
        if (left is { Count: > 0 })
            SaveBackup(left);
        else
            TryDeleteBackup();
    }

    /// <summary>
    /// Volta cada conexão exatamente como estava antes da primeira troca. Uma placa com erro não impede as outras; a
    /// anotação só é apagada quando todas voltaram (senão dá para tentar de novo).
    /// </summary>
    public string? RestoreOriginal()
    {
        if (LoadBackup() is not { } saved)
            return "não há DNS anterior anotado (nada foi trocado pelo AfsBench)";
        // O número da conexão muda (driver reinstalado, adaptador USB trocado de porta): vale o de agora, achado pelo Id.
        var active = adapters();
        var errors = new List<string>();
        foreach (var b in saved)
        {
            var now = active.FirstOrDefault(a => SameId(a.Id, b.Id)) is { } a ? (a.Index, a.Index6) : findById(b.Id);
            if (now is not { } n)
                errors.Add($"{b.Name}: conexão não encontrada (ligue o adaptador e tente de novo, ou use \"Automático\")");
            else if (Restore(b with { Index = n.Index, Index6 = b.Index6 > 0 ? n.Index6 : 0 }) is { } e)
                errors.Add($"{b.Name}: {e}");
        }
        if (errors.Count == 0)
            TryDeleteBackup();
        Flush();
        return errors.Count == 0 ? null : string.Join("; ", errors);
    }

    /// <summary>Deixa uma conexão como na anotação; null ou o erro.</summary>
    private string? Restore(DnsBackup b)
    {
        // O arquivo de backup é editável: só endereços IP válidos chegam ao netsh.
        var s4 = b.Servers.Where(s => Ipv4(s) is not null).ToList();
        string? error;
        if (b.Automatic || s4.Count == 0)
            error = Netsh($"interface ipv4 set dnsservers name={b.Index} source=dhcp");
        else
        {
            error = Netsh($"interface ipv4 set dnsservers name={b.Index} source=static address={s4[0]} register=primary validate=no");
            for (var i = 1; error is null && i < s4.Count; i++)
                error = Netsh($"interface ipv4 add dnsservers name={b.Index} address={s4[i]} index={i + 1} validate=no");
        }
        if (b.Index6 > 0)
        {
            string? error6;
            var s6 = (b.Servers6 ?? []).Where(s => Ipv6(s) is not null).ToList();
            if (b.Automatic6 || s6.Count == 0)
                error6 = Netsh($"interface ipv6 set dnsservers name={b.Index6} source=dhcp");
            else
            {
                error6 = Netsh($"interface ipv6 set dnsservers name={b.Index6} source=static address={s6[0]} register=primary validate=no");
                for (var i = 1; error6 is null && i < s6.Count; i++)
                    error6 = Netsh($"interface ipv6 add dnsservers name={b.Index6} address={s6[i]} index={i + 1} validate=no");
            }
            error ??= error6 is null ? null : $"(IPv6) {error6}";
        }
        return error;
    }

    private static bool SameId(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    // Procura em todas as conexões do Windows, inclusive as desligadas.
    private static (int, int)? FindById(string id)
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (!SameId(nic.Id, id))
                    continue;
                var props = nic.GetIPProperties();
                return (props.GetIPv4Properties().Index,
                    nic.Supports(NetworkInterfaceComponent.IPv6) ? props.GetIPv6Properties().Index : 0);
            }
        }
        catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException) { }
        return null;
    }

    /// <summary>Só aceita IPv4 completo e já no formato final ("1.1.1" ou texto extra são recusados antes do netsh).</summary>
    public static IPAddress? Ipv4(string text) =>
        IPAddress.TryParse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && ip.ToString() == text.Trim() ? ip : null;

    /// <summary>Só aceita IPv6 sem zona ("%12") e sem texto extra.</summary>
    public static IPAddress? Ipv6(string text) =>
        !text.Contains('%') && text == text.Trim() && IPAddress.TryParse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6 ? ip : null;

    private string? Netsh(string args)
    {
        var (code, output) = run("netsh.exe", args);
        return code == 0 ? null : (output.Trim() is { Length: > 0 } o ? o : $"o Windows recusou (código {code})");
    }

    private void Flush() => run("ipconfig.exe", "/flushdns");

    // Gravação segura (arquivo à parte, no disco, depois troca): se faltar energia, a anotação do DNS original não se perde.
    private void SaveBackup(List<DnsBackup> list) => JsonFileStore.Save(backupFile, list, DnsJsonContext.Default.ListDnsBackup);

    private List<DnsBackup>? LoadBackup()
    {
        try { return File.Exists(backupFile) ? JsonSerializer.Deserialize(File.ReadAllText(backupFile), DnsJsonContext.Default.ListDnsBackup) : null; }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }

    private void TryDeleteBackup()
    {
        try { File.Delete(backupFile); }
        catch (IOException) { }
    }

    /// <summary>Programas do Windows pelo caminho completo (nunca pelo PATH).</summary>
    private static (int, string) RunTool(string exe, string args)
    {
        // Saída lida enquanto espera: um netsh travado prendia a tela para sempre (o limite nunca contava).
        var r = ExternalTool.Run(exe, args, TimeSpan.FromSeconds(15));
        return r.TimedOut ? (-1, "o Windows demorou demais para responder") : (r.ExitCode, r.Output);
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
                // IPv6: só conta os DNS globais (os fec0:: e fe80:: são do próprio roteador ou antigos do Windows).
                var index6 = nic.Supports(NetworkInterfaceComponent.IPv6) ? props.GetIPv6Properties().Index : 0;
                using var key6 = Registry.LocalMachine.OpenSubKey(Interfaces6Key + nic.Id);
                var manual6 = key6?.GetValue("NameServer") as string;
                var servers6 = props.DnsAddresses.Where(d => d.AddressFamily == AddressFamily.InterNetworkV6 && !d.IsIPv6LinkLocal && !d.IsIPv6SiteLocal)
                    .Select(d => d.ToString()).ToList();
                list.Add(new DnsAdapter(nic.Id, index, nic.Name, kind, string.IsNullOrWhiteSpace(manual), servers,
                    index6, string.IsNullOrWhiteSpace(manual6), servers6));
            }
            catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException) { }
        }
        return list;
    }
}
