// Adaptado de ResetExplode (MIT): NetworkTest.cs
// Mudanças: resultado próprio (NetworkResult), aviso de upload para live, sem travessão nos textos.
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace AfsBench.Core.Network;

/// <summary>
/// Diagnóstico de rede para lag: latência, jitter e perda de pacotes até o roteador e até a internet,
/// resolução de DNS, velocidade de download/upload e latência sob carga (bufferbloat).
/// Os testes de velocidade usam o servidor público speed.cloudflare.com. Não grava nada no disco.
/// </summary>
public static class NetworkTest
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private sealed record PingStat(string Name, string Address, int Sent, int Lost, double Min, double Avg, double Max, double Jitter)
    {
        public double LossPct => Sent == 0 ? 0 : 100.0 * Lost / Sent;
        public bool Answered => Sent - Lost > 0;
        public string Text => !Answered ? "não responde"
            : $"média {Avg:0.#} ms · mín {Min:0.#} · máx {Max:0.#} · jitter {Jitter:0.#} ms · perda {LossPct:0.#}%";
    }

    /// <summary>
    /// Perda até a internet: média só dos servidores que responderam. Um servidor que bloqueia ping (nunca responde) não é
    /// perda de pacote; antes ele contava 100% e dava "Ruim" com a internet perfeita. Nenhum respondeu: 100%.
    /// </summary>
    public static double InternetLoss(IEnumerable<(int Sent, int Lost)> servers)
    {
        var answered = servers.Where(s => s.Sent - s.Lost > 0).ToList();
        return answered.Count == 0 ? 100 : answered.Average(s => 100.0 * s.Lost / s.Sent);
    }

    private static PingStat Stat(string name, string address, List<double> rtts, int sent)
    {
        if (rtts.Count == 0) return new PingStat(name, address, sent, sent, 0, 0, 0, 0);
        double jit = 0;
        for (int i = 1; i < rtts.Count; i++) jit += Math.Abs(rtts[i] - rtts[i - 1]);
        jit = rtts.Count > 1 ? jit / (rtts.Count - 1) : 0;
        return new PingStat(name, address, sent, sent - rtts.Count, rtts.Min(), rtts.Average(), rtts.Max(), jit);
    }

    private static async Task<(List<double> Rtts, int Sent)> PingLoop(IPAddress ip, int count, int intervalMs, CancellationToken ct)
    {
        var rtts = new List<double>();
        int sent = 0;
        using var p = new Ping();
        for (int i = 0; (count <= 0 || i < count) && !ct.IsCancellationRequested; i++)
        {
            var sw = Stopwatch.StartNew();
            sent++;
            try
            {
                var r = await p.SendPingAsync(ip, 1500);
                if (r.Status == IPStatus.Success) rtts.Add(Math.Max(1, r.RoundtripTime));
            }
            catch (PingException) { }
            catch (InvalidOperationException) { }
            int wait = intervalMs - (int)sw.ElapsedMilliseconds;
            if (wait > 0) { try { await Task.Delay(wait, ct); } catch (OperationCanceledException) { break; } }
        }
        return (rtts, sent);
    }

    /// <summary>Download em 4 conexões durante o tempo dado, em Mbps; null = nada chegou.</summary>
    public static async Task<double?> MeasureDownload(HttpClient http, TimeSpan duration, CancellationToken ct)
    {
        long total = 0;
        var sw = Stopwatch.StartNew();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(duration);
        var tasks = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            try
            {
                var buf = new byte[81920];
                while (!cts.IsCancellationRequested)
                {
                    try
                    {
                        using var resp = await http.GetAsync("https://speed.cloudflare.com/__down?bytes=25000000", HttpCompletionOption.ResponseHeadersRead, cts.Token);
                        resp.EnsureSuccessStatusCode();
                        using var st = await resp.Content.ReadAsStreamAsync(cts.Token);
                        int n;
                        while ((n = await st.ReadAsync(buf, cts.Token)) > 0) Interlocked.Add(ref total, n);
                    }
                    catch (IOException) { } // conexão derrubada no meio: o que chegou vale, pede de novo
                }
            }
            catch (OperationCanceledException) { }
            catch (HttpRequestException) { }
        })).ToArray();
        await Task.WhenAll(tasks);
        ct.ThrowIfCancellationRequested();
        double secs = sw.Elapsed.TotalSeconds;
        return total > 0 && secs > 0 ? total * 8 / 1e6 / secs : null;
    }

    /// <summary>
    /// Upload em 3 conexões durante o tempo dado, em Mbps; null = nenhum envio terminou. Só conta envio confirmado pelo
    /// servidor: os pedaços começam pequenos (internet lenta também termina alguns) e crescem quando vão rápido, e o tempo
    /// é medido até o último que terminou.
    /// </summary>
    public static async Task<double?> MeasureUpload(HttpClient http, TimeSpan duration, CancellationToken ct)
    {
        long total = 0;
        double secs = 0;
        var gate = new object();
        var sw = Stopwatch.StartNew();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(duration);
        var payload = new byte[1_000_000];
        new Random(1).NextBytes(payload);
        var tasks = Enumerable.Range(0, 3).Select(_ => Task.Run(async () =>
        {
            var size = 64 * 1024;
            try
            {
                while (!cts.IsCancellationRequested)
                {
                    var started = sw.Elapsed;
                    try
                    {
                        using var content = new ByteArrayContent(payload, 0, size);
                        using var resp = await http.PostAsync("https://speed.cloudflare.com/__up", content, cts.Token);
                        resp.EnsureSuccessStatusCode();
                    }
                    catch (IOException) { continue; }
                    lock (gate)
                    {
                        total += size;
                        secs = sw.Elapsed.TotalSeconds;
                    }
                    if (sw.Elapsed - started < TimeSpan.FromMilliseconds(400))
                        size = Math.Min(size * 2, payload.Length);
                }
            }
            catch (OperationCanceledException) { }
            catch (HttpRequestException) { }
        })).ToArray();
        await Task.WhenAll(tasks);
        ct.ThrowIfCancellationRequested();
        return total > 0 && secs > 0 ? total * 8 / 1e6 / secs : null;
    }

    private static string AdapterType(NetworkInterfaceType t) => t switch
    {
        NetworkInterfaceType.Wireless80211 => "Wi-Fi",
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT => "Ethernet (cabo)",
        _ => t.ToString()
    };

    public static async Task<NetworkResult> Run(Action<string, double> progress, CancellationToken ct)
    {
        progress("Procurando a conexão ativa...", 0.02);
        NetworkInterface? nic = null;
        try
        {
            nic = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                            && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork
                                                                              && !g.Address.Equals(IPAddress.Any)))
                .OrderByDescending(n => n.Speed).FirstOrDefault();
        }
        catch { }
        if (nic == null)
            return new NetworkResult(NetworkLevel.Ruim, "SEM REDE", "Sem conexão",
                "O Windows não encontrou uma conexão ativa com acesso ao roteador. Verifique o cabo, o Wi-Fi ou o adaptador.", [], null, null, null);

        var props = nic.GetIPProperties();
        var gw = props.GatewayAddresses.First(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)).Address;
        string ip = props.UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "-";
        string dns = props.DnsAddresses.FirstOrDefault(d => d.AddressFamily == AddressFamily.InterNetwork)?.ToString() ?? "-";
        string link = nic.Speed > 0 ? $"{nic.Speed / 1_000_000.0:0} Mbps" : "-";

        // 1) Latência / jitter / perda: roteador e dois DNS públicos, em paralelo (30 pacotes cada)
        progress("Medindo latência e perda de pacotes (≈ 7 s)...", 0.08);
        var targets = new (string Name, IPAddress Addr)[]
        {
            ("Roteador", gw), ("Internet · Cloudflare", IPAddress.Parse("1.1.1.1")), ("Internet · Google", IPAddress.Parse("8.8.8.8")),
        };
        var pings = await Task.WhenAll(targets.Select(async t =>
        {
            var (rtts, sent) = await PingLoop(t.Addr, 30, 200, ct);
            return Stat(t.Name, t.Addr.ToString(), rtts, sent);
        }));
        ct.ThrowIfCancellationRequested();

        // 2) DNS
        progress("Testando o DNS...", 0.30);
        double? dnsMs = null;
        try
        {
            var sw = Stopwatch.StartNew();
            await Dns.GetHostAddressesAsync("www.cloudflare.com", ct);
            dnsMs = sw.Elapsed.TotalMilliseconds;
        }
        catch (OperationCanceledException) { throw; }
        catch { }

        // 3) Download com ping em paralelo (latência sob carga)
        progress("Medindo a velocidade de download (≈ 8 s)...", 0.36);
        using var loadStop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var loadedPing = PingLoop(IPAddress.Parse("1.1.1.1"), 0, 200, loadStop.Token);
        double? down = null; string? netErr = null;
        try { down = await MeasureDownload(Http, TimeSpan.FromSeconds(8), ct); }
        catch (OperationCanceledException) { loadStop.Cancel(); throw; }
        catch (Exception ex) { netErr = ex.Message; }
        loadStop.Cancel();
        var (lrtts, lsent) = await loadedPing;
        double? loadedMs = lrtts.Count >= 5 ? lrtts.Average() : null;

        // 4) Upload
        progress("Medindo a velocidade de upload (≈ 6 s)...", 0.66);
        double? up = null;
        try { up = await MeasureUpload(Http, TimeSpan.FromSeconds(6), ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { netErr ??= ex.Message; }

        progress("Analisando...", 0.95);

        // ---- Veredito ----
        var gwS = pings[0];
        var net = pings.Skip(1).Where(p => p.Answered).ToList();
        double netAvg = net.Count > 0 ? net.Average(p => p.Avg) : 0;
        double netLoss = InternetLoss(pings.Skip(1).Select(p => (p.Sent, p.Lost)));
        double netJit = net.Count > 0 ? net.Max(p => p.Jitter) : 0;
        var warn = new List<string>();
        bool bad = false;

        bool lanBad = gwS.Answered && (gwS.LossPct > 2 || gwS.Avg > 30 || gwS.Jitter > 15);
        if (lanBad) warn.Add($"A rede local está instável (roteador: {gwS.Avg:0} ms, perda {gwS.LossPct:0.#}%, jitter {gwS.Jitter:0} ms). Se for Wi-Fi, aproxime-se do roteador ou use cabo.");
        if (!gwS.Answered) warn.Add("O roteador não responde a ping (alguns modelos bloqueiam). Isso por si só não é problema.");
        if (net.Count == 0) { bad = true; warn.Add("Nenhum dos servidores da internet respondeu: sem acesso à internet ou ping bloqueado pela rede."); }
        else
        {
            if (netLoss > 5 || netAvg > 150) bad = true;
            if (netLoss > 1) warn.Add($"Há perda de pacotes até a internet ({netLoss:0.#}%). {(lanBad ? "Provavelmente vem da rede local." : "Como o roteador está bem, o problema deve estar na linha ou no provedor.")}");
            if (netAvg > 80) warn.Add($"Latência alta até a internet ({netAvg:0} ms).{(lanBad ? "" : " O roteador responde bem, então o atraso vem do provedor.")}");
            if (netJit > 20) warn.Add($"O jitter está alto ({netJit:0} ms): a latência oscila, o que causa engasgos em jogos online.");
        }
        if (loadedMs != null && net.Count > 0 && loadedMs - net.Min(p => p.Avg) > 100)
            warn.Add($"A latência sobe para {loadedMs:0} ms quando a conexão está cheia (bufferbloat). Ative SQM/QoS no roteador ou limite a velocidade a ~90%.");
        if (dnsMs > 150) warn.Add($"O DNS demorou {dnsMs:0} ms. Trocar para 1.1.1.1 ou 8.8.8.8 pode acelerar o carregamento de sites.");
        if (down is < 10) warn.Add($"Download baixo ({down:0.#} Mbps) para jogos, streaming e atualizações.");
        if (netErr != null && down == null) warn.Add("Não foi possível medir a velocidade (speed.cloudflare.com inacessível ou bloqueado).");
        // Live: o upload é o que leva a imagem para a plataforma. 1080p60 pede uns 6 a 8 Mbps só para o vídeo.
        if (up is < 8) warn.Add($"Upload de {up:0.#} Mbps: pouco para live em 1080p60 (o vídeo sozinho pede uns 6 a 8 Mbps). Em live, prefira 720p ou bitrate menor.");

        var verdict = bad ? NetworkLevel.Ruim : warn.Any(w => !w.StartsWith("O roteador não responde")) ? NetworkLevel.Atencao : NetworkLevel.Estavel;
        string label = verdict switch { NetworkLevel.Ruim => "Ruim", NetworkLevel.Atencao => "Atenção", _ => "Estável" };
        string reasons = warn.Count > 0 ? string.Join(" ", warn)
            : "Latência baixa, sem perda de pacotes e sem sinais de bufferbloat. Se o jogo ainda engasga, o problema provavelmente não é a conexão: veja o Gargalo e as temperaturas.";

        var m = new List<KeyValuePair<string, string>>();
        foreach (var p in pings) m.Add(new($"{p.Name} ({p.Address})", p.Text));
        if (dnsMs != null) m.Add(new("Resolução de DNS", $"{dnsMs:0} ms"));
        m.Add(new("Download", down != null ? $"{down:0.#} Mbps" : "-"));
        m.Add(new("Upload", up != null ? $"{up:0.#} Mbps" : "-"));
        if (loadedMs != null) m.Add(new("Latência sob carga", $"{loadedMs:0} ms (durante o download)"));
        m.Add(new("Adaptador", $"{nic.Name} · {AdapterType(nic.NetworkInterfaceType)} · link {link}"));
        m.Add(new("IP / Gateway / DNS", $"{ip} / {gw} / {dns}"));

        progress("Concluído", 1);
        return new NetworkResult(verdict, label, $"{AdapterType(nic.NetworkInterfaceType)} · testado às {DateTime.Now:HH:mm:ss}", reasons, m,
            pings.Skip(1).Where(p => p.Answered).Select(p => (double?)p.Avg).DefaultIfEmpty(null).Min(), down, up,
            new ConnectionResult(net.Count > 0 ? net.Min(p => p.Avg) : null, net.Count > 0 ? netJit : null, netLoss, down, up, loadedMs));
    }
}

public enum NetworkLevel { Estavel, Atencao, Ruim }

/// <summary>Resultado do teste de rede: veredito, explicação em frases simples e os números medidos.</summary>
public sealed record NetworkResult(NetworkLevel Verdict, string Label, string Meta, string Reasons,
    IReadOnlyList<KeyValuePair<string, string>> Metrics, double? PingMs, double? DownloadMbps, double? UploadMbps,
    ConnectionResult? Connection = null);
