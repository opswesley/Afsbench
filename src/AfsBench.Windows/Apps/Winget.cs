// Adaptado de ResetExplode (MIT): AppInstaller.cs (catálogo pós-formatação, "já instalado" pelo registro e instalação
// silenciosa pelo winget). Novo aqui: a lista de atualizações (winget upgrade) e o leitor da tabela do winget.
using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace AfsBench.Windows.Apps;

/// <summary>Programa do catálogo "essenciais depois de formatar".</summary>
/// <param name="DisplayPrefix">Começo do nome em "Aplicativos instalados", para saber se já está no PC (nomes alternativos separados por |; com "=" na frente, o nome tem de ser igual).</param>
/// <param name="IconKey">Nome do PNG 64x64 em Assets/AppIcons (Simple Icons, CC0); sem ele, a tela mostra a letra inicial colorida.</param>
public sealed record CatalogApp(string Name, string Description, string WingetId, string DisplayPrefix, bool PreSelect = false, string Category = "Outros", string? IconKey = null);

/// <summary>Um resultado da busca no winget.</summary>
public sealed record WingetPackage(string Name, string Id, string Version);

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
        new("Steam", "Loja e biblioteca de jogos da Valve.", "Valve.Steam", "Steam", true, "Jogos", "steam"),
        new("Epic Games Launcher", "Loja da Epic (Fortnite e jogos grátis toda semana).", "EpicGames.EpicGamesLauncher", "Epic Games Launcher", false, "Jogos", "epicgames"),
        new("EA app", "Loja da EA (FC, Battlefield, The Sims).", "ElectronicArts.EADesktop", "EA app", false, "Jogos", "ea"),
        new("Ubisoft Connect", "Loja da Ubisoft.", "Ubisoft.Connect", "Ubisoft Connect", false, "Jogos", "ubisoft"),
        new("GOG Galaxy", "Loja da GOG (jogos sem DRM).", "GOG.Galaxy", "GOG GALAXY", false, "Jogos", "gogdotcom"),
        new("Battle.net", "Loja da Blizzard (CoD, Overwatch, WoW).", "Blizzard.BattleNet", "Battle.net", false, "Jogos", "battledotnet"),
        new("Playnite", "Junta todas as lojas numa biblioteca só.", "Playnite.Playnite", "Playnite", false, "Jogos"),

        new("Visual C++ 2015-2022 (64 bits)", "Peça que quase todo jogo precisa para abrir.", "Microsoft.VCRedist.2015+.x64", "Microsoft Visual C++ 2015-2022 Redistributable (x64)|Microsoft Visual C++ v14 Redistributable (x64)|Microsoft Visual C++ 2022 X64 Minimum Runtime", true, "Para os jogos abrirem", "cplusplus"),
        new("Visual C++ 2015-2022 (32 bits)", "A mesma peça para jogos e programas de 32 bits.", "Microsoft.VCRedist.2015+.x86", "Microsoft Visual C++ 2015-2022 Redistributable (x86)|Microsoft Visual C++ v14 Redistributable (x86)|Microsoft Visual C++ 2022 X86 Minimum Runtime", true, "Para os jogos abrirem", "cplusplus"),
        new("DirectX (runtime antigo)", "Arquivos do DirectX 9 a 11 que jogos antigos pedem.", "Microsoft.DirectX", "DirectX", true, "Para os jogos abrirem"),
        new(".NET Desktop Runtime 8", "Programas feitos em .NET (vários mods e launchers).", "Microsoft.DotNet.DesktopRuntime.8", "Microsoft Windows Desktop Runtime - 8", false, "Para os jogos abrirem", "dotnet"),
        new("Java 21 (Temurin)", "Para Minecraft por launchers de fora e programas em Java.", "EclipseAdoptium.Temurin.21.JRE", "Eclipse Temurin JRE with Hotspot 21", false, "Para os jogos abrirem", "openjdk"),

        new("Google Chrome", "Navegador do Google.", "Google.Chrome", "Google Chrome", true, "Navegador", "googlechrome"),
        new("Firefox", "Navegador da Mozilla.", "Mozilla.Firefox", "Mozilla Firefox", false, "Navegador", "firefoxbrowser"),
        new("Firefox Developer Edition", "Firefox com as ferramentas para quem faz sites.", "Mozilla.Firefox.DeveloperEdition", "Firefox Developer Edition", false, "Navegador", "firefoxbrowser"),
        new("Brave", "Navegador que bloqueia propaganda.", "Brave.Brave", "Brave", false, "Navegador", "brave"),
        new("Opera GX", "Navegador com limite de RAM e de CPU.", "Opera.OperaGX", "Opera GX", false, "Navegador", "operagx"),

        new("Discord", "Chat de voz e texto para jogar com os amigos.", "Discord.Discord", "Discord", true, "Conversa", "discord"),
        new("Telegram", "Mensagens (versão do PC).", "Telegram.TelegramDesktop", "Telegram Desktop", false, "Conversa", "telegram"),
        new("WhatsApp", "Mensagens e ligações (versão do PC, da Microsoft Store).", "9NKSQGP7F2NH", "WhatsApp", false, "Conversa", "whatsapp"),
        new("Zoom", "Chamadas de vídeo.", "Zoom.Zoom", "Zoom", false, "Conversa", "zoom"),
        new("TeamSpeak", "Voz para jogar em grupo.", "TeamSpeakSystems.TeamSpeakClient", "TeamSpeak", false, "Conversa", "teamspeak"),

        new("OBS Studio", "Gravar e transmitir a tela (live).", "OBSProject.OBSStudio", "OBS Studio", false, "Live e vídeo", "obsstudio"),
        new("Streamlabs Desktop", "Live com alertas e temas prontos.", "Streamlabs.Streamlabs", "Streamlabs", false, "Live e vídeo", "streamlabs"),
        new("VLC", "Player de vídeo e música que abre qualquer formato.", "VideoLAN.VLC", "VLC media player", true, "Live e vídeo", "vlcmediaplayer"),
        new("HandBrake", "Converter e diminuir vídeos.", "HandBrake.HandBrake", "HandBrake", false, "Live e vídeo"),
        new("Audacity", "Editar áudio.", "Audacity.Audacity", "Audacity", false, "Live e vídeo", "audacity"),
        new("ShareX", "Print e gravação de tela com atalhos.", "ShareX.ShareX", "ShareX", false, "Live e vídeo", "sharex"),
        new("Lightshot", "Captura de tela rápida com a tecla Print Screen.", "Skillbrains.Lightshot", "Lightshot", false, "Live e vídeo"),
        new("Spotify", "Música. Pode recusar instalar com o AfsBench como administrador; aí instale pela loja.", "Spotify.Spotify", "Spotify", false, "Live e vídeo", "spotify"),

        new("7-Zip", "Compactador gratuito (zip, rar, 7z).", "7zip.7zip", "7-Zip", true, "Arquivos", "7zip"),
        new("WinRAR", "Compactador clássico (pago depois do teste). Escolha ele ou o 7-Zip.", "RARLab.WinRAR", "WinRAR", false, "Arquivos"),
        new("qBittorrent", "Baixar torrents, sem propaganda.", "qBittorrent.qBittorrent", "qBittorrent", false, "Arquivos", "qbittorrent"),
        new("Everything", "Acha qualquer arquivo do PC na hora.", "voidtools.Everything", "Everything", false, "Arquivos"),
        new("Adobe Acrobat Reader", "Abrir PDF.", "Adobe.Acrobat.Reader.64-bit", "Adobe Acrobat", false, "Arquivos"),
        new("SumatraPDF", "Leitor de PDF leve.", "SumatraPDF.SumatraPDF", "SumatraPDF", false, "Arquivos"),
        new("LibreOffice", "Office grátis (texto, planilha, apresentação).", "TheDocumentFoundation.LibreOffice", "LibreOffice", false, "Arquivos", "libreoffice"),

        new("Visual Studio Code", "Editor de código leve, com extensões.", "Microsoft.VisualStudioCode", "Microsoft Visual Studio Code", false, "Dev"),
        new("Visual Studio Community", "Ambiente completo da Microsoft (C#, C++), grátis para uso pessoal.", "Microsoft.VisualStudio.2022.Community", "Visual Studio Community", false, "Dev"),
        new("Git", "Controle de versão do código.", "Git.Git", "=Git", false, "Dev", "git"),
        new("GitHub Desktop", "Usar o GitHub sem linha de comando.", "GitHub.GitHubDesktop", "GitHub Desktop", false, "Dev", "github"),
        new("GitHub CLI", "O GitHub pelo terminal (comando gh).", "GitHub.cli", "GitHub CLI", false, "Dev", "github"),
        new("Node.js LTS", "JavaScript fora do navegador (versão de suporte longo).", "OpenJS.NodeJS.LTS", "Node.js", false, "Dev", "nodedotjs"),
        new("Python 3", "Linguagem Python.", "Python.Python.3.13", "Python 3.13", false, "Dev", "python"),
        new(".NET SDK", "Para criar e rodar programas em .NET.", "Microsoft.DotNet.SDK.10", "Microsoft .NET SDK 10", false, "Dev", "dotnet"),
        new("Java JDK (Temurin)", "Kit para programar em Java (versão 21).", "EclipseAdoptium.Temurin.21.JDK", "Eclipse Temurin JDK with Hotspot 21", false, "Dev", "openjdk"),
        new("Windows Terminal", "Terminal moderno com abas.", "Microsoft.WindowsTerminal", "Windows Terminal", false, "Dev"),
        new("PowerShell 7", "A versão nova do PowerShell.", "Microsoft.PowerShell", "PowerShell 7", false, "Dev"),
        new("Docker Desktop", "Roda programas em contêineres.", "Docker.DockerDesktop", "Docker Desktop", false, "Dev", "docker"),
        new("WSL (Ubuntu)", "Linux dentro do Windows (o WSL precisa estar ligado).", "Canonical.Ubuntu.2404", "Ubuntu", false, "Dev", "ubuntu"),
        new("Postman", "Testar APIs.", "Postman.Postman", "Postman", false, "Dev", "postman"),
        new("DBeaver (banco de dados)", "Abre e mexe em vários tipos de banco de dados.", "DBeaver.DBeaver.Community", "DBeaver", false, "Dev", "dbeaver"),
        new("HeidiSQL", "Cliente leve para MySQL, MariaDB e outros.", "HeidiSQL.HeidiSQL", "HeidiSQL", false, "Dev"),
        new("WinSCP (enviar arquivos)", "Envia e baixa arquivos de um servidor (SFTP).", "WinSCP.WinSCP", "WinSCP", false, "Dev"),
        new("PuTTY", "Acesso remoto por SSH.", "PuTTY.PuTTY", "PuTTY", false, "Dev"),
        new("Sublime Text", "Editor de texto rápido.", "SublimeHQ.SublimeText.4", "Sublime Text", false, "Dev", "sublimetext"),
        new("JetBrains Toolbox", "Instala e atualiza os programas da JetBrains.", "JetBrains.Toolbox", "JetBrains Toolbox", false, "Dev", "jetbrains"),

        new("Rufus (pendrive de boot)", "Grava o Windows ou outro ISO num pendrive que dá boot.", "Rufus.Rufus", "Rufus", false, "Antes e depois de formatar"),
        new("Ventoy (vários ISOs num pendrive)", "Põe vários ISOs num pendrive e escolhe um ao ligar.", "Ventoy.Ventoy", "Ventoy", false, "Antes e depois de formatar"),
        new("DDU (limpar o driver de vídeo)", "Tira o driver de vídeo por completo antes de trocar de placa.", "Wagnardsoft.DisplayDriverUninstaller", "Display Driver Uninstaller", false, "Antes e depois de formatar", "nvidia"),
        new("Malwarebytes (segunda opinião)", "Segunda opinião contra vírus.", "Malwarebytes.Malwarebytes", "Malwarebytes", false, "Antes e depois de formatar", "malwarebytes"),
        new("Snappy Driver Installer", "Acha e instala os drivers que faltam.", "GlennDelahoy.SnappyDriverInstallerOrigin", "Snappy Driver Installer", false, "Antes e depois de formatar"),

        new("Notepad++", "Bloco de notas turbinado.", "Notepad++.Notepad++", "Notepad++", false, "Ferramentas", "notepadplusplus"),
        new("PowerToys", "Atalhos e ferramentas extras da Microsoft.", "Microsoft.PowerToys", "PowerToys", false, "Ferramentas"),
        new("AnyDesk", "Acesso remoto (ajudar ou ser ajudado).", "AnyDesk.AnyDesk", "AnyDesk", false, "Ferramentas", "anydesk"),
        new("Bitwarden", "Gerenciador de senhas.", "Bitwarden.Bitwarden", "Bitwarden", false, "Ferramentas", "bitwarden"),
        new("Revo Uninstaller", "Desinstala tirando os restos.", "RevoUninstaller.RevoUninstaller", "Revo Uninstaller", false, "Ferramentas"),
        new("CPU-Z", "Detalhes do processador, placa-mãe e memória.", "CPUID.CPU-Z", "CPUID CPU-Z", false, "Ferramentas"),
        new("GPU-Z", "Detalhes da placa de vídeo.", "TechPowerUp.GPU-Z", "TechPowerUp GPU-Z", false, "Ferramentas"),
        new("HWiNFO", "Todos os sensores do PC.", "REALiX.HWiNFO", "HWiNFO", false, "Ferramentas"),
        new("CrystalDiskInfo", "Saúde do HD e do SSD.", "CrystalDewWorld.CrystalDiskInfo", "CrystalDiskInfo", false, "Ferramentas"),
        new("CrystalDiskMark", "Velocidade do HD e do SSD.", "CrystalDewWorld.CrystalDiskMark", "CrystalDiskMark", false, "Ferramentas"),
        new("MSI Afterburner", "Overlay e curva da ventoinha da placa de vídeo.", "Guru3D.Afterburner", "MSI Afterburner", false, "Ferramentas", "msi"),
    ];

    /// <summary>O winget.exe da pasta protegida do Windows (nunca o atalho da pasta do usuário).</summary>
    public static string? ExePath => WingetLocator.Located;

    public static bool Available => ExePath is not null;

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
        app.DisplayPrefix.Split('|').Any(prefix => prefix.StartsWith('=')
            ? installed.Contains(prefix[1..])
            : installed.Any(n => n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Arquivo do ícone de cada programa instalado (campo DisplayIcon do registro, sem o ",0" do fim), pelo nome em
    /// "Aplicativos instalados". Só leitura; o ícone em si é lido do .exe por quem chama.
    /// </summary>
    public static Dictionary<string, string> InstalledIconFiles()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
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
                    if (k?.GetValue("DisplayName") is string n && k.GetValue("DisplayIcon") is string raw && IconFileOf(raw) is { } file)
                        map.TryAdd(n.Trim(), file);
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
        }
        return map;
    }

    /// <summary>Tira as aspas e o ",0" do campo DisplayIcon; só aceita um .exe que existe.</summary>
    public static string? IconFileOf(string displayIcon)
    {
        var s = displayIcon.Trim();
        if (s.StartsWith('"'))
        {
            var end = s.IndexOf('"', 1);
            s = end > 0 ? s[1..end] : s[1..];
        }
        else if (s.LastIndexOf(',') is var comma and > 1 && int.TryParse(s[(comma + 1)..], out _))
            s = s[..comma];
        try { return s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.IsPathRooted(s) && File.Exists(s) ? s : null; }
        catch (ArgumentException) { return null; }
    }

    /// <summary>Instala ou atualiza um programa em silêncio. (ok, frase curta para a tela).</summary>
    public static async Task<(bool Ok, string Message)> InstallAsync(string id, CancellationToken ct, bool upgrade = false)
    {
        // O ID pode vir da busca (saída do winget): só letras, números e . _ + - entram na linha de comando.
        if (!SafeId(id))
            return (false, "ID de pacote estranho, não instalei.");
        var (code, output) = await RunAsync(
            $"{(upgrade ? "upgrade" : "install")} --id {id} -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity", ct, installs: true);
        return code switch
        {
            0 => (true, upgrade ? "Atualizado." : "Instalado."),
            TimedOut => (false, output),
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

    public static bool SafeId(string id) => id.Length is > 0 and <= 128 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '+' or '-');

    /// <summary>Procura programas no catálogo do winget (só consulta, não instala).</summary>
    public static async Task<IReadOnlyList<WingetPackage>> SearchAsync(string query, CancellationToken ct)
    {
        var q = new string(query.Where(c => !char.IsControl(c) && c != '"').ToArray()).Trim();
        if (q.Length < 2)
            return [];
        var (_, output) = await RunAsync($"search \"{q}\" --accept-source-agreements --disable-interactivity", ct);
        return ParseSearchTable(output);
    }

    /// <summary>Tabela do "winget search": Nome, ID, Versão (e Correspondência e Origem, que podem vir vazias).</summary>
    public static IReadOnlyList<WingetPackage> ParseSearchTable(string output) =>
        [.. ParseTable(output, 3).Where(r => SafeId(r[1])).Select(r => new WingetPackage(r[0], r[1], r[2]))];

    /// <summary>
    /// Lê a tabela do "winget upgrade" (em português ou inglês): acha a linha de traços, usa o cabeçalho acima dela para
    /// saber onde começa cada coluna (Nome, ID, Versão, Disponível) e lê as linhas de baixo até a linha de resumo.
    /// </summary>
    public static IReadOnlyList<AppUpdate> ParseUpgradeTable(string output) =>
        [.. ParseTable(output, 4).Where(r => r[3].Length > 0 && r[1].Contains('.')).Select(r => new AppUpdate(r[0], r[1], r[2], r[3]))];

    /// <summary>Linhas da tabela do winget, com as colunas já cortadas pelo cabeçalho (pelo menos <paramref name="minCols"/> colunas).</summary>
    private static List<string[]> ParseTable(string output, int minCols)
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
        if (cols.Count < minCols)
            return [];
        var list = new List<string[]>();
        foreach (var raw in lines.Skip(sep + 1))
        {
            if (raw.Length <= cols[minCols - 1] || raw.StartsWith(' '))
                break; // linha de resumo ("3 atualizações disponíveis") ou fim da tabela
            string Col(int c) => raw.Length <= cols[c] ? "" : (c + 1 < cols.Count ? raw[cols[c]..Math.Min(raw.Length, cols[c + 1])] : raw[cols[c]..]).Trim();
            var row = Enumerable.Range(0, cols.Count).Select(Col).ToArray();
            if (row[1].Length > 0)
                list.Add(row);
        }
        return list;
    }

    /// <summary>Tempo máximo de uma consulta (lista, busca) e de uma instalação pelo winget.</summary>
    public static readonly TimeSpan QueryTimeout = TimeSpan.FromMinutes(3), InstallTimeout = TimeSpan.FromMinutes(30);

    /// <summary>Código devolvido quando o winget passou do tempo e foi encerrado.</summary>
    public const int TimedOut = -2;

    /// <summary>
    /// Roda o winget. Parar ou passar do tempo encerra o winget; numa instalação, só ele: o instalador que já começou
    /// termina sozinho, em vez de ser cortado no meio e deixar o programa meio instalado.
    /// </summary>
    private static async Task<(int Code, string Output)> RunAsync(string args, CancellationToken ct, bool installs = false)
    {
        if (ExePath is not { } exe)
            return (-1, "O winget não está neste Windows. Atualize o \"Instalador de Aplicativo\" na Microsoft Store.");
        var psi = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Não foi possível iniciar o winget.");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(installs ? InstallTimeout : QueryTimeout);
        var outTask = p.StandardOutput.ReadToEndAsync(limit.Token);
        var errTask = p.StandardError.ReadToEndAsync(limit.Token);
        try
        {
            await p.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            try { p.Kill(entireProcessTree: !installs); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            ct.ThrowIfCancellationRequested();
            return (TimedOut, installs
                ? "O winget demorou demais e foi parado. Se o instalador já tinha começado, ele termina sozinho."
                : "O winget demorou demais para responder.");
        }
        return (p.ExitCode, await outTask + await errTask);
    }

    /// <summary>Última linha útil da saída (sem as barras de progresso).</summary>
    private static string LastLine(string output) =>
        output.Split('\n', '\r').Select(l => l.Trim())
            .LastOrDefault(l => l.Length > 3 && !l.All(c => "-\\|/█▒ ".Contains(c)) && !l.Contains("KB /") && !l.Contains("MB /")) ?? "";
}
