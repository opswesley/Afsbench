// Adaptado de ResetExplode (MIT): DriverManager.cs
// Mudanças: download em %LocalAppData%\AfsBench\drivers (não na pasta temporária), só de servidores da NVIDIA e da AMD,
// assinatura conferida com o arquivo travado até o instalador abrir, programas do Windows pelo caminho completo.
using System.Diagnostics;
using System.Management;
using AfsBench.Windows.Processes;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace AfsBench.Windows.Drivers;

/// <summary>Uma linha do inventário de drivers instalados.</summary>
public sealed record DriverRow(string Device, string Class, string Vendor, string Version, string Date, bool Signed)
{
    public string SignedText => Signed ? "assinado" : "sem assinatura";
}

/// <summary>Driver de vídeo instalado e, depois de consultar, o mais novo disponível.</summary>
public sealed class GpuDriverStatus
{
    public string Vendor { get; set; } = "";       // NVIDIA / AMD / Intel / ""
    public string GpuName { get; set; } = "";
    public string Installed { get; set; } = "";    // versão amigável (ex.: 546.01)
    public string Latest { get; set; } = "";       // vazio se não deu para consultar
    public string DownloadUrl { get; set; } = "";
    public string SizeText { get; set; } = "";
    public string OfficialPage { get; set; } = "";
    public string Message { get; set; } = "";
    /// <summary>Data do driver instalado (dd/MM/aaaa); vazio se o Windows não disse.</summary>
    public string InstalledDate { get; set; } = "";
    /// <summary>Memória de vídeo em bytes (o Windows limita a 4 GB); 0 se não disse.</summary>
    public long VramBytes { get; set; }
    public bool CanAutoInstall => Vendor is "NVIDIA" or "AMD" && DownloadUrl.Length > 0;
    public bool UpdateAvailable =>
        Vendor == "NVIDIA" && Latest.Length > 0 && Installed.Length > 0 && DriverUpdates.CompareVersions(Latest, Installed) > 0;
}

/// <summary>Placa-mãe e a página oficial de suporte do fabricante.</summary>
public sealed record BoardInfo(string Maker, string Model, string Bios, string Brand, string SupportUrl);

/// <summary>A última cópia de segurança dos drivers: quando foi feita e quantos drivers tinha.</summary>
public sealed record BackupInfo(DateTime When, int Count);

/// <summary>Um driver disponível no Windows Update.</summary>
public sealed record WuDriver(string Title, long SizeBytes, object Update);

/// <summary>
/// Inventário, verificação de versão e instalação de drivers. Só a NVIDIA tem serviço público de versão e download
/// direto; a AMD tem a página do modelo (de onde sai o link do instalador) e os fabricantes de placa-mãe abrem a página
/// de suporte. O Windows Update cobre o resto.
/// </summary>
public static partial class DriverUpdates
{
    private static readonly HttpClient Http = CreateClient();

    /// <summary>Servidores de onde o AfsBench aceita baixar um instalador de driver.</summary>
    private static readonly string[] TrustedHosts =
        ["us.download.nvidia.com", "international.download.nvidia.com", "download.nvidia.com", "uk.download.nvidia.com", "drivers.amd.com"];

    /// <summary>Quem assina o instalador de cada fabricante (nome no certificado).</summary>
    private static readonly Dictionary<string, string[]> Signers = new()
    {
        ["NVIDIA"] = ["NVIDIA Corporation"],
        ["AMD"] = ["Advanced Micro Devices, Inc.", "Advanced Micro Devices Inc."],
    };

    private static HttpClient CreateClient()
    {
        // Tempo até o servidor começar a responder. O download em si (centenas de MB) corre sem esse limite e para no Cancelar.
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AfsBench");
        return c;
    }

    /// <summary>Pasta antiga dos drivers baixados (na pasta do usuário). Não é mais usada; só é limpa na abertura.</summary>
    public static string DownloadFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AfsBench", "drivers");

    private static string? Str(ManagementBaseObject o, string p) => o[p]?.ToString()?.Trim();

    private static string WmiDate(string? s)
    {
        try
        {
            if (!string.IsNullOrEmpty(s))
                return ManagementDateTimeConverter.ToDateTime(s).ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (ArgumentOutOfRangeException) { }
        return "-";
    }

    /// <summary>Drivers instalados (sem os genéricos da Microsoft, exceto vídeo, rede e áudio). Só leitura.</summary>
    public static IReadOnlyList<DriverRow> Inventory()
    {
        var list = new List<DriverRow>();
        try
        {
            using var s = AfsBench.Windows.Wmi.Searcher("SELECT DeviceName, DeviceClass, Manufacturer, DriverVersion, DriverDate, IsSigned FROM Win32_PnPSignedDriver");
            foreach (var o in s.Get().Cast<ManagementObject>())
            {
                using (o)
                {
                    var name = Str(o, "DeviceName") ?? "";
                    if (name.Length == 0)
                        continue;
                    var cls = Str(o, "DeviceClass") ?? "";
                    var maker = Str(o, "Manufacturer") ?? "";
                    var main = cls is "DISPLAY" or "NET" or "MEDIA" or "BLUETOOTH" or "HDC" or "SCSIADAPTER" or "USB" or "SYSTEM";
                    if (maker.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) && cls is not ("DISPLAY" or "NET" or "MEDIA"))
                        continue;
                    if (!main)
                        continue;
                    list.Add(new DriverRow(name, cls, maker, Str(o, "DriverVersion") ?? "-", WmiDate(Str(o, "DriverDate")), o["IsSigned"] is true));
                }
            }
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { }
        return [.. list.OrderBy(r => r.Class).ThenBy(r => r.Device)];
    }

    /// <summary>A VRAM do DirectX (a de verdade); o AdapterRAM do WMI trava em 4 GB, então só vale se o DirectX não respondeu.</summary>
    public static long PickVram(long? dxgiBytes, long wmiBytes) => dxgiBytes is > 0 ? dxgiBytes.Value : wmiBytes;

    /// <summary>"31.0.15.4601" (como o Windows mostra o driver da NVIDIA) vira "546.01".</summary>
    public static string NvidiaFriendly(string wmiVersion)
    {
        var p = wmiVersion.Split('.');
        if (p.Length != 4)
            return wmiVersion;
        var digits = p[2] + p[3];
        if (digits.Length < 5)
            return wmiVersion;
        digits = digits[^5..];
        return digits[..3] + "." + digits[3..];
    }

    /// <summary>Versões da NVIDIA são números como 581.57.</summary>
    public static int CompareVersions(string a, string b)
    {
        static double V(string s) => double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0;
        return V(a).CompareTo(V(b));
    }

    /// <summary>Placas de vídeo e a versão do driver instalado. Só leitura.</summary>
    public static IReadOnlyList<GpuDriverStatus> ReadGpus()
    {
        var list = new List<GpuDriverStatus>();
        try
        {
            using var s = AfsBench.Windows.Wmi.Searcher("SELECT Name, DriverVersion, DriverDate, AdapterCompatibility, AdapterRAM FROM Win32_VideoController");
            foreach (var o in s.Get().Cast<ManagementObject>())
            {
                using (o)
                {
                    var name = Str(o, "Name") ?? "";
                    var maker = (Str(o, "AdapterCompatibility") ?? "") + " " + name;
                    var ver = Str(o, "DriverVersion") ?? "";
                    if (name.Length == 0 || name.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase))
                        continue;
                    var date = WmiDate(Str(o, "DriverDate"));
                    var g = new GpuDriverStatus
                    {
                        GpuName = name, Installed = ver, InstalledDate = date == "-" ? "" : date,
                        VramBytes = PickVram(global::AfsBench.Windows.Inventory.GpuCaps.Read(name)?.DedicatedVramBytes, o["AdapterRAM"] is uint ram ? ram : 0),
                    };
                    if (maker.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
                    {
                        g.Vendor = "NVIDIA";
                        g.Installed = NvidiaFriendly(ver);
                        g.OfficialPage = "https://www.nvidia.com/Download/index.aspx";
                    }
                    else if (maker.Contains("AMD", StringComparison.OrdinalIgnoreCase) || maker.Contains("Radeon", StringComparison.OrdinalIgnoreCase)
                             || maker.Contains("Advanced Micro", StringComparison.OrdinalIgnoreCase))
                    {
                        g.Vendor = "AMD";
                        g.OfficialPage = "https://www.amd.com/en/support/download/drivers.html";
                    }
                    else if (maker.Contains("Intel", StringComparison.OrdinalIgnoreCase))
                    {
                        g.Vendor = "Intel";
                        g.OfficialPage = "https://www.intel.com/content/www/us/en/download-center/home.html";
                    }
                    list.Add(g);
                }
            }
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { }
        return list;
    }

    /// <summary>Consulta a versão mais nova na NVIDIA (o mesmo serviço da página oficial de drivers).</summary>
    public static async Task CheckNvidiaAsync(GpuDriverStatus g, bool studio, CancellationToken ct)
    {
        g.Latest = g.DownloadUrl = g.SizeText = "";
        var user = ct;
        using var lookup = CancellationTokenSource.CreateLinkedTokenSource(user);
        lookup.CancelAfter(LookupTimeout);
        ct = lookup.Token;
        try
        {
            var (psid, pfid) = await ResolveNvidiaIdsAsync(g.GpuName, ct);
            var url = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php" +
                      $"?func=DriverManualLookup&psid={psid}&pfid={pfid}&osID=57&languageCode=1033&beta=0&isWHQL=1&dch=1" +
                      $"&upCRD={(studio ? 1 : 0)}&qnf=0&sort1=1&numberOfResults=1";
            var json = await Http.GetStringAsync(url, ct);
            using var doc = JsonDocument.Parse(json);
            string? ver = null, dl = null, size = null;
            Find(doc.RootElement, ref ver, ref dl, ref size);
            if (string.IsNullOrEmpty(ver) || string.IsNullOrEmpty(dl))
            {
                g.Message = "A NVIDIA não devolveu um driver para esta placa. Use a página oficial.";
                return;
            }
            g.Latest = ver.Trim();
            g.DownloadUrl = dl.Replace("http://", "https://");
            g.SizeText = size ?? "";
            g.Message = g.UpdateAvailable ? $"Há um driver mais novo: {g.Latest} (instalado: {g.Installed})." : $"Você já está com o mais novo ({g.Installed}).";
        }
        catch (OperationCanceledException) when (user.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { g.Message = NoAnswer("NVIDIA"); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or FormatException or System.Xml.XmlException)
        {
            g.Message = "Não deu para consultar a NVIDIA: " + ex.Message;
        }
    }

    /// <summary>
    /// A AMD não tem serviço de versão: abre a página oficial do modelo (a URL segue um padrão) e procura o link direto do
    /// instalador. Se o site mudar ou bloquear, fica só o link da página.
    /// </summary>
    public static async Task CheckAmdAsync(GpuDriverStatus g, CancellationToken ct)
    {
        g.Latest = g.DownloadUrl = g.SizeText = "";
        var user = ct;
        using var lookup = CancellationTokenSource.CreateLinkedTokenSource(user);
        lookup.CancelAfter(LookupTimeout);
        ct = lookup.Token;
        try
        {
            if (AmdPage(g.GpuName) is not { } page)
            {
                g.Message = "AMD: modelo não reconhecido para a consulta automática. Use a página oficial.";
                return;
            }
            g.OfficialPage = page;
            using var req = new HttpRequestMessage(HttpMethod.Get, page);
            req.Headers.Referrer = new Uri("https://www.amd.com/");
            using var resp = await Http.SendAsync(req, ct);
            var html = await resp.Content.ReadAsStringAsync(ct);
            var hit = AmdWin11Link().Match(html);
            if (!hit.Success)
                hit = AmdAnyLink().Match(html);
            if (!hit.Success)
            {
                g.Message = "AMD: o site não devolveu o link do instalador (pode estar protegido). Abra a página oficial do seu modelo.";
                return;
            }
            g.DownloadUrl = hit.Value;
            var v = AmdEdition().Match(hit.Value);
            g.Latest = v.Success ? v.Groups[1].Value : Path.GetFileNameWithoutExtension(hit.Value);
            g.Message = $"AMD Software Adrenalin {g.Latest} disponível para o seu modelo. Compare com a versão do AMD Software (o Windows mostra {g.Installed}).";
        }
        catch (OperationCanceledException) when (user.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { g.Message = NoAnswer("AMD"); }
        catch (HttpRequestException ex) { g.Message = "Não deu para consultar a AMD: " + ex.Message; }
    }

    /// <summary>Quanto a consulta de versão (NVIDIA, AMD) espera o site responder antes de desistir.</summary>
    public static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(30);

    public static string NoAnswer(string vendor) => $"O site da {vendor} não respondeu em {LookupTimeout.TotalSeconds:0} s. Tente de novo mais tarde ou use a página oficial.";

    /// <summary>Página oficial do modelo AMD ("Radeon RX 5500 XT" vira .../radeon-rx-5000-series/amd-radeon-rx-5500-xt.html).</summary>
    public static string? AmdPage(string gpuName)
    {
        var m = AmdModel().Match(gpuName);
        if (!m.Success)
            return null;
        var n = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var fam = n >= 1000 ? $"radeon-rx-{n / 1000}000-series" : $"radeon-rx-{n / 100}00-series";
        var suffix = m.Groups[2].Success ? "-" + m.Groups[2].Value.ToLowerInvariant() : "";
        return $"https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/{fam}/amd-radeon-rx-{n}{suffix}.html";
    }

    private static void Find(JsonElement e, ref string? ver, ref string? dl, ref string? size)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in e.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.String)
                {
                    if (p.NameEquals("Version") && ver is null)
                        ver = p.Value.GetString();
                    else if (p.NameEquals("DownloadURL") && dl is null)
                        dl = p.Value.GetString();
                    else if (p.NameEquals("DownloadURLFileSize") && size is null)
                        size = p.Value.GetString();
                }
                else
                    Find(p.Value, ref ver, ref dl, ref size);
            }
        }
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (var i in e.EnumerateArray())
                Find(i, ref ver, ref dl, ref size);
    }

    /// <summary>Nome da série da placa na base da NVIDIA ("GeForce RTX 5060" vira "RTX 50 Series").</summary>
    public static string NvidiaSeries(string gpuName)
    {
        var m = NvidiaModel().Match(gpuName);
        if (!m.Success)
            throw new InvalidOperationException("modelo de placa não reconhecido: " + gpuName);
        var prefix = m.Groups[1].Value.ToUpperInvariant();
        var n = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        if (prefix == "RTX")
            return $"RTX {n / 100} Series";
        return n switch
        {
            >= 1600 and < 1700 => "16 Series",
            >= 1000 and < 1100 => "10 Series",
            >= 900 and < 1000 => "900 Series",
            >= 700 and < 800 => "700 Series",
            _ => $"{n / 100 * 100} Series",
        };
    }

    /// <summary>Descobre os códigos de série (psid) e produto (pfid) da placa na base de drivers da NVIDIA.</summary>
    private static async Task<(int Psid, int Pfid)> ResolveNvidiaIdsAsync(string gpuName, CancellationToken ct)
    {
        var mobile = NvidiaMobile().IsMatch(gpuName);
        var model = NvidiaModel().Match(gpuName).Value;
        var series = NvidiaSeries(gpuName);

        var xml = await Http.GetStringAsync("https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=2&ParentID=1", ct);
        var seriesList = XDocument.Parse(xml).Descendants("LookupValue")
            .Select(x => (Name: (string?)x.Element("Name") ?? "", Value: (string?)x.Element("Value") ?? "")).ToList();
        var cand = seriesList.Where(s => s.Name.Contains(series, StringComparison.OrdinalIgnoreCase)
                                         && s.Name.Contains("Notebook", StringComparison.OrdinalIgnoreCase) == mobile)
            .OrderBy(s => s.Name.Length).ToList();
        if (cand.Count == 0)
            throw new InvalidOperationException("série da placa não encontrada na NVIDIA (" + series + ")");
        var psid = int.Parse(cand[0].Value, System.Globalization.CultureInfo.InvariantCulture);

        xml = await Http.GetStringAsync($"https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3&ParentID={psid}", ct);
        var prods = XDocument.Parse(xml).Descendants("LookupValue")
            .Select(x => (Name: (string?)x.Element("Name") ?? "", Value: (string?)x.Element("Value") ?? "")).ToList();
        if (prods.Count == 0)
            throw new InvalidOperationException("nenhum produto listado para a série");
        var key = NvidiaPrefix().Replace(gpuName, "").Replace("Laptop GPU", "").Trim();
        var exact = prods.FirstOrDefault(p => string.Equals(p.Name.Trim(), key, StringComparison.OrdinalIgnoreCase));
        var pick = exact.Value is not null ? exact : prods.FirstOrDefault(p => p.Name.Contains(model, StringComparison.OrdinalIgnoreCase));
        if (pick.Value is null)
            pick = prods[0]; // o driver é o mesmo para a série inteira
        return (psid, int.Parse(pick.Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Só https e só dos servidores de download da NVIDIA e da AMD.</summary>
    public static bool IsTrustedDownload(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
        && TrustedHosts.Contains(u.Host, StringComparer.OrdinalIgnoreCase) && u.AbsolutePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    /// <summary>Depois dos redirecionamentos: continua em https e num endereço da NVIDIA ou da AMD.</summary>
    public static bool IsTrustedFinalUrl(Uri? u) =>
        u is { IsAbsoluteUri: true } && u.Scheme == Uri.UriSchemeHttps
        && (u.Host.EndsWith(".nvidia.com", StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith(".amd.com", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Baixa o instalador, confere a assinatura (válida e do fabricante certo) com o arquivo travado contra mudanças,
    /// tenta criar um ponto de restauração e abre o instalador oficial. Devolve o texto para a tela.
    /// </summary>
    public static async Task<string> DownloadAndLaunchAsync(GpuDriverStatus g, Action<string, double> progress, CancellationToken ct)
    {
        if (!IsTrustedDownload(g.DownloadUrl))
            throw new InvalidOperationException("o link do driver não é de um servidor oficial da NVIDIA ou da AMD");
        // Pasta nova só de administrador: nenhum programa sem administrador consegue trocar o instalador lá dentro.
        var runFolder = AfsBench.Windows.Security.ProtectedFolder.CreateRun();
        var launched = false;
        try
        {
            var file = Path.Combine(runFolder, Path.GetFileName(new Uri(g.DownloadUrl).AbsolutePath));
            progress("Baixando o driver...", 0);
            using (var dreq = new HttpRequestMessage(HttpMethod.Get, g.DownloadUrl))
            {
                if (g.Vendor == "AMD")
                    dreq.Headers.Referrer = new Uri("https://www.amd.com/");
                using var resp = await Http.SendAsync(dreq, HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();
                if (!IsTrustedFinalUrl(resp.RequestMessage?.RequestUri))
                    throw new InvalidOperationException("o download foi desviado para um servidor que não é da NVIDIA nem da AMD");
                var total = resp.Content.Headers.ContentLength ?? 0;
                await using var src = await resp.Content.ReadAsStreamAsync(ct);
                await using var dst = File.Create(file);
                var buf = new byte[1 << 20];
                long done = 0;
                int r;
                var sw = Stopwatch.StartNew();
                while ((r = await src.ReadAsync(buf, ct)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, r), ct);
                    done += r;
                    double mb = done / 1048576.0, speed = mb / Math.Max(0.1, sw.Elapsed.TotalSeconds);
                    progress($"Baixando... {mb:F0} de {(total > 0 ? (total / 1048576.0).ToString("F0") : "?")} MB · {speed:F1} MB/s",
                        total > 0 ? (double)done / total : 0);
                }
            }
    
            // Travado só para leitura: ninguém troca o arquivo entre a conferência e a abertura do instalador.
            await using var locked = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            progress("Conferindo a assinatura digital...", 1);
            if (!Signers.TryGetValue(g.Vendor, out var names) || !names.Any(n => AuthenticodeVerifier.IsSignedBy(file, n)))
            {
                locked.Close();
                throw new InvalidOperationException($"a assinatura do arquivo não é da {g.Vendor} (ou não é válida). O arquivo foi apagado.");
            }
    
            progress("Criando ponto de restauração (se o Windows permitir)...", 1);
            var restore = await TryRestorePointAsync();
            var installer = Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, WorkingDirectory = runFolder });
            launched = true;
            // O instalador baixado é apagado sozinho quando terminar.
            AfsBench.Windows.Security.ProtectedFolder.DeleteWhenDone(installer, runFolder);
            return $"Instalador {g.Latest} aberto (assinatura da {g.Vendor} conferida). {restore} Siga o instalador; a tela pode piscar durante a instalação.";
        }
        finally
        {
            // Download cancelado, com erro ou com assinatura errada: nada fica para trás.
            if (!launched)
                AfsBench.Windows.Security.ProtectedFolder.TryDelete(runFolder);
        }
    }

    private static async Task<string> TryRestorePointAsync()
    {
        try
        {
            var ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            var script = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(RestorePointScript));
            var r = await ExternalTool.RunAsync(ps, $"-NoProfile -NonInteractive -EncodedCommand {script}", TimeSpan.FromSeconds(60));
            if (r.TimedOut)
                return "Ponto de restauração não criado (o Windows demorou demais).";
            return RestorePointMessage(r.ExitCode);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return "Ponto de restauração não criado.";
        }
    }

    // O Windows cria no máximo um ponto a cada 24 horas e, quando já tem um, só avisa e sai "com sucesso" sem criar.
    // Por isso o script compara o número do ponto mais novo antes e depois: 0 = criou, 3 = não criou, 1 = erro.
    private const string RestorePointScript = """
        $ErrorActionPreference = 'Stop'
        function Last { @(Get-ComputerRestorePoint -ErrorAction SilentlyContinue | ForEach-Object { $_.SequenceNumber } | Measure-Object -Maximum).Maximum }
        $before = Last
        Checkpoint-Computer -Description 'AfsBench - antes do driver' -RestorePointType MODIFY_SETTINGS -WarningAction SilentlyContinue
        $after = Last
        if ($after -gt $before) { exit 0 } else { exit 3 }
        """;

    /// <summary>O que dizer pelo código de saída do script do ponto de restauração.</summary>
    public static string RestorePointMessage(int exitCode) => exitCode switch
    {
        0 => "Ponto de restauração criado.",
        3 => "Ponto de restauração não criado: o Windows só cria um a cada 24 horas e já existe um recente.",
        _ => "Ponto de restauração não criado (a proteção do sistema pode estar desligada).",
    };

    /// <summary>Placa-mãe, BIOS e a página de suporte do fabricante. Só leitura.</summary>
    public static BoardInfo ReadBoard()
    {
        string maker = "", model = "", bios = "", sys = "", sysModel = "";
        try
        {
            using (var s = AfsBench.Windows.Wmi.Searcher("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
                foreach (var o in s.Get().Cast<ManagementObject>())
                    using (o) { maker = Str(o, "Manufacturer") ?? ""; model = Str(o, "Product") ?? ""; break; }
            using (var s = AfsBench.Windows.Wmi.Searcher("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
                foreach (var o in s.Get().Cast<ManagementObject>())
                    using (o) { bios = $"{Str(o, "SMBIOSBIOSVersion")} ({WmiDate(Str(o, "ReleaseDate"))})"; break; }
            using (var s = AfsBench.Windows.Wmi.Searcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                foreach (var o in s.Get().Cast<ManagementObject>())
                    using (o) { sys = Str(o, "Manufacturer") ?? ""; sysModel = Str(o, "Model") ?? ""; break; }
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { }
        var (brand, url) = SupportPage(maker + " " + sys, model.Length > 0 && !model.Contains("Default", StringComparison.OrdinalIgnoreCase) ? model : sysModel);
        return new BoardInfo(maker.Length > 0 ? maker : sys, model.Length > 0 ? model : sysModel, bios, brand, url);
    }

    /// <summary>Fabricante e página de suporte pelo nome (placas chinesas como a X99-H9S não têm: fica vazio).</summary>
    public static (string Brand, string Url) SupportPage(string makers, string model)
    {
        var q = Uri.EscapeDataString(model);
        bool Has(string s) => makers.Contains(s, StringComparison.OrdinalIgnoreCase);
        if (Has("ASUS")) return ("ASUS", "https://www.asus.com/support/download-center/");
        if (Has("Micro-Star") || Has("MSI")) return ("MSI", "https://www.msi.com/search/" + q);
        if (Has("GIGABYTE")) return ("Gigabyte", "https://www.gigabyte.com/Support");
        if (Has("ASRock")) return ("ASRock", "https://www.asrock.com/support/index.asp");
        if (Has("Dell")) return ("Dell", "https://www.dell.com/support/home/");
        if (Has("LENOVO")) return ("Lenovo", "https://support.lenovo.com/");
        if (Has("Hewlett") || makers.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("HP", StringComparer.OrdinalIgnoreCase)) return ("HP", "https://support.hp.com/");
        if (Has("Acer")) return ("Acer", "https://www.acer.com/support");
        return ("", "");
    }

    // ---------------- Windows Update ----------------

    private static dynamic NewCom(string progId) =>
        Activator.CreateInstance(Type.GetTypeFromProgID(progId) ?? throw new InvalidOperationException("serviço do Windows Update indisponível"))!;

    /// <summary>Drivers que o Windows Update tem para este PC e ainda não estão instalados (só consulta).</summary>
    public static Task<IReadOnlyList<WuDriver>> SearchWindowsUpdateAsync() => Task.Run<IReadOnlyList<WuDriver>>(() =>
    {
        var list = new List<WuDriver>();
        var session = NewCom("Microsoft.Update.Session");
        var searcher = session.CreateUpdateSearcher();
        var result = searcher.Search("IsInstalled=0 and Type='Driver' and IsHidden=0");
        foreach (var u in result.Updates)
            list.Add(new WuDriver((string)u.Title, Convert.ToInt64(u.MaxDownloadSize), (object)u));
        return list;
    });

    /// <summary>
    /// Baixa e instala os drivers escolhidos. Parar vale até o fim do download (o que já baixou fica no cache do
    /// Windows); a instalação em si nunca é interrompida no meio. Só instala o que baixou de verdade.
    /// </summary>
    public static Task<string> InstallWindowsUpdateAsync(IReadOnlyList<WuDriver> items, Action<string> progress, CancellationToken ct) => Task.Run(() =>
    {
        var session = NewCom("Microsoft.Update.Session");
        var coll = NewCom("Microsoft.Update.UpdateColl");
        foreach (var d in items)
        {
            dynamic u = d.Update;
            try { u.AcceptEula(); }
            catch (System.Runtime.InteropServices.COMException) { }
            coll.Add(u);
        }
        ct.ThrowIfCancellationRequested();
        progress("Baixando drivers do Windows Update...");
        var dl = session.CreateUpdateDownloader();
        dl.Updates = coll;
        var dlRes = dl.Download();
        ct.ThrowIfCancellationRequested();
        var ready = NewCom("Microsoft.Update.UpdateColl");
        var failed = 0;
        foreach (var d in items)
        {
            dynamic u = d.Update;
            if ((bool)u.IsDownloaded)
                ready.Add(u);
            else
                failed++;
        }
        if ((int)ready.Count == 0)
            return $"O download pelo Windows Update não deu certo (código {(int)dlRes.ResultCode}). Nada foi instalado; tente de novo mais tarde.";
        progress("Instalando... (não desligue o PC)");
        var inst = session.CreateUpdateInstaller();
        inst.Updates = ready;
        var res = inst.Install();
        var code = (int)res.ResultCode; // 2 = sucesso, 3 = sucesso com erros
        var reboot = (bool)res.RebootRequired;
        var r = code is 2 or 3 ? "Instalação concluída." : $"A instalação terminou com o código {code}.";
        if (failed > 0)
            r += failed == 1 ? " 1 driver não baixou e ficou de fora." : $" {failed} drivers não baixaram e ficaram de fora.";
        return r + (reboot ? " Reinicie o PC para terminar." : "");
    }, CancellationToken.None);

    // ---------------- Backup ----------------

    private static readonly TimeSpan BackupTimeout = TimeSpan.FromMinutes(30);

    private static void TryDeleteDir(string dir)
    {
        try { Directory.Delete(dir, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Copia todos os drivers de terceiros para uma pasta (pnputil), para reinstalar depois de formatar.</summary>
    public static async Task<string> BackupAsync(Action<string> progress, CancellationToken ct)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AfsBench-Drivers", DateTime.Now.ToString("yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        var n = 0;
        ToolResult r;
        try
        {
            r = await ExternalTool.RunAsync("pnputil.exe", $"/export-driver * \"{dir}\"", BackupTimeout, ct,
                new ToolOptions(OnLine: line =>
                {
                    if (line.Contains(".inf", StringComparison.OrdinalIgnoreCase))
                        progress($"Copiando drivers... {++n}");
                }));
        }
        catch (OperationCanceledException)
        {
            // Parar encerra o pnputil (ele só copia arquivos; nada do sistema muda) e apaga a cópia pela metade,
            // para ela não aparecer como "última cópia" depois.
            TryDeleteDir(dir);
            throw;
        }
        if (r.TimedOut)
        {
            TryDeleteDir(dir);
            return "A cópia dos drivers demorou demais e foi parada.";
        }
        return BackupResult(dir, r.ExitCode);
    }

    /// <summary>
    /// A frase do fim da cópia. Código de erro do pnputil (0, 3010 "reinicie" e 259 "nada a mais" não são erro): a pasta
    /// ganha "-incompleta" no nome, para não valer como "última cópia". Nada é apagado.
    /// </summary>
    public static string BackupResult(string dir, int exitCode)
    {
        var folders = Directory.GetDirectories(dir).Length;
        var saved = folders == 1 ? "1 driver salvo" : $"{folders} drivers salvos";
        if (exitCode is 0 or 259 or 3010)
            return folders > 0 ? $"{saved} em {dir}" : "Nada foi copiado.";
        try
        {
            Directory.Move(dir, dir + "-incompleta");
            dir += "-incompleta";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return $"A cópia ficou incompleta (o Windows parou com o código {exitCode}): não conte com ela para formatar. {saved} em {dir}";
    }

    /// <summary>A cópia mais recente em Documentos\AfsBench-Drivers (a pasta tem a data no nome). Só leitura; null se nunca copiou.</summary>
    public static BackupInfo? LastBackup()
    {
        try
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AfsBench-Drivers");
            if (!Directory.Exists(root))
                return null;
            foreach (var dir in Directory.GetDirectories(root).OrderByDescending(d => d, StringComparer.Ordinal))
            {
                var count = Directory.GetDirectories(dir).Length;
                if (count > 0 && DateTime.TryParseExact(Path.GetFileName(dir), "yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var when))
                    return new BackupInfo(when, count);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return null;
    }

    [GeneratedRegex(@"RX\s*(\d{3,4})\s*(XTX|XT|GRE|M)?", RegexOptions.IgnoreCase)]
    private static partial Regex AmdModel();

    [GeneratedRegex(@"https://drivers\.amd\.com/drivers/[^""'\s<>\\]*win11[^""'\s<>\\]*\.exe", RegexOptions.IgnoreCase)]
    private static partial Regex AmdWin11Link();

    [GeneratedRegex(@"https://drivers\.amd\.com/drivers/[^""'\s<>\\]*\.exe", RegexOptions.IgnoreCase)]
    private static partial Regex AmdAnyLink();

    [GeneratedRegex(@"edition-([\d.]+)", RegexOptions.IgnoreCase)]
    private static partial Regex AmdEdition();

    [GeneratedRegex(@"(RTX|GTX|GT)\s*(\d{3,4})", RegexOptions.IgnoreCase)]
    private static partial Regex NvidiaModel();

    [GeneratedRegex(@"Laptop|Max-Q|Mobile|Notebook", RegexOptions.IgnoreCase)]
    private static partial Regex NvidiaMobile();

    [GeneratedRegex(@"^NVIDIA\s+", RegexOptions.IgnoreCase)]
    private static partial Regex NvidiaPrefix();
}
