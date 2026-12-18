namespace AfsBench.Core.Programs;

/// <summary>Um programa que o assistente pode instalar a pedido (lista fechada, cada um com o id oficial do winget).</summary>
public sealed record Installable(string Key, string Name, string About, string Publisher, string WingetId);

public enum ProgramInstallResult { Installed, AlreadyInstalled, WingetMissing, Failed, Cancelled }

/// <summary>Instala um programa da lista pelo winget (o instalador oficial do Windows). Trocado por um falso nos testes.</summary>
public interface IProgramInstaller
{
    /// <summary>O winget existe neste Windows? (Em alguns Windows 10 ele precisa ser instalado pela Microsoft Store.)</summary>
    bool IsAvailable();

    Task<ProgramInstallResult> InstallAsync(string wingetId, CancellationToken ct);
}

/// <summary>
/// Lista fechada dos programas que o assistente instala. Os ids foram conferidos no winget (nome e editor). A IA só escolhe daqui:
/// nada fora da lista é instalado, e a pessoa sempre confirma "é este programa mesmo?" antes.
/// </summary>
public static class Installables
{
    public static readonly IReadOnlyList<Installable> All =
    [
        new("chrome", "Google Chrome", "o navegador da Google", "Google LLC", "Google.Chrome"),
        new("firefox", "Mozilla Firefox", "o navegador da Mozilla", "Mozilla", "Mozilla.Firefox"),
        new("brave", "Brave", "o navegador Brave", "Brave Software Inc", "Brave.Brave"),
        new("7zip", "7-Zip", "o programa de abrir e criar arquivos zip, rar e 7z", "Igor Pavlov", "7zip.7zip"),
        new("vlc", "VLC media player", "o player de vídeo e música", "VideoLAN", "VideoLAN.VLC"),
        new("discord", "Discord", "o aplicativo de voz e conversa", "Discord Inc.", "Discord.Discord"),
        new("steam", "Steam", "a loja e biblioteca de jogos da Valve", "Valve Corporation", "Valve.Steam"),
        new("spotify", "Spotify", "o aplicativo de música", "Spotify AB", "Spotify.Spotify"),
        new("vscode", "Visual Studio Code", "o editor de código da Microsoft", "Microsoft Corporation", "Microsoft.VisualStudioCode"),
        new("notepadpp", "Notepad++", "o editor de texto avançado", "Notepad++ Team", "Notepad++.Notepad++"),
        new("obs", "OBS Studio", "o programa de gravar e transmitir a tela", "OBS Project", "OBSProject.OBSStudio"),
        new("hwinfo", "HWiNFO", "o programa que mostra todos os sensores e dados do PC", "Martin Malik, REALiX s.r.o.", "REALiX.HWiNFO"),
        new("cpuz", "CPU-Z", "o programa que mostra os dados do processador e da memória", "CPUID, Inc.", "CPUID.CPU-Z"),
        new("gpuz", "GPU-Z", "o programa que mostra os dados da placa de vídeo", "TechPowerUp", "TechPowerUp.GPU-Z"),
        new("afterburner", "MSI Afterburner", "o programa de ajustar e monitorar a placa de vídeo", "MSI Co., LTD", "Guru3D.Afterburner"),
        new("crystaldiskinfo", "CrystalDiskInfo", "o programa que mostra a saúde dos discos", "Crystal Dew World", "CrystalDewWorld.CrystalDiskInfo"),
        new("crystaldiskmark", "CrystalDiskMark", "o programa que mede a velocidade dos discos", "Crystal Dew World", "CrystalDewWorld.CrystalDiskMark"),
    ];

    public const string IdPrefix = "instalar_";

    public static Installable? Find(string key) => All.FirstOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    /// <summary>"instalar_chrome" vira o programa da lista; qualquer outro id volta nulo.</summary>
    public static Installable? FromActionId(string actionId) =>
        actionId.StartsWith(IdPrefix, StringComparison.OrdinalIgnoreCase) ? Find(actionId[IdPrefix.Length..]) : null;
}
