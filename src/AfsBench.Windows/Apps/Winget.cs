// Adaptado de ResetExplode (MIT): AppInstaller.cs (catálogo pós-formatação, "já instalado" pelo registro e instalação
// silenciosa pelo winget). Novo aqui: a lista de atualizações (winget upgrade) e o leitor da tabela do winget.
using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace AfsBench.Windows.Apps;

/// <summary>Programa do catálogo "essenciais depois de formatar".</summary>
/// <param name="DisplayPrefix">Começo do nome em "Aplicativos instalados", para saber se já está no PC.</param>
public sealed record CatalogApp(string Name, string Description, string WingetId, string DisplayPrefix, bool PreSelect = true);

/// <summary>Programa instalado com versão nova disponível (uma linha do "winget upgrade").</summary>
public sealed record AppUpdate(string Name, string Id, string Version, string Available);

/// <summary>
/// Instalar e atualizar programas pelo winget, o instalador oficial da Microsoft que já vem no Windows: ele baixa a
/// versão oficial do site do fabricante e confere o hash do instalador. O AfsBench só chama o winget e mostra o resultado.
/// </summary>
public static class Winget
{
    public static IReadOnlyList<CatalogApp> Catalog { get; } =
    [
        new("Steam", "Loja e biblioteca de jogos da Valve.", "Valve.Steam", "Steam"),
        new("Discord", "Chat de voz e texto para jogar com os amigos.", "Discord.Discord", "Discord"),
        new("Google Chrome", "Navegador do Google.", "Google.Chrome", "Google Chrome"),
        new("OBS Studio", "Gravar e transmitir a tela (live).", "OBSProject.OBSStudio", "OBS Studio", PreSelect: false),
        new("7-Zip", "Compactador gratuito (zip, rar, 7z).", "7zip.7zip", "7-Zip"),
        new("WinRAR", "Compactador clássico (pago depois do teste). Escolha ele ou o 7-Zip.", "RARLab.WinRAR", "WinRAR", PreSelect: false),
        new("VLC", "Player de vídeo e música que abre qualquer formato.", "VideoLAN.VLC", "VLC media player"),
        new("Lightshot", "Captura de tela rápida com a tecla Print Screen.", "Skillbrains.Lightshot", "Lightshot", PreSelect: false),
    ];

    public static string ExePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");

    public static bool Available => File.Exists(ExePath);

    /// <summary>Nomes em "Aplicativos instalados" (computador 64 e 32 bits e o usuário atual).</summary>
    public static HashSet<string> InstalledNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        const string path = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32),
                                             (RegistryHive.CurrentUser, RegistryView.Default) })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view).OpenSubKey(path);
                if (root is null)
                    continue;
                foreach (var sub in root.GetSubKeyNames())
                {
                    using var k = root.OpenSubKey(sub);
                    if (k?.GetValue("DisplayName") is string n && !string.IsNullOrWhiteSpace(n))
                        names.Add(n.Trim());
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
        }
        return names;
    }

    public static bool IsInstalled(CatalogApp app, IReadOnlySet<string> installed) =>
        installed.Any(n => n.StartsWith(app.DisplayPrefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>Instala ou atualiza um programa em silêncio. (ok, frase curta para a tela).</summary>
    public static async Task<(bool Ok, string Message)> InstallAsync(string id, CancellationToken ct, bool upgrade = false)
    {
        var (code, output) = await RunAsync(
            $"{(upgrade ? "upgrade" : "install")} --id {id} -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity", ct);
        return code switch
        {
            0 => (true, upgrade ? "Atualizado." : "Instalado."),
            unchecked((int)0x8A15002B) or unchecked((int)0x8A150061) => (true, upgrade ? "Já estava na versão nova." : "Já estava instalado."),
            unchecked((int)0x8A150014) => (false, "Pacote não encontrado no winget."),
            unchecked((int)0x8A150008) => (false, "Falha no download: confira a internet e tente de novo."),
            _ => (false, $"Falhou (código 0x{code:X8}). {LastLine(output)}".Trim()),
        };
    }

    /// <summary>Programas instalados que têm versão nova (só consulta, não muda nada).</summary>
    public static async Task<IReadOnlyList<AppUpdate>> UpdatesAsync(CancellationToken ct)
    {
        var (_, output) = await RunAsync("upgrade --accept-source-agreements --disable-interactivity", ct);
        return ParseUpgradeTable(output);
    }

    /// <summary>
    /// Lê a tabela do "winget upgrade" (em português ou inglês): acha a linha de traços, usa o cabeçalho acima dela para
    /// saber onde começa cada coluna (Nome, ID, Versão, Disponível) e lê as linhas de baixo até a linha de resumo.
    /// </summary>
    public static IReadOnlyList<AppUpdate> ParseUpgradeTable(string output)
    {
        var lines = output.Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).ToList();
        var sep = lines.FindIndex(l => l.Length > 10 && l.All(c => c == '-'));
        if (sep < 1)
            return [];
        var header = lines[sep - 1];
        // O winget às vezes deixa restos da barra de progresso antes do cabeçalho na mesma linha.
        var start = header.LastIndexOf('\r') + 1;
        var cols = new List<int>();
        for (var i = start; i < header.Length; i++)
            if (header[i] != ' ' && (i == start || header[i - 1] == ' '))
                cols.Add(i - start);
        if (cols.Count < 4)
            return [];
        var list = new List<AppUpdate>();
        foreach (var raw in lines.Skip(sep + 1))
        {
            if (raw.Length < cols[3] || raw.StartsWith(' '))
                break; // linha de resumo ("3 atualizações disponíveis") ou fim da tabela
            string Col(int c) => raw.Length <= cols[c] ? "" : (c + 1 < cols.Count ? raw[cols[c]..Math.Min(raw.Length, cols[c + 1])] : raw[cols[c]..]).Trim();
            var (name, id, version, available) = (Col(0), Col(1), Col(2), Col(3));
            if (id.Length == 0 || available.Length == 0 || !id.Contains('.'))
                continue;
            list.Add(new AppUpdate(name, id, version, available));
        }
        return list;
    }

    private static async Task<(int Code, string Output)> RunAsync(string args, CancellationToken ct)
    {
        if (!Available)
            return (-1, "O winget não está neste Windows. Atualize o \"Instalador de Aplicativo\" na Microsoft Store.");
        var psi = new ProcessStartInfo(ExePath, args)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Não foi possível iniciar o winget.");
        var outTask = p.StandardOutput.ReadToEndAsync(ct);
        var errTask = p.StandardError.ReadToEndAsync(ct);
        try
        {
            await p.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); }
            catch (InvalidOperationException) { }
            throw;
        }
        return (p.ExitCode, await outTask + await errTask);
    }

    /// <summary>Última linha útil da saída (sem as barras de progresso).</summary>
    private static string LastLine(string output) =>
        output.Split('\n', '\r').Select(l => l.Trim())
            .LastOrDefault(l => l.Length > 3 && !l.All(c => "-\\|/█▒ ".Contains(c)) && !l.Contains("KB /") && !l.Contains("MB /")) ?? "";
}
