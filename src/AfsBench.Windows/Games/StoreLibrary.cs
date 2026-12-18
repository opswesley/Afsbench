// Adaptado de ResetExplode (MIT): GameLibrary.cs (Steam, Epic, GOG, Ubisoft). Só leitura de arquivos e registro.
using System.Text.Json;
using AfsBench.Core.Games;
using Microsoft.Win32;

namespace AfsBench.Windows.Games;

/// <summary>
/// Jogos instalados pelas lojas, para mostrar o nome de verdade ("ELDEN RING") em vez do executável.
/// Arquivos das lojas são tratados como entrada não confiável: tamanho limitado, nada lança.
/// </summary>
public static class StoreLibrary
{
    private const long MaxFileBytes = 2 * 1024 * 1024;

    public static IReadOnlyList<LibraryGame> Scan()
    {
        var all = new List<LibraryGame>();
        void Try(Func<IEnumerable<LibraryGame>> source)
        {
            try { all.AddRange(source()); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or JsonException or ArgumentException or NotSupportedException) { }
        }
        Try(Steam);
        Try(Epic);
        Try(Gog);
        Try(Ubisoft);
        Try(Minecraft);
        Try(Riot);
        Try(EaRegistry);
        Try(UninstallList);
        return all;
    }

    private static string? ReadSmall(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length <= MaxFileBytes ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static IEnumerable<LibraryGame> Steam()
    {
        if (SteamPath() is not { } steam)
            yield break;
        foreach (var lib in SteamLibraries(steam))
        {
            var apps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(apps))
                continue;
            foreach (var acf in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
            {
                if (ReadSmall(acf) is not { } text || SteamManifest.Read(text) is not { } g)
                    continue;
                // appmanifest_<id>.acf: o id abre o jogo pela Steam (steam://rungameid/<id>).
                var appId = Path.GetFileNameWithoutExtension(acf)["appmanifest_".Length..];
                yield return new LibraryGame(Path.Combine(apps, "common", g.InstallDir), g.Name, "Steam",
                    appId.All(char.IsAsciiDigit) ? $"steam://rungameid/{appId}" : null);
            }
        }
    }

    private static string? SteamPath()
    {
        using var cu = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        using var lm = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
        var p = cu?.GetValue("SteamPath") as string ?? lm?.GetValue("InstallPath") as string;
        if (string.IsNullOrWhiteSpace(p))
            return null;
        try
        {
            p = Path.GetFullPath(p.Replace('/', '\\'));
            return Directory.Exists(p) ? p : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }

    private static List<string> SteamLibraries(string steam)
    {
        var list = new List<string> { steam };
        if (ReadSmall(Path.Combine(steam, "steamapps", "libraryfolders.vdf")) is { } text
            && VdfReader.Parse(text).Child("libraryfolders") is { } root)
        {
            foreach (var raw in LibraryPaths(root))
            {
                try
                {
                    var full = Path.GetFullPath(raw.Replace('/', '\\'));
                    if (Directory.Exists(full) && !list.Contains(full, StringComparer.OrdinalIgnoreCase))
                        list.Add(full);
                }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { }
            }
        }
        return list;
    }

    /// <summary>
    /// Caminhos das bibliotecas do libraryfolders.vdf. Formato novo: blocos "0", "1" com a chave "path". Formato antigo:
    /// "1" "D:\Jogos" direto, sem subchave (chaves não numéricas, como "TimeNextStatsReport", saem).
    /// </summary>
    public static IEnumerable<string> LibraryPaths(VdfNode root)
    {
        foreach (var c in root.Children)
            if (c.Get("path") is { } p && !string.IsNullOrWhiteSpace(p))
                yield return p;
        foreach (var kv in root.Strings)
            if (kv.Key.Length > 0 && kv.Key.All(char.IsAsciiDigit) && !string.IsNullOrWhiteSpace(kv.Value))
                yield return kv.Value;
    }

    private static IEnumerable<LibraryGame> Epic()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!Directory.Exists(dir))
            yield break;
        foreach (var f in Directory.EnumerateFiles(dir, "*.item"))
        {
            if (ReadSmall(f) is not { } text)
                continue;
            LibraryGame? g = null;
            try
            {
                using var doc = JsonDocument.Parse(text);
                string? S(string k) => doc.RootElement.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                if (S("DisplayName") is { } name && S("InstallLocation") is { } loc)
                    g = new LibraryGame(loc, name, "Epic Games", S("AppName") is { } app && app.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
                        ? $"com.epicgames.launcher://apps/{app}?action=launch&silent=true" : null);
            }
            catch (JsonException) { }
            if (g is not null)
                yield return g;
        }
    }

    private static IEnumerable<LibraryGame> Gog()
    {
        using var root = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
        if (root is null)
            yield break;
        foreach (var sub in root.GetSubKeyNames())
        {
            using var k = root.OpenSubKey(sub);
            if (k?.GetValue("gameName") is string name && k.GetValue("path") is string path)
                yield return new LibraryGame(path, name, "GOG");
        }
    }

    /// <summary>
    /// Jogos do Riot Client (VALORANT, League of Legends): cada um anota a pasta em ProgramData\Riot Games\Metadata.
    /// Só os da versão normal (.live, não o servidor de testes). JOGAR abre o .exe do jogo, que chama o Riot Client.
    /// </summary>
    private static IEnumerable<LibraryGame> Riot()
    {
        var meta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games", "Metadata");
        foreach (var (product, name, exe) in new[]
        {
            ("valorant", "VALORANT", "VALORANT.exe"),
            ("league_of_legends", "League of Legends", "LeagueClient.exe"),
        })
        {
            var yaml = ReadSmall(Path.Combine(meta, $"{product}.live", $"{product}.live.product_settings.yaml"));
            if (yaml is null || RiotManifest.InstallPath(yaml) is not { } dir)
                continue;
            var launcher = Path.Combine(dir, exe);
            if (File.Exists(launcher))
                yield return new LibraryGame(dir, name, "Riot Games", launcher);
        }
    }

    /// <summary>
    /// Minecraft pelo launcher oficial (instalador antigo ou o da Microsoft Store) e o Bedrock. Launchers de terceiros
    /// (SKLauncher, TLauncher) não deixam rastro fixo: esses o usuário adiciona à mão.
    /// </summary>
    private static IEnumerable<LibraryGame> Minecraft()
    {
        var hasJava = false;
        foreach (var root in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
        {
            var exe = Path.Combine(Environment.GetFolderPath(root), "Minecraft Launcher", "MinecraftLauncher.exe");
            if (File.Exists(exe))
            {
                yield return new LibraryGame(Path.GetDirectoryName(exe)!, "Minecraft", "Minecraft Launcher", exe);
                hasJava = true;
                break;
            }
        }
        var packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
        foreach (var (folder, name, app) in new[]
        {
            ("Microsoft.4297127D64EC6_8wekyb3d8bbwe", "Minecraft", "Minecraft"),
            ("Microsoft.MinecraftUWP_8wekyb3d8bbwe", "Minecraft Bedrock", "App"),
        })
        {
            if (hasJava && name == "Minecraft")
                continue; // o launcher Java já entrou; o Bedrock é outro jogo e entra sempre
            var dir = Path.Combine(packages, folder);
            if (Directory.Exists(dir))
                yield return new LibraryGame(dir, name, "Microsoft Store", $@"shell:AppsFolder\{folder}!{app}");
        }
    }

    /// <summary>EA app e Origin: cada jogo anota "Install Dir" no registro (EA Games / Electronic Arts).</summary>
    private static IEnumerable<LibraryGame> EaRegistry()
    {
        foreach (var path in new[] { @"SOFTWARE\WOW6432Node\EA Games", @"SOFTWARE\WOW6432Node\Electronic Arts" })
        {
            using var root = Registry.LocalMachine.OpenSubKey(path);
            if (root is null)
                continue;
            foreach (var sub in root.GetSubKeyNames())
            {
                using var k = root.OpenSubKey(sub);
                var dir = (k?.GetValue("Install Dir") as string ?? k?.GetValue("InstallDir") as string)?.Replace('/', '\\').TrimEnd('\\');
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                    continue;
                var name = k?.GetValue("DisplayName") as string;
                yield return new LibraryGame(dir, string.IsNullOrWhiteSpace(name) ? sub : name.Trim(), "EA");
            }
        }
    }

    /// <summary>Battle.net, EA e GOG pela lista "Programas e recursos" do Windows (o editor do jogo identifica a loja).</summary>
    private static IEnumerable<LibraryGame> UninstallList()
    {
        var entries = new List<UninstallEntry>();
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var root = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            if (root is null)
                continue;
            foreach (var sub in root.GetSubKeyNames())
            {
                using var k = root.OpenSubKey(sub);
                if (k?.GetValue("DisplayName") is string name)
                    entries.Add(new UninstallEntry(name, k.GetValue("Publisher") as string, k.GetValue("InstallLocation") as string));
            }
        }
        foreach (var (name, dir, store) in UninstallGames.Pick(entries))
            if (Directory.Exists(dir))
                yield return new LibraryGame(dir, name, store);
    }

    private static IEnumerable<LibraryGame> Ubisoft()
    {
        using var root = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs");
        if (root is null)
            yield break;
        foreach (var sub in root.GetSubKeyNames())
        {
            using var k = root.OpenSubKey(sub);
            if ((k?.GetValue("InstallDir") as string)?.Replace('/', '\\').TrimEnd('\\') is { Length: > 0 } dir)
                yield return new LibraryGame(dir, Path.GetFileName(dir), "Ubisoft Connect",
                    sub.All(char.IsAsciiDigit) ? $"uplay://launch/{sub}/0" : null);
        }
    }
}
