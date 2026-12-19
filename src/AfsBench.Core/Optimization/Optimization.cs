using System.Text.Json.Serialization;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Optimization;

/// <summary>
/// Um ajuste do modo jogo. Regra: <see cref="Capture"/> lê o valor de agora (o que volta no desfazer) antes de
/// <see cref="Apply"/> mudar qualquer coisa, e <see cref="Restore"/> devolve exatamente esse valor.
/// </summary>
public interface ITweak
{
    string Id { get; }
    string Name { get; }
    string Description { get; }
    bool DefaultOn { get; }

    /// <summary>Valor de agora, em texto; é o que fica no diário.</summary>
    string? Capture();

    /// <summary>Aplica o ajuste; devolve null, ou o motivo de ter pulado (sem mudar nada).</summary>
    string? Apply();

    void Restore(string? captured);
}

/// <summary>Programa aberto que dá para fechar durante o modo jogo.</summary>
/// <param name="Path">Executável, para reabrir depois; null quando o Windows não informa.</param>
public sealed record RunningApp(string ProcessName, string Title, string? Path, long MemoryBytes, bool HasWindow, bool Suggested, string Detail);

public sealed record ClosedApp(string ProcessName, string? Path);

/// <summary>Programa aberto que não é recomendado fechar, e por quê.</summary>
public sealed record KeptApp(string Title, string Reason);

public interface IBackgroundApps
{
    IReadOnlyList<RunningApp> List();

    /// <summary>Fecha os escolhidos; devolve os que fecharam de fato (programa com janela que pediu para salvar fica aberto).</summary>
    IReadOnlyList<ClosedApp> Close(IEnumerable<RunningApp> apps);

    /// <summary>Reabre como usuário comum (nunca como administrador).</summary>
    void Reopen(ClosedApp app);

    /// <summary>Programas abertos agora que o modo jogo nunca fecha (a live, lojas, anti-cheat), com o motivo.</summary>
    IReadOnlyList<KeptApp> ProtectedOpen() => [];
}

public sealed record JournalEntry(string TweakId, string? Original);

/// <summary>O que o modo jogo mudou e como voltar. Existe em disco enquanto o modo está ligado.</summary>
public sealed record OptimizationJournal(DateTimeOffset AppliedAt, List<JournalEntry> Tweaks, List<ClosedApp> ClosedApps);

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(OptimizationJournal))]
internal sealed partial class OptimizationJsonContext : JsonSerializerContext;

public sealed class OptimizationJournalStore(AppPaths paths)
{
    public string File => Path.Combine(paths.Root, "otimizacao.json");
    public bool Exists => System.IO.File.Exists(File);
    public OptimizationJournal? Load() => JsonFileStore.TryLoad(File, OptimizationJsonContext.Default.OptimizationJournal);
    public void Save(OptimizationJournal journal) => JsonFileStore.Save(File, journal, OptimizationJsonContext.Default.OptimizationJournal);
    public void Delete() => System.IO.File.Delete(File);
}

/// <summary>Resultado de ligar ou desligar: o que deu certo e os avisos, em frases para a tela.</summary>
public sealed record OptimizationReport(IReadOnlyList<string> Done, IReadOnlyList<string> Warnings);

/// <summary>
/// Liga e desliga o modo jogo. O diário é gravado em disco <b>antes</b> de cada mudança: se o PC travar no meio, a
/// próxima abertura do AfsBench chama <see cref="Restore"/> e volta tudo. Desfazer anda de trás para frente.
/// </summary>
public sealed class OptimizationSession(OptimizationJournalStore store, IReadOnlyList<ITweak> tweaks, IBackgroundApps apps, TimeProvider time)
{
    public IReadOnlyList<ITweak> Tweaks => tweaks;
    public IBackgroundApps Apps => apps;
    public bool IsOn => store.Exists;
    public OptimizationJournal? Current => store.Load();

    // Apply e Restore nunca rodam juntos: fechar o app no meio do Apply espera ele acabar e só então desfaz.
    private readonly object gate = new();

    public OptimizationReport Apply(IEnumerable<string> tweakIds, IEnumerable<RunningApp> toClose)
    {
        lock (gate)
            return ApplyCore(tweakIds, toClose);
    }

    public OptimizationReport Restore()
    {
        lock (gate)
            return RestoreCore();
    }

    private OptimizationReport ApplyCore(IEnumerable<string> tweakIds, IEnumerable<RunningApp> toClose)
    {
        if (IsOn)
            throw new InvalidOperationException("O modo jogo já está ligado.");
        var done = new List<string>();
        var warnings = new List<string>();
        var journal = new OptimizationJournal(time.GetUtcNow(), [], []);
        store.Save(journal);

        var wanted = tweakIds.ToHashSet();
        foreach (var tweak in tweaks.Where(t => wanted.Contains(t.Id)))
        {
            try
            {
                journal.Tweaks.Add(new JournalEntry(tweak.Id, tweak.Capture()));
                store.Save(journal);
                if (tweak.Apply() is { } skipped)
                    warnings.Add($"{tweak.Name}: {skipped}");
                else
                    done.Add(tweak.Name);
            }
            catch (Exception ex)
            {
                warnings.Add($"{tweak.Name}: não deu para aplicar ({ex.Message}).");
            }
        }

        var list = toClose.ToList();
        if (list.Count > 0)
        {
            // A lista vai para o diário ANTES de fechar: um erro no meio não deixa programa fechado sem anotação.
            journal.ClosedApps.AddRange(list.Select(a => new ClosedApp(a.ProcessName, a.Path)));
            store.Save(journal);
            IReadOnlyList<ClosedApp> closed;
            try
            {
                closed = apps.Close(list);
            }
            catch (Exception ex)
            {
                warnings.Add($"Não deu para fechar todos os programas ({ex.Message}). Ao desligar o modo jogo, a lista é reaberta.");
                return new OptimizationReport(done, warnings);
            }
            journal.ClosedApps.Clear();
            journal.ClosedApps.AddRange(closed);
            store.Save(journal);
            if (closed.Count > 0)
                done.Add($"Fechados: {string.Join(", ", closed.Select(c => c.ProcessName))}");
            foreach (var left in list.Where(a => closed.All(c => !c.ProcessName.Equals(a.ProcessName, StringComparison.OrdinalIgnoreCase))))
                warnings.Add($"{left.Title} não fechou (pode estar pedindo para salvar algo).");
        }
        return new OptimizationReport(done, warnings);
    }

    /// <summary>Desfaz tudo o que está no diário e apaga o diário. Sem diário, não faz nada.</summary>
    private OptimizationReport RestoreCore()
    {
        if (!IsOn)
            return new OptimizationReport([], []);
        var done = new List<string>();
        var warnings = new List<string>();
        var journal = store.Load();
        if (journal is null)
        {
            // Diário ilegível: não há como saber o original. Apaga para não ficar preso no "ligado".
            store.Delete();
            return new OptimizationReport([], ["O registro do modo jogo estava danificado; nada foi desfeito."]);
        }
        var failed = new List<JournalEntry>();
        foreach (var entry in Enumerable.Reverse(journal.Tweaks))
        {
            var tweak = tweaks.FirstOrDefault(t => t.Id == entry.TweakId);
            if (tweak is null)
            {
                // Diário de uma versão mais nova: guarda o valor original em vez de apagar.
                failed.Insert(0, entry);
                warnings.Add($"Ajuste \"{entry.TweakId}\" não existe nesta versão: atualize o AfsBench para desfazer.");
                continue;
            }
            try
            {
                tweak.Restore(entry.Original);
                done.Add(tweak.Name);
            }
            catch (Exception ex)
            {
                failed.Insert(0, entry);
                warnings.Add($"{tweak.Name}: não deu para voltar ({ex.Message}).");
            }
        }
        foreach (var app in journal.ClosedApps)
        {
            if (app.Path is null)
                continue;
            try
            {
                apps.Reopen(app);
                done.Add($"Reaberto: {app.ProcessName}");
            }
            catch (Exception ex)
            {
                warnings.Add($"{app.ProcessName}: não deu para reabrir ({ex.Message}).");
            }
        }
        if (failed.Count > 0)
        {
            // O que não voltou continua anotado (só isso): o modo jogo segue "ligado" e desligar de novo tenta outra vez,
            // em vez de perder para sempre o valor original.
            store.Save(journal with { Tweaks = failed, ClosedApps = [] });
            warnings.Add("O que não voltou continua anotado: desligue o modo jogo de novo (ou reinicie o PC e tente) para tentar outra vez.");
        }
        else
            store.Delete();
        return new OptimizationReport(done, warnings);
    }
}

/// <summary>Quem nunca é fechado, e quem é sugerido para fechar (com o motivo, para a tela).</summary>
public static class BackgroundAppRules
{
    private static readonly (string Reason, string[] Names)[] Groups =
    [
        ("Parte do Windows: fechar pode travar a tela, o som ou o PC.",
        [
            "System", "Idle", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "svchost", "dwm",
            "explorer", "fontdrvhost", "sihost", "ctfmon", "taskhostw", "RuntimeBroker", "StartMenuExperienceHost",
            "ShellExperienceHost", "SearchHost", "SearchIndexer", "TextInputHost", "SecurityHealthService", "SecurityHealthSystray",
            "MsMpEng", "NisSrv", "SgrmBroker", "audiodg", "conhost", "dllhost", "spoolsv", "WmiPrvSE", "LockApp",
            "ApplicationFrameHost", "SystemSettings", "smartscreen", "MemCompression", "Secure System", "WUDFHost", "dasHost",
            "cmd", "powershell", "pwsh", "WindowsTerminal", "OpenConsole",
        ]),
        ("Driver de vídeo e sensores: fechar pode tirar o controle da placa ou a leitura de temperatura.",
            ["nvcontainer", "NVDisplay.Container", "atiesrxx", "atieclxx", "amdfendrsr", "RadeonSoftware", "igfxEM", "PawnIO",
             "NVIDIA Overlay", "NVIDIA app", "NVIDIA Web Helper"]),
        ("O próprio AfsBench.", ["AfsBench"]),
        ("Sua live e o áudio dela: fechar derruba a transmissão, a voz ou a música.",
            ["TikTok LIVE Studio", "TikTokLIVEStudio", "obs64", "obs32", "obs", "Streamlabs OBS", "Streamlabs Desktop", "Discord",
             "Spotify", "VoiceMeeter", "voicemeeter8x64", "voicemeeterpro", "NVIDIA Broadcast"]),
        ("Acesso remoto: fechar corta o controle do PC de longe.", ["HopToDesk", "AnyDesk", "TeamViewer", "RustDesk", "parsecd"]),
        ("Loja, launcher ou anti-cheat: fechar pode derrubar o jogo aberto ou impedir de entrar na partida.",
            ["steam", "steamwebhelper", "steamservice", "EpicGamesLauncher", "EpicWebHelper", "RiotClientServices", "RiotClientUx",
             "RiotClientCrashHandler", "LeagueClient", "LeagueClientUx", "LeagueClientUxRender", "Riot Client", "Battle.net", "Agent",
             "EADesktop", "EABackgroundService", "Ubisoft Connect", "UbisoftConnect", "upc", "GalaxyClient", "XboxPcApp",
             "GameInputRedistService", "gamingservices", "gamingservicesnet", "vgtray", "vgc", "EasyAntiCheat", "EasyAntiCheat_EOS",
             "BEService", "FACEIT", "faceitclient"]),
        ("Peça que vários programas usam para mostrar as telas deles (launchers, Widgets, Teams): fechar quebra esses programas.",
            ["msedgewebview2"]),
        ("Ferramentas de programação (o Claude usa para trabalhar no PC): fechar interrompe o que estiver rodando.",
            ["claude", "dotnet", "node", "python", "pythonw", "bash", "git", "VBCSCompiler", "MSBuild", "Code", "devenv", "serena",
             "ollama", "ollama app"]),
        ("VPN: fechar derruba a conexão protegida no meio da live.", ["Cloudflare WARP", "warp-svc"]),
    ];

    /// <summary>Quem nunca fecha e o motivo (aparece na tela como "não recomendado fechar").</summary>
    public static IReadOnlyDictionary<string, string> ProtectedReasons { get; } =
        Groups.SelectMany(g => g.Names.Select(n => (n, g.Reason))).ToDictionary(x => x.n, x => x.Reason, StringComparer.OrdinalIgnoreCase);

    /// <summary>Windows, o próprio AfsBench, o que segura a live, jogos e acesso remoto. Nunca fecham.</summary>
    public static IReadOnlySet<string> Protected { get; } = new HashSet<string>(ProtectedReasons.Keys, StringComparer.OrdinalIgnoreCase);

    /// <summary>Programas que trabalham em segundo plano e quase nunca fazem falta durante o jogo.</summary>
    public static IReadOnlyDictionary<string, string> Suggested { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["OneDrive"] = "Sincroniza arquivos (usa disco e internet)",
        ["ms-teams"] = "Microsoft Teams",
        ["Teams"] = "Microsoft Teams (clássico)",
        ["Skype"] = "Skype",
        ["PhoneExperienceHost"] = "Vincular ao Celular",
        ["Widgets"] = "Widgets do Windows",
        ["WidgetService"] = "Serviço de Widgets",
        ["AdobeARM"] = "Atualizador da Adobe",
        ["CCXProcess"] = "Adobe Creative Cloud",
        ["Creative Cloud"] = "Adobe Creative Cloud",
        ["GoogleDriveFS"] = "Google Drive",
        ["Dropbox"] = "Dropbox",
        ["OfficeClickToRun"] = "Atualizador do Office",
    };
}
