using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using AfsBench.Core.Network;
using AfsBench.Windows.Network;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed record MetricRow(string Label, string Value);

public sealed record HopRow(string Number, string Address, string Time);

/// <summary>Um DNS da lista, com o resultado do teste quando já rodou.</summary>
public sealed partial class DnsRow(DnsProvider provider) : ObservableObject
{
    public DnsProvider Provider { get; } = provider;
    public string Name => Provider.Name;
    public string Addresses => $"{Provider.Primary} e {Provider.Secondary}";
    public string Kind => Provider.Kind + (Provider.HasIpv6 ? " · IPv6" : "");
    public string Addresses6 => Provider.HasIpv6 ? $"IPv6: {Provider.Primary6} e {Provider.Secondary6}" : "Sem IPv6";
    public string Description => Provider.Description;
    [ObservableProperty] public partial string Result { get; set; } = "não testado";
    [ObservableProperty] public partial bool IsBest { get; set; }
    /// <summary>"Rapido" (verde), "Medio" (laranja), "Lento" (vermelho) ou null antes do teste.</summary>
    [ObservableProperty] public partial string? Speed { get; set; }
    public double? Ms { get; set; }

    /// <summary>Até 30 ms é rápido, até 80 ms é médio; mais que isso, ou sem resposta, é lento.</summary>
    public static string SpeedOf(double? ms) => ms switch
    {
        <= 30 => "Rapido",
        <= 80 => "Medio",
        _ => "Lento",
    };
}

/// <summary>
/// Aba Rede: teste da conexão (ping, jitter, perda, velocidade, bufferbloat), rota até a internet e troca de DNS no
/// estilo DNS Jumper, com "voltar ao que era" e "automático" caso algo dê errado.
/// </summary>
public sealed partial class NetworkViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly Func<Action<string, double>, CancellationToken, Task<NetworkResult>> runTest;
    private readonly Func<DnsProvider, CancellationToken, Task<DnsTestResult>> testDns;
    private readonly Func<CancellationToken, Task<IReadOnlyList<RouteHop>>> route;
    private readonly DnsSwitcher dns;
    private readonly Action<Action> post;
    private CancellationTokenSource? cts;

    public NetworkViewModel(Func<Action<string, double>, CancellationToken, Task<NetworkResult>> runTest,
        Func<DnsProvider, CancellationToken, Task<DnsTestResult>> testDns, Func<CancellationToken, Task<IReadOnlyList<RouteHop>>> route,
        DnsSwitcher dns, Action<Action> post)
    {
        this.runTest = runTest;
        this.testDns = testDns;
        this.route = route;
        this.dns = dns;
        this.post = post;
        DnsList = [.. DnsProviders.All.Select(p => new DnsRow(p))];
        RefreshAdapters();
    }

    public ObservableCollection<MetricRow> Metrics { get; } = [];
    public ObservableCollection<HopRow> Hops { get; } = [];
    public ObservableCollection<DnsRow> DnsList { get; }
    public ObservableCollection<string> Adapters { get; } = [];

    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial string? Progress { get; private set; }
    [ObservableProperty] public partial double ProgressFraction { get; private set; }
    [ObservableProperty] public partial string? Verdict { get; private set; }
    [ObservableProperty] public partial string? VerdictKind { get; private set; }
    [ObservableProperty] public partial string? Reasons { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }
    [ObservableProperty] public partial string CustomPrimary { get; set; } = "";
    [ObservableProperty] public partial string CustomSecondary { get; set; } = "";
    [ObservableProperty] public partial bool CanRestore { get; private set; }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        if (!Begin())
            return;
        try
        {
            var r = await runTest((text, f) => post(() => { Progress = text; ProgressFraction = f; }), cts!.Token);
            Verdict = r.Label;
            VerdictKind = r.Verdict.ToString();
            Reasons = r.Reasons;
            Metrics.Clear();
            foreach (var m in r.Metrics)
                Metrics.Add(new MetricRow(m.Key, m.Value));
        }
        catch (OperationCanceledException) { Message = "Teste parado."; }
        finally { End(); }
    }

    [RelayCommand]
    private async Task TraceAsync()
    {
        if (!Begin())
            return;
        Progress = "Seguindo a rota até a internet (até 20 saltos)...";
        try
        {
            var hops = await route(cts!.Token);
            Hops.Clear();
            foreach (var h in hops)
                Hops.Add(new HopRow($"{h.Number}", h.Address ?? "não responde (normal em alguns roteadores)",
                    h.Ms is { } ms ? ms.ToString("0", PtBr) + " ms" : "-"));
        }
        catch (OperationCanceledException) { Message = "Rota parada."; }
        finally { End(); }
    }

    [RelayCommand]
    private async Task TestAllDnsAsync()
    {
        if (!Begin())
            return;
        try
        {
            var all = DnsList.ToList();
            foreach (var d in all)
            {
                d.Ms = null;
                d.Speed = null;
                d.IsBest = false;
                d.Result = "na fila";
            }
            for (var i = 0; i < all.Count; i++)
            {
                var row = all[i];
                Progress = $"Testando {row.Name} ({i + 1} de {all.Count})...";
                ProgressFraction = (double)i / all.Count;
                row.Result = "testando...";
                var r = await testDns(row.Provider, cts!.Token);
                row.Ms = r.Works ? r.AverageMs : null;
                row.Speed = DnsRow.SpeedOf(row.Ms);
                row.Result = r.Works
                    ? $"{r.AverageMs!.Value.ToString("0", PtBr)} ms" + (r.Failed > 0 ? $" ({r.Failed} sem resposta)" : "")
                    : "não respondeu (bloqueado na sua rede?)";
                SortByTime();
            }
            var best = DnsList.Where(d => d.Ms is not null).MinBy(d => d.Ms);
            foreach (var d in DnsList)
                d.IsBest = d == best;
            Message = best is null ? "Nenhum DNS respondeu. Confira a conexão." : $"O mais rápido na sua conexão foi o {best.Name} ({best.Result}).";
        }
        catch (OperationCanceledException) { Message = "Teste de DNS parado."; }
        finally { End(); }
    }

    /// <summary>Os testados primeiro, do mais rápido ao mais lento; os que falharam e os da fila no fim (na ordem de fama).</summary>
    private void SortByTime()
    {
        var fame = DnsProviders.All.Select((p, i) => (p, i)).ToDictionary(x => x.p.Name, x => x.i);
        var sorted = DnsList.OrderBy(d => d.Ms is null ? 1 : 0).ThenBy(d => d.Ms ?? 0)
            .ThenBy(d => d.Speed is null ? 1 : 0).ThenBy(d => fame[d.Name]).ToList();
        for (var i = 0; i < sorted.Count; i++)
        {
            var at = DnsList.IndexOf(sorted[i]);
            if (at != i)
                DnsList.Move(at, i);
        }
    }

    [RelayCommand]
    private void Apply(DnsRow row) => Change(() => dns.Apply(row.Provider.Primary, row.Provider.Secondary, row.Provider.Primary6, row.Provider.Secondary6),
        $"DNS trocado para {row.Name}" + (row.Provider.HasIpv6 ? " (IPv4 e IPv6)." : " (só IPv4; o IPv6 continua o do provedor)."));

    [RelayCommand]
    private void ApplyCustom() =>
        Change(() => dns.Apply(CustomPrimary.Trim(), string.IsNullOrWhiteSpace(CustomSecondary) ? null : CustomSecondary.Trim(),
            string.IsNullOrWhiteSpace(CustomPrimary6) ? null : CustomPrimary6.Trim(), string.IsNullOrWhiteSpace(CustomSecondary6) ? null : CustomSecondary6.Trim()),
            "DNS personalizado aplicado.");

    [ObservableProperty] public partial string CustomPrimary6 { get; set; } = "";
    [ObservableProperty] public partial string CustomSecondary6 { get; set; } = "";

    [RelayCommand]
    private void RestoreOriginal() => Change(dns.RestoreOriginal, "DNS voltou a ser o de antes da troca.");

    [RelayCommand]
    private void Automatic() => Change(dns.Automatic, "DNS voltou para o automático (o do seu provedor de internet).");

    [RelayCommand]
    private void Stop() => cts?.Cancel();

    private void Change(Func<string?> action, string done)
    {
        if (IsBusy)
            return;
        try
        {
            Message = action() is { } error ? "Não deu: " + error + "." : done + " Se algum site ou jogo parar de abrir, use VOLTAR AO QUE ERA.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Message = "Não deu: " + ex.Message;
        }
        RefreshAdapters();
    }

    private void RefreshAdapters()
    {
        Adapters.Clear();
        try
        {
            foreach (var a in dns.Adapters())
                Adapters.Add($"{a.Name} ({a.Kind}): " + (a.Automatic ? "automático, do provedor" : "escolhido à mão") +
                             (a.Servers.Count > 0 ? $" · {string.Join(", ", a.Servers)}" : "") +
                             (!a.HasIpv6 ? " · sem IPv6" : a.Servers6 is { Count: > 0 } s6 ? $" · IPv6: {string.Join(", ", s6)}" : ""));
        }
        catch (Exception ex) when (ex is System.Net.NetworkInformation.NetworkInformationException or IOException) { }
        if (Adapters.Count == 0)
            Adapters.Add("Nenhuma conexão com internet encontrada agora.");
        CanRestore = dns.HasBackup;
    }

    private bool Begin()
    {
        if (IsBusy)
            return false;
        IsBusy = true;
        Message = null;
        Progress = null;
        ProgressFraction = 0;
        cts = new CancellationTokenSource();
        return true;
    }

    private void End()
    {
        IsBusy = false;
        Progress = null;
        cts?.Dispose();
        cts = null;
    }

    /// <summary>Endereço da rota: 1.1.1.1 (Cloudflare), um dos mais próximos no Brasil.</summary>
    public static readonly IPAddress RouteTarget = IPAddress.Parse("1.1.1.1");
}
