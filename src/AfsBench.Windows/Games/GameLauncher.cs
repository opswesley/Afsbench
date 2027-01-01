// Adaptado de ResetExplode (MIT): GameLauncher.cs (achar o .exe principal, perfil por jogo, plano de energia, prioridade,
// placa dedicada, otimização de tela cheia e programas auxiliares).
// Mudanças: tudo abre pelo Explorer (o jogo não herda o administrador); argumentos no .exe vão por um atalho .lnk em vez de
// abrir direto; na Steam vão pelo steam://run (o Reset ignorava os argumentos nos jogos da Steam); o plano de energia usa o
// powrprof (sem criar plano novo) e fica marcado num arquivo para voltar mesmo se o AfsBench fechar no meio; os auxiliares
// só recebem o pedido de fechar (sem matar o processo: o OBS pode estar gravando).
using System.Diagnostics;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using AfsBench.Core.Games;
using AfsBench.Core.Storage;
using AfsBench.Windows.Optimization;
using Microsoft.Win32;

namespace AfsBench.Windows.Games;

/// <summary>Resultado do JOGAR: o motivo de não ter aberto (null = abriu) e avisos (ex.: a loja não aceita argumentos).</summary>
public sealed record LaunchOutcome(string? Error, IReadOnlyList<string> Notes);

/// <summary>O que o AfsBench pôs no Windows para um .exe (só isto pode ser tirado depois).</summary>
public sealed record ExeChange(bool Gpu = false, string? GpuBefore = null, bool Fso = false);

[JsonSerializable(typeof(Dictionary<string, ExeChange>))]
internal sealed partial class ExeChangeJsonContext : JsonSerializerContext;

public sealed partial class GameLauncher(string dataRoot, RegistryKey? userRoot = null)
{
    private static readonly string[] IgnoredExe =
        ["unins", "crash", "redist", "vc_", "vcredist", "dxsetup", "dotnet", "easyanticheat", "beservice", "cef", "setup", "uninstall", "launcher_helper", "notification"];

    private const string GpuPrefKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
    private const string CompatKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";

    private RegistryKey User => userRoot ?? Registry.CurrentUser;
    private string Explorer => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    /// <summary>Arquivo com o plano de energia de antes do jogo (para voltar mesmo se o AfsBench fechar no meio).</summary>
    public string PlanMarker => Path.Combine(dataRoot, "plano-energia-original.txt");
    private string ShortcutDir => Path.Combine(dataRoot, "atalhos");

    /// <summary>Abre o jogo como sempre, sem perfil.</summary>
    public static string? Launch(LibraryGame game) => new GameLauncher(Path.GetTempPath()).Launch(game, new LaunchProfile()).Error;

    /// <summary>
    /// Aplica a parte do perfil que vem antes do jogo (plano de energia, placa, tela cheia, auxiliares) e abre o jogo pelo
    /// Explorer: pela loja (link steam://, epic, uplay) ou pelo .exe. O AfsBench roda como administrador e um jogo aberto
    /// direto por ele herdaria isso (atrapalha anti-cheat, overlay da Steam e o arrastar-e-soltar).
    /// </summary>
    public LaunchOutcome Launch(LibraryGame game, LaunchProfile profile)
    {
        var p = profile.Normalize();
        var notes = new List<string>();
        var exe = MainExe(game);
        var fileTarget = game.LaunchUri is { } u && !u.Contains("://") ? u : null;
        var target = game.LaunchUri ?? exe;
        if (target is null)
            return new("não achei o executável do jogo na pasta dele", notes);

        // Sempre, mesmo com o perfil todo desmarcado: desmarcar tem de tirar o que o AfsBench gravou antes no Windows.
        if (exe is not null)
            ApplyExeSettings(exe, p);
        if (p.HighPerfPlan && SwitchPlan() is { } planNote)
            notes.Add(planNote);
        // Auxiliar já aberto antes (o OBS que você abriu): não abre de novo e não é fechado junto com o jogo.
        foreach (var h in p.Helpers.Where(h => File.Exists(h.Path) && !IsRunning(h.Path)))
        {
            Open(h.Path);
            lock (openedHelpers)
                openedHelpers.Add(h.Path);
        }

        var args = LaunchArgs.Build(p, p.Style == "auto" ? GuessStyle(game.InstallDir) : p.Style);
        if (args.Length > 0)
        {
            if (LaunchArgs.SteamRunUri(game.LaunchUri, args) is { } steam)
                target = steam;
            else if ((fileTarget ?? (game.LaunchUri is null ? exe : null)) is { } file && file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                target = Shortcut(game.Name, file, args) ?? target;
            else
                notes.Add((fileTarget is not null ? "este arquivo não é um .exe e não recebe argumentos" : $"a {game.Store} não aceita argumentos de fora")
                          + "; modo de tela, resolução e extras ficam para o menu do jogo");
        }
        Open(target);
        return new(null, notes);
    }

    /// <summary>
    /// Placa dedicada e otimização de tela cheia ficam no registro do usuário só para o .exe do jogo. Desmarcar tira só o
    /// que o próprio AfsBench pôs, anotado em ajustes-exe.json: o que você escolheu no Windows (ou o que não tem anotação)
    /// fica como estava.
    /// </summary>
    public void ApplyExeSettings(string exe, LaunchProfile p)
    {
        const string high = "GpuPreference=2";
        const string noFso = "DISABLEDXMAXIMIZEDWINDOWEDMODE";
        lock (ChangesGate)
        {
            try
            {
                var file = Path.Combine(dataRoot, "ajustes-exe.json");
                var all = new Dictionary<string, ExeChange>(
                    JsonFileStore.TryLoad(file, ExeChangeJsonContext.Default.DictionaryStringExeChange) ?? [], StringComparer.OrdinalIgnoreCase);
                var mine = all.GetValueOrDefault(exe) ?? new ExeChange();
                void Note(ExeChange next)
                {
                    if (next == mine)
                        return;
                    mine = next;
                    if (next == new ExeChange())
                        all.Remove(exe);
                    else
                        all[exe] = next;
                    JsonFileStore.Save(file, all, ExeChangeJsonContext.Default.DictionaryStringExeChange);
                }

                using (var k = User.CreateSubKey(GpuPrefKey))
                {
                    var now = k.GetValue(exe) as string;
                    if (p.GpuHigh)
                    {
                        if (now is null || !now.Split(';').Contains(high))
                        {
                            Note(mine with { Gpu = true, GpuBefore = now });
                            k.SetValue(exe, high + ";", RegistryValueKind.String);
                        }
                    }
                    else if (mine.Gpu)
                    {
                        // Mudado no Windows depois do AfsBench: a escolha nova fica.
                        if (now == high + ";")
                        {
                            if (mine.GpuBefore is { } before)
                                k.SetValue(exe, before, RegistryValueKind.String);
                            else
                                k.DeleteValue(exe, false);
                        }
                        Note(mine with { Gpu = false, GpuBefore = null });
                    }
                }
                using (var k = User.CreateSubKey(CompatKey))
                {
                    var now = k.GetValue(exe) as string;
                    if (p.DisableFso)
                    {
                        if (now is null || !now.Split(' ').Contains(noFso))
                        {
                            Note(mine with { Fso = true });
                            k.SetValue(exe, LaunchArgs.CompatFlags(now, true)!, RegistryValueKind.String);
                        }
                    }
                    else if (mine.Fso)
                    {
                        if (LaunchArgs.CompatFlags(now, false) is { } flags)
                            k.SetValue(exe, flags, RegistryValueKind.String);
                        else
                            k.DeleteValue(exe, false);
                        Note(mine with { Fso = false });
                    }
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
        }
    }

    private static readonly object ChangesGate = new();

    /// <summary>O .exe do jogo: o arquivo adicionado à mão ou o principal da pasta.</summary>
    public static string? MainExe(LibraryGame game) =>
        game.LaunchUri is { } u && !u.Contains("://") && u.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? u
        : game.LaunchUri is { } f && !f.Contains("://") ? null
        : FindMainExe(game.InstallDir, game.Name);

    // ---------------- Plano de energia ----------------

    private static readonly object PlanGate = new();
    private static readonly Guid BalancedPlan = new("381b4222-f694-41f0-9685-ff5bb260df2e");

    /// <summary>
    /// Para qual plano voltar: o anotado; com a marca estragada, o Equilibrado, mas só se o Alto desempenho ainda está
    /// ligado. Null = não mexe.
    /// </summary>
    public static Guid? PlanToRestore(string markerText, Guid? current) =>
        ParsePlan(markerText) ?? (current == PowerPlanTweak.HighPerformance ? BalancedPlan : null);

    /// <summary>Liga o Alto desempenho e marca o plano de antes. Devolve um aviso se não deu.</summary>
    private string? SwitchPlan()
    {
        lock (PlanGate)
            return SwitchPlanLocked();
    }

    private string? SwitchPlanLocked()
    {
        var plan = new PowerPlanTweak();
        try
        {
            var before = plan.Capture();
            if (before is null || Guid.Parse(before) == PowerPlanTweak.HighPerformance)
                return null; // já estava em Alto desempenho: nada a voltar
            // Já marcado (outro jogo aberto antes): fica o plano original, não o Alto desempenho.
            if (!File.Exists(PlanMarker) || ParsePlan(File.ReadAllText(PlanMarker)) is null)
            {
                Directory.CreateDirectory(dataRoot);
                File.WriteAllText(PlanMarker, before);
            }
            return plan.Apply();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or FormatException)
        {
            return "não deu para trocar o plano de energia: " + ex.Message;
        }
    }

    /// <summary>Volta ao plano de energia de antes do jogo, se ele foi trocado (também ao abrir e ao fechar o AfsBench).</summary>
    public void RestorePlanIfMarked()
    {
        lock (PlanGate)
            RestorePlanLocked();
    }

    private void RestorePlanLocked()
    {
        try
        {
            if (!File.Exists(PlanMarker))
                return;
            var plan = new PowerPlanTweak();
            var current = Guid.TryParse(plan.Capture(), out var now) ? now : (Guid?)null;
            if (PlanToRestore(File.ReadAllText(PlanMarker), current) is { } guid)
                plan.Restore(guid.ToString());
            File.Delete(PlanMarker);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException) { }
    }

    /// <summary>O arquivo de marca é lido de volta: só um GUID, nada mais.</summary>
    public static Guid? ParsePlan(string text) => Guid.TryParseExact(text.Trim(), "D", out var g) ? g : null;

    // ---------------- Depois de abrir ----------------

    // Auxiliares que o próprio AfsBench abriu (só esses fecham junto com o jogo) e jogos abertos pelo JOGAR agora.
    private readonly HashSet<string> openedHelpers = new(StringComparer.OrdinalIgnoreCase);
    private int watching;

    /// <summary>
    /// Espera o processo do jogo aparecer (até 3 min), põe a prioridade e acompanha até fechar. Ao fechar volta o plano de
    /// energia (só quando não há outro jogo aberto pelo JOGAR) e pede para fechar os auxiliares que o AfsBench abriu.
    /// Jogo que não apareceu: os ajustes ficam até fechar o AfsBench.
    /// </summary>
    public async Task WatchAsync(LibraryGame game, LaunchProfile profile, Action<string> status, CancellationToken ct)
    {
        var p = profile.Normalize();
        var exe = MainExe(game);
        Interlocked.Increment(ref watching);
        var restore = false;
        try
        {
            Process? proc = null;
            var names = await Task.Run(() => InstallNames(game.InstallDir, exe), ct);
            for (var i = 0; i < 120 && proc is null; i++)
            {
                await Task.Delay(1500, ct);
                // O launcher pode criar o .exe do jogo depois: a lista é refeita de tempos em tempos.
                if (i > 0 && i % 20 == 0)
                    names = await Task.Run(() => InstallNames(game.InstallDir, exe), ct);
                proc = FindGameProcess(game.InstallDir, exe, names);
            }
            if (proc is null)
            {
                status($"Não vi o {game.Name} abrir (pode ter demorado). O plano de energia volta ao fechar o AfsBench.");
                return;
            }
            while (proc is not null)
            {
                if (p.Priority != "normal")
                {
                    try { proc.PriorityClass = p.Priority == "high" ? ProcessPriorityClass.High : ProcessPriorityClass.AboveNormal; }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
                }
                status($"{game.Name} aberto" + (p.Priority == "normal" ? "." : $", prioridade {(p.Priority == "high" ? "alta" : "acima do normal")}."));
                try { await proc.WaitForExitAsync(ct); }
                catch (InvalidOperationException) { }
                proc.Dispose();
                proc = null;
                // Alguns jogos fecham o launcher e abrem o jogo de verdade: espera mais um pouco.
                for (var i = 0; i < 6 && proc is null; i++)
                {
                    await Task.Delay(1000, ct);
                    proc = FindGameProcess(game.InstallDir, exe, names);
                }
            }
            restore = true;
            CloseHelpers(p);
        }
        catch (OperationCanceledException) { }
        finally
        {
            // Com outro jogo ainda aberto, o plano de energia continua em Alto desempenho até o último fechar.
            var last = Interlocked.Decrement(ref watching) == 0;
            if (restore)
            {
                if (last)
                    RestorePlanIfMarked();
                status($"{game.Name} fechado." + (p.HighPerfPlan ? last ? " O plano de energia voltou ao de antes." : " O plano de energia volta quando o outro jogo fechar." : ""));
            }
        }
    }

    private void CloseHelpers(LaunchProfile p)
    {
        foreach (var h in p.Helpers.Where(h => h.CloseWithGame))
        {
            lock (openedHelpers)
            {
                if (!openedHelpers.Remove(h.Path))
                    continue; // você já tinha aberto antes do jogo: fica aberto
            }
            foreach (var pr in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(h.Path)))
            {
                try
                {
                    if (string.Equals(pr.MainModule?.FileName, h.Path, StringComparison.OrdinalIgnoreCase))
                        pr.CloseMainWindow();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
                finally { pr.Dispose(); }
            }
        }
    }

    /// <summary>O programa (pelo caminho do arquivo) já está aberto?</summary>
    private static bool IsRunning(string path)
    {
        var running = false;
        foreach (var pr in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
        {
            try { running |= string.Equals(pr.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            finally { pr.Dispose(); }
        }
        return running;
    }

    /// <summary>Um processo achado na pasta do jogo, para escolher qual é o jogo.</summary>
    public sealed record GameProcessCandidate(string Path, bool IsMainExe, bool HasWindow, long MemoryBytes);

    /// <summary>
    /// Qual dos processos da pasta é o jogo: o .exe principal; senão os que não são auxiliares (crash reporter, anti-cheat,
    /// instalador), com janela primeiro e depois o que usa mais memória. Antes pegava o primeiro da pasta, que podia ser
    /// um auxiliar do launcher que fecha logo e encerrava a observação antes da hora. -1 = nenhum serve.
    /// </summary>
    public static int PickGameProcess(IReadOnlyList<GameProcessCandidate> candidates)
    {
        var best = -1;
        for (var i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            if (c.IsMainExe)
                return i;
            if (IgnoredExe.Any(x => System.IO.Path.GetFileName(c.Path).Contains(x, StringComparison.OrdinalIgnoreCase)))
                continue;
            if (best < 0 || (c.HasWindow, c.MemoryBytes).CompareTo((candidates[best].HasWindow, candidates[best].MemoryBytes)) > 0)
                best = i;
        }
        return best;
    }

    /// <summary>
    /// Nomes de processo (sem ".exe") que podem ser o jogo: o .exe principal e todos os .exe achados na pasta de
    /// instalação. Comparar por nome antes de abrir o módulo do processo poupa a leitura cara dos outros.
    /// </summary>
    public static HashSet<string> CandidateNames(string? exe, IEnumerable<string> installExePaths)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (exe is not null)
            set.Add(System.IO.Path.GetFileNameWithoutExtension(exe));
        foreach (var p in installExePaths)
            set.Add(System.IO.Path.GetFileNameWithoutExtension(p));
        set.Remove("");
        return set;
    }

    /// <summary>O processo de nome <paramref name="processName"/> vale a leitura do módulo principal?</summary>
    public static bool IsCandidateName(IReadOnlySet<string> names, string processName) => names.Contains(processName);

    // Os .exe da pasta do jogo (até 4 níveis, o suficiente para Binaries\Win64); erro de acesso vira lista menor.
    private static HashSet<string> InstallNames(string dir, string? exe)
    {
        var found = new List<string>();
        try
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true };
            foreach (var f in Directory.EnumerateFiles(dir, "*.exe", options))
            {
                found.Add(f);
                if (found.Count >= 2000)
                    break;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        return CandidateNames(exe, found);
    }

    private static Process? FindGameProcess(string dir, string? exe, IReadOnlySet<string> names)
    {
        var prefix = dir.TrimEnd('\\') + "\\";
        var procs = new List<Process>();
        var candidates = new List<GameProcessCandidate>();
        foreach (var pr in Process.GetProcesses())
        {
            try
            {
                // Só abre o módulo principal (caro) de quem tem nome de .exe do jogo; o resto é descartado pelo nome.
                if (!IsCandidateName(names, pr.ProcessName))
                {
                    pr.Dispose();
                    continue;
                }
                if (pr.MainModule?.FileName is { } path
                    && ((exe is not null && path.Equals(exe, StringComparison.OrdinalIgnoreCase))
                        || path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    candidates.Add(new GameProcessCandidate(path, exe is not null && path.Equals(exe, StringComparison.OrdinalIgnoreCase),
                        pr.MainWindowHandle != 0, pr.WorkingSet64));
                    procs.Add(pr);
                    continue;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            pr.Dispose();
        }
        var pick = PickGameProcess(candidates);
        for (var i = 0; i < procs.Count; i++)
            if (i != pick)
                procs[i].Dispose();
        return pick >= 0 ? procs[pick] : null;
    }

    // ---------------- Abrir ----------------

    private void Open(string target) =>
        Process.Start(new ProcessStartInfo(Explorer) { ArgumentList = { target }, UseShellExecute = false })?.Dispose();

    /// <summary>
    /// Atalho .lnk com os argumentos, na pasta do AfsBench: o Explorer abre o atalho como usuário comum. (O Explorer não
    /// passa argumentos para um .exe aberto direto por ele.) Null se o Windows não criou o atalho.
    /// </summary>
    private string? Shortcut(string name, string exe, string args)
    {
        try
        {
            Directory.CreateDirectory(ShortcutDir);
            // Nome do jogo + um pedaço fixo do caminho do .exe: jogos de nomes parecidos ("Jogo: X" e "Jogo X") não dividem o atalho.
            var lnk = Path.Combine(ShortcutDir, $"{SafeFileName(name)}_{PathTag(exe)}.lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException())!;
            dynamic s = shell.CreateShortcut(lnk);
            s.TargetPath = exe;
            s.Arguments = args;
            s.WorkingDirectory = Path.GetDirectoryName(exe) ?? "";
            s.Save();
            return File.Exists(lnk) ? lnk : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }

    /// <summary>8 letras fixas tiradas do caminho do arquivo (sempre as mesmas para o mesmo .exe).</summary>
    public static string PathTag(string path) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path.ToUpperInvariant())))[..8].ToLowerInvariant();

    public static string SafeFileName(string name)
    {
        var s = NotSafe().Replace(name, "_").Trim('_', '.', ' ');
        return s.Length == 0 ? "jogo" : s.Length > 60 ? s[..60] : s;
    }

    /// <summary>Engine pela pasta do jogo (olha só os primeiros níveis).</summary>
    public static string GuessStyle(string dir)
    {
        try
        {
            if (!Directory.Exists(dir))
                return "generic";
            var files = new DirectoryInfo(dir)
                .EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true })
                .Take(3000)
                .Select(f => Path.GetRelativePath(dir, f.FullName));
            return LaunchArgs.GuessStyle(files);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return "generic"; }
    }

    /// <summary>O .exe principal na pasta do jogo: nome parecido com o do jogo; senão, o maior. Pode errar.</summary>
    public static string? FindMainExe(string dir, string gameName)
    {
        try
        {
            if (!Directory.Exists(dir))
                return null;
            var exes = new DirectoryInfo(dir)
                .EnumerateFiles("*.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true })
                .Where(f => !IgnoredExe.Any(i => f.Name.Contains(i, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (exes.Count == 0)
                return null;
            var norm = NotAlnum().Replace(gameName.ToLowerInvariant(), "");
            var match = exes.Where(f =>
                {
                    var n = NotAlnum().Replace(Path.GetFileNameWithoutExtension(f.Name).ToLowerInvariant(), "");
                    return n.Length >= 3 && (norm.Contains(n) || n.Contains(norm));
                })
                .OrderByDescending(f => f.Length)
                .FirstOrDefault();
            return (match ?? exes.OrderByDescending(f => f.Length).First()).FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    [GeneratedRegex("[^a-z0-9]")]
    private static partial Regex NotAlnum();

    [GeneratedRegex(@"[^A-Za-z0-9 _\-]")]
    private static partial Regex NotSafe();
}
