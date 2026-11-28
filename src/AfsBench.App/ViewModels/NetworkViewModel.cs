using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using AfsBench.Core.Network;
using AfsBench.Windows.Network;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed record MetricRow(string Label, string Value);

/// <summary>Um salto da rota: nome, endereço pequeno embaixo, tempo, tamanho da barra (0 a 1) e se é o salto do pulo.</summary>
public sealed record HopRow(string Number, string Name, string? Sub, string Time, double Fraction, bool IsJump);

/// <summary>Um quadro do teste da conexão: valor nulo mostra "sem leitura".</summary>
public sealed record TileRow(string? Value, string Unit, string? Sub)
{
    public static TileRow Empty { get; } = new(null, "", null);
}

/// <summary>Um DNS da lista, com o resultado do teste quando já rodou.</summary>
public sealed partial class DnsRow(DnsProvider provider) : ObservableObject
{
    public DnsProvider Provider { get; } = provider;
    public string Name => Provider.Name;
    public string Addresses => $"{Provider.Primary} e {Provider.Secondary}";
    public string Kind => Provider.Kind + (Provider.HasIpv6 ? " · IPv6" : "");
    public string Addresses6 => Provider.HasIpv6 ? $"IPv6: {Provider.Primary6} e {Provider.Secondary6}" : "Sem IPv6";
    public string Description => Provider.Description;
    /// <summary>Texto ao passar o mouse: o tipo, a descrição e os endereços IPv6.</summary>
    public string Tip => $"{Provider.Kind}. {Provider.Description} {Addresses6}";
    public string ApplyText => IsCurrent ? "Em uso" : "Aplicar";
    [ObservableProperty] public partial string Result { get; set; } = "não testado";
    [ObservableProperty] public partial bool IsBest { get; set; }
    /// <summary>É o DNS que alguma conexão está usando agora (escolhido à mão).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ApplyText))]
    public partial bool IsCurrent { get; set; }
    /// <summary>Tamanho da barra do tempo, de 0 a 1 (0 antes do teste ou sem resposta).</summary>
    [ObservableProperty] public partial double Bar { get; set; }
    /// <summary>"Rapido" (verde), "Medio" (laranja), "Lento" (vermelho) ou null antes do teste.</summary>
    [ObservableProperty] public partial string? Speed { get; set; }
    public double? Ms { get; set; }

    /// <summary>A barra enche até este tempo (o do modelo é 45 ms).</summary>
    public const double BarScaleMs = 45;
    public static double BarOf(double? ms) => ms is { } v ? Math.Clamp(v / BarScaleMs, 0.03, 1) : 0;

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

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand), nameof(ApplyCustomCommand), nameof(RestoreOriginalCommand), nameof(AutomaticCommand))]
    public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial string? Progress { get; private set; }
    [ObservableProperty] public partial double ProgressFraction { get; private set; }
    // O veredito para live (regras em NetworkVerdict) e os seis quadros. Antes do primeiro teste os quadros ficam "sem leitura".
    [ObservableProperty] public partial bool HasResult { get; private set; }
    [ObservableProperty] public partial bool ShowOk { get; private set; }
    [ObservableProperty] public partial bool ShowWarn { get; private set; }
    [ObservableProperty] public partial string? VerdictTitle { get; private set; }
    [ObservableProperty] public partial string VerdictHeadline { get; private set; } = "Veja se a conexão aguenta jogo e live juntos";
    [ObservableProperty] public partial string? VerdictNote { get; private set; } =
        "O teste leva uns 25 segundos e usa o servidor público da Cloudflare: ping, oscilação, perda, download, upload e o ping com a internet cheia.";
    [ObservableProperty] public partial string TestButtonText { get; private set; } = "Testar a conexão";
    [ObservableProperty] public partial bool ShowDetails { get; set; }
    [ObservableProperty] public partial TileRow PingTile { get; private set; } = TileRow.Empty;
    [ObservableProperty] public partial TileRow JitterTile { get; private set; } = TileRow.Empty;
    [ObservableProperty] public partial TileRow LossTile { get; private set; } = TileRow.Empty;
    [ObservableProperty] public partial TileRow DownloadTile { get; private set; } = TileRow.Empty;
    [ObservableProperty] public partial TileRow UploadTile { get; private set; } = TileRow.Empty;
    [ObservableProperty] public partial TileRow LoadedTile { get; private set; } = TileRow.Empty;
    [ObservableProperty] public partial bool HasHops { get; private set; }
    [ObservableProperty] public partial string? RouteNote { get; private set; }

    [ObservableProperty] public partial string? Message { get; private set; }
    [ObservableProperty] public partial string CustomPrimary { get; set; } = "";
    [ObservableProperty] public partial string CustomSecondary { get; set; } = "";
    [ObservableProperty] public partial bool CanRestore { get; private set; }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        if (!Begin())
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var r = await runTest((text, f) => post(() => { Progress = text; ProgressFraction = f; }), cts!.Token);
                Metrics.Clear();
                foreach (var m in r.Metrics)
                    Metrics.Add(new MetricRow(m.Key, m.Value));
                ShowResult(r);
            }
            catch (OperationCanceledException) { Message = "Teste parado."; }
            catch (Exception ex) when (NetErrors.Is(ex)) { Message = NetErrors.Offline; }
            finally { End(); }
        }, m => Message = m, "fazer o teste de conexão");
    }

    /// <summary>Põe o veredito para live e os seis quadros na tela.</summary>
    private void ShowResult(NetworkResult r)
    {
        HasResult = true;
        TestButtonText = "Testar de novo";
        if (r.Connection is not { } c)
        {
            // Sem conexão ativa: não há números para os quadros, só a explicação do teste.
            ShowOk = false;
            ShowWarn = true;
            VerdictTitle = r.Meta;
            VerdictHeadline = r.Reasons;
            VerdictNote = null;
            PingTile = JitterTile = LossTile = DownloadTile = UploadTile = LoadedTile = TileRow.Empty;
            return;
        }
        var parts = NetworkVerdict.Parts(c);
        ShowOk = parts.Ok;
        ShowWarn = !parts.Ok;
        VerdictTitle = parts.Title;
        VerdictHeadline = parts.Headline;
        VerdictNote = parts.Note;
        PingTile = c.PingMs is { } ping
            ? new TileRow(ping.ToString("0", PtBr), "ms", ping <= NetworkVerdict.MaxPingMs ? "ótimo para jogar" : ping <= 80 ? "dá para jogar, mas pesa" : "alto para jogar")
            : TileRow.Empty;
        JitterTile = c.JitterMs is { } jitter
            ? new TileRow(jitter.ToString("0", PtBr), "ms", jitter <= 5 ? "estável" : jitter <= 15 ? "oscila um pouco" : "oscila muito")
            : TileRow.Empty;
        LossTile = new TileRow(c.LossPct.ToString("0.#", PtBr), "%", c.LossPct <= 0 ? "nenhum" : "perde pacotes");
        DownloadTile = c.DownloadMbps is { } down ? new TileRow(down.ToString("0", PtBr), "Mb/s", "") : TileRow.Empty;
        UploadTile = c.UploadMbps is { } up
            ? new TileRow(up.ToString("0", PtBr), "Mb/s", up >= NetworkVerdict.MinUploadMbps ? "live em 1080p usa 6 a 8" : "abaixo dos 8 da live em 1080p")
            : TileRow.Empty;
        LoadedTile = c.BufferbloatMs is { } extra
            ? new TileRow("+" + Math.Max(0, extra).ToString("0", PtBr), "ms",
                extra <= NetworkVerdict.BufferbloatMs ? "quase não muda ao baixar algo" : extra <= 100 ? "sobe um pouco ao baixar algo" : "sobe muito ao baixar algo")
            : TileRow.Empty;
    }

    [RelayCommand]
    private void ToggleDetails() => ShowDetails = !ShowDetails;

    [RelayCommand]
    private async Task TraceAsync()
    {
        if (!Begin())
            return;
        Progress = "Seguindo a rota até a internet (até 20 saltos)...";
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var hops = await route(cts!.Token);
                Hops.Clear();
                var jump = RouteJump.Find(hops);
                var scale = Math.Max(30, hops.Select(h => h.Ms ?? 0).DefaultIfEmpty(0).Max());
                foreach (var h in hops)
                {
                    var name = h.Address is null ? "Sem resposta"
                        : h.Number == 1 ? "Seu roteador"
                        : h.Address == RouteTarget.ToString() ? "Cloudflare" : h.Address;
                    var sub = h.Address is null ? "normal em alguns roteadores" : name == h.Address ? null : h.Address;
                    Hops.Add(new HopRow($"{h.Number}", name, sub, h.Ms is { } ms ? ms.ToString("0", PtBr) + " ms" : "-",
                        h.Ms is { } v ? Math.Clamp(v / scale, 0.03, 1) : 0, jump?.Number == h.Number));
                }
                HasHops = Hops.Count > 0;
                RouteNote = !HasHops ? null
                    : jump is not { } j ? "Nenhum salto com pulo grande: o tempo cresce de forma regular."
                    : j.Number == 1 ? $"O pulo (+{j.Increase.ToString("0", PtBr)} ms) é já no seu roteador: veja o cabo, o Wi-Fi ou o próprio roteador."
                    : $"O pulo (+{j.Increase.ToString("0", PtBr)} ms) é no salto {j.Number}, depois do seu roteador: fica fora da sua casa e não é o roteador.";
            }
            catch (OperationCanceledException) { Message = "Rota parada."; }
            catch (Exception ex) when (NetErrors.Is(ex)) { Message = NetErrors.Offline; }
            finally { End(); }
        }, m => Message = m, "seguir a rota");
    }

    [RelayCommand]
    private async Task TestAllDnsAsync()
    {
        if (!Begin())
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var all = DnsList.ToList();
                foreach (var d in all)
                {
                    d.Ms = null;
                    d.Bar = 0;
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
                    row.Bar = DnsRow.BarOf(row.Ms);
                    row.Result = r.Works
                        ? $"{r.AverageMs!.Value.ToString("0", PtBr)} ms" + (r.Failed > 0 ? $" ({r.Failed} sem resposta)" : "")
                        : "não respondeu";
                    SortByTime();
                }
                var best = DnsList.Where(d => d.Ms is not null).MinBy(d => d.Ms);
                foreach (var d in DnsList)
                    d.IsBest = d == best;
                Message = best is null ? "Nenhum DNS respondeu. Confira a conexão." : $"O mais rápido na sua conexão foi o {best.Name} ({best.Result}).";
            }
            catch (OperationCanceledException) { Message = "Teste de DNS parado."; }
            catch (Exception ex) when (NetErrors.Is(ex)) { Message = NetErrors.Offline; }
            finally
            {
                // Parou ou deu erro: quem ficou na fila ou testando volta a "não testado".
                foreach (var d in DnsList.Where(d => d.Result is "na fila" or "testando..."))
                    d.Result = "não testado";
                End();
            }
        }, m => Message = m, "testar os DNS");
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

    private bool CanChange() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanChange))]
    private void Apply(DnsRow row) => Change(() => dns.Apply(row.Provider.Primary, row.Provider.Secondary, row.Provider.Primary6, row.Provider.Secondary6),
        $"DNS trocado para {row.Name}" + (row.Provider.HasIpv6 ? " (IPv4 e IPv6)." : " (só IPv4; o IPv6 continua o do provedor)."));

    [RelayCommand(CanExecute = nameof(CanChange))]
    private void ApplyCustom() =>
        Change(() => dns.Apply(CustomPrimary.Trim(), string.IsNullOrWhiteSpace(CustomSecondary) ? null : CustomSecondary.Trim(),
            string.IsNullOrWhiteSpace(CustomPrimary6) ? null : CustomPrimary6.Trim(), string.IsNullOrWhiteSpace(CustomSecondary6) ? null : CustomSecondary6.Trim()),
            "DNS personalizado aplicado.");

    [ObservableProperty] public partial string CustomPrimary6 { get; set; } = "";
    [ObservableProperty] public partial string CustomSecondary6 { get; set; } = "";

    [RelayCommand(CanExecute = nameof(CanChange))]
    private void RestoreOriginal() => Change(dns.RestoreOriginal, "DNS voltou a ser o de antes da troca.");

    [RelayCommand(CanExecute = nameof(CanChange))]
    private void Automatic() => Change(dns.Automatic, "DNS voltou para o automático (o do seu provedor de internet).");

    [RelayCommand]
    private void Stop() => cts?.Cancel();

    private void Change(Func<string?> action, string done)
    {
        if (IsBusy)
        {
            Message = "Espere o teste terminar (ou toque em Parar) para trocar o DNS.";
            return;
        }
        try
        {
            Message = action() is { } error ? "Não deu: " + error + "." : done + " Se algum site ou jogo parar de abrir, use Voltar ao que era.";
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
        var inUse = new HashSet<string>();
        try
        {
            foreach (var a in dns.Adapters())
            {
                Adapters.Add($"{a.Name} ({a.Kind}): " + (a.Automatic ? "automático, do provedor" : "escolhido à mão") +
                             (a.Servers.Count > 0 ? $" · {string.Join(", ", a.Servers)}" : "") +
                             (!a.HasIpv6 ? " · sem IPv6" : a.Servers6 is { Count: > 0 } s6 ? $" · IPv6: {string.Join(", ", s6)}" : ""));
                if (!a.Automatic)
                    inUse.UnionWith(a.Servers);
            }
        }
        catch (Exception ex) when (ex is System.Net.NetworkInformation.NetworkInformationException or IOException) { }
        if (Adapters.Count == 0)
            Adapters.Add("Nenhuma conexão com internet encontrada agora.");
        foreach (var d in DnsList)
            d.IsCurrent = inUse.Contains(d.Provider.Primary);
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
