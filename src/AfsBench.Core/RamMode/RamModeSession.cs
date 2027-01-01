using System.Text.Json.Serialization;
using AfsBench.Core.Optimization;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;

namespace AfsBench.Core.RamMode;

/// <summary>Como a tentativa de fechar um programa terminou.</summary>
/// <param name="Closed">Nenhum processo dele sobrou.</param>
/// <param name="Forced">Foi preciso encerrar à força (ele não saiu quando pedimos para fechar).</param>
public sealed record RamCloseOutcome(bool Closed, bool Forced, string? Detail = null);

/// <summary>Processos do PC. A versão de verdade fica em AfsBench.Windows; os testes usam uma falsa.</summary>
public interface IRamProcesses
{
    /// <summary>Sessão do Windows do AfsBench (só os programas dela são mexidos).</summary>
    int CurrentSessionId { get; }

    int OwnProcessId { get; }

    IReadOnlyList<RamProcess> Snapshot();

    /// <summary>Pede para fechar, espera <paramref name="graceWait"/> e encerra o que sobrar (só os processos deste programa).</summary>
    RamCloseOutcome Close(RamCloseTarget target, TimeSpan graceWait);

    /// <summary>Há processo deste programa (mesmo nome e mesmo arquivo) rodando?</summary>
    bool IsRunning(string name, string? path);

    /// <summary>Reabre como usuário comum (nunca como administrador).</summary>
    void Reopen(ClosedApp app);
}

/// <summary>O Explorer do Windows (barra de tarefas e área de trabalho).</summary>
public interface IRamShell
{
    /// <summary>A barra de tarefas (o "shell" do Explorer) está na tela? Janelas de pasta sozinhas não contam.</summary>
    bool IsExplorerRunning();

    /// <summary>Fecha pelo jeito oficial de "Sair do Explorer" (o Windows não o reabre sozinho). true se a barra sumiu.</summary>
    /// <param name="closeAll">
    /// true (ligar o Modo RAM): depois da barra, fecha todo explorer.exe que sobrar, inclusive pastas abertas, e só
    /// diz que deu certo se nenhum ficou. false (Recarregar): pastas abertas ficam.
    /// </param>
    bool ExitExplorer(TimeSpan wait, bool closeAll = false);

    /// <summary>Abre o Explorer como o usuário da sessão, sem administrador. Lança se não conseguir.</summary>
    void StartExplorer();

    /// <summary>O .exe do navegador padrão do Windows; null se não achar.</summary>
    string? DefaultBrowser();

    /// <summary>
    /// Desliga a regra do Windows que reabre o Explorer quando ele é encerrado (AutoRestartShell) e devolve o valor de
    /// antes (null = não existia). Sem isso, encerrar o Explorer faz o Windows reabri-lo na hora.
    /// </summary>
    int? HoldAutoRestart();

    /// <summary>Lê o valor atual da regra, sem mudar nada (para anotar antes de mexer).</summary>
    int? ReadAutoRestart();

    /// <summary>Devolve a regra AutoRestartShell ao valor anotado (null = apaga o valor, como era).</summary>
    void RestoreAutoRestart(int? previous);

    /// <summary>Abre uma pasta no Explorador de Arquivos ("shell:Personal" = Documentos), mesmo sem a barra. Lança se não conseguir.</summary>
    void OpenFolder(string shellPath);

    /// <summary>Abre um programa como o usuário da sessão, sem administrador. Lança se não conseguir.</summary>
    void StartAsUser(string exePath);
}

/// <summary>Serviços do Windows.</summary>
public interface IRamServices
{
    /// <summary>Estado de agora; null se o serviço não existe neste Windows.</summary>
    RamServiceState? State(string name);

    /// <summary>Para o serviço (nunca muda o tipo de início). null = parou; senão o motivo.</summary>
    string? Stop(string name);

    /// <summary>Inicia o serviço de novo. null = rodando; senão o motivo.</summary>
    string? Start(string name);
}

/// <summary>Memória do PC.</summary>
public interface IRamMemory
{
    /// <summary>Memória física total e livre agora, em bytes.</summary>
    (long Total, long Available)? Usage();

    /// <summary>Libera a memória em espera. Devolve quanto ficou livre a mais, ou o motivo de não ter dado.</summary>
    (long FreedBytes, string? Error) PurgeStandby();
}

/// <summary>O jogo de agora: o detectado pelo rastreador e o processo da janela em tela cheia no primeiro plano.</summary>
public sealed record RamGameInfo(string? Game, string? ForegroundFullscreen);

/// <summary>O que o Modo RAM mudou e como voltar. Existe em disco enquanto o modo está ligado. Separado do diário do modo jogo.</summary>
public sealed class RamModeJournal
{
    public DateTimeOffset StartedAt { get; set; }
    public long BaselineAvailableBytes { get; set; }
    public bool ClosedExplorer { get; set; }

    /// <summary>A regra AutoRestartShell foi desligada pelo modo (e o valor de antes, para devolver).</summary>
    public bool AutoRestartHeld { get; set; }
    public int? AutoRestartShell { get; set; }
    public List<string> StoppedServices { get; set; } = [];
    public List<ClosedApp> ClosedApps { get; set; } = [];
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(RamModeJournal))]
internal sealed partial class RamModeJsonContext : JsonSerializerContext;

public sealed class RamModeJournalStore(AppPaths paths)
{
    public string File => Path.Combine(paths.Root, "modo-ram.json");
    public bool Exists => System.IO.File.Exists(File);
    public RamModeJournal? Load() => JsonFileStore.TryLoad(File, RamModeJsonContext.Default.RamModeJournal);
    public void Save(RamModeJournal journal) => JsonFileStore.Save(File, journal, RamModeJsonContext.Default.RamModeJournal);
    public void Delete() => System.IO.File.Delete(File);

    // A regra que reabre o Explorer quando não deu para devolver: fica num arquivo à parte, que não conta como "modo ligado".
    private string OwedFile => Path.Combine(paths.Root, "modo-ram-explorer.json");
    public RamModeJournal? LoadOwed() => JsonFileStore.TryLoad(OwedFile, RamModeJsonContext.Default.RamModeJournal);
    public void SaveOwed(int? autoRestartShell) => JsonFileStore.Save(OwedFile,
        new RamModeJournal { AutoRestartHeld = true, AutoRestartShell = autoRestartShell }, RamModeJsonContext.Default.RamModeJournal);
    public void DeleteOwed() => System.IO.File.Delete(OwedFile);
}

/// <summary>Resultado de ligar, desligar ou recarregar: o que deu certo e os avisos, em frases para a tela.</summary>
/// <param name="NeedsReboot">Serviços que ficaram parados e o AfsBench não conseguiu religar: só voltam depois de reiniciar o PC (a tela mostra em vermelho).</param>
public sealed record RamModeReport(IReadOnlyList<string> Done, IReadOnlyList<string> Warnings, IReadOnlyList<string>? NeedsReboot = null);

/// <summary>Números do modo ligado, para a tela.</summary>
public sealed record RamModeStats(long BaselineAvailableBytes, int ClosedApps, int StoppedServices, int Cleanups, long CleanedBytes, int ReClosed);

/// <summary>
/// Liga e desliga o Modo RAM (exclusivo: não mistura com o modo jogo). O diário é gravado <b>antes</b> de cada mudança:
/// se o AfsBench ou o PC cair no meio, a próxima abertura chama <see cref="TurnOff"/> e volta tudo. Ligado, um relógio
/// de 5 s limpa a memória em espera quando falta RAM e, a cada 15 s, fecha de novo o que voltou sozinho.
/// </summary>
public sealed class RamModeSession(RamModeJournalStore store, IRamProcesses processes, IRamShell shell, IRamServices services,
    IRamMemory memory, Func<RamModeSettings> settings, Func<RamGameInfo> game, TimeProvider time) : IDisposable
{
    public static readonly TimeSpan TickEvery = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan RecloseEvery = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan PurgeMinGap = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan GraceWait = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan ExplorerWait = TimeSpan.FromSeconds(5);
    private const long MinFreeFloor = 2L << 30;

    private readonly object gate = new();
    private RamModeJournal? active;
    private ITimer? timer;
    private DateTimeOffset? lastPurge;
    private DateTimeOffset lastReclose;
    private int cleanups, reClosed;
    private long cleanedBytes;

    /// <summary>Avisa (fora da thread da tela) que os números mudaram: depois de uma limpeza ou de fechar algo de novo.</summary>
    public event Action? Changed;

    public bool IsOn => store.Exists;

    /// <summary>Abaixo disso de RAM livre a memória em espera é limpa: o maior entre 2 GB e 10% do total.</summary>
    public static long PurgeThreshold(long totalBytes) => Math.Max(MinFreeFloor, totalBytes / 10);

    public RamModeStats Stats
    {
        get
        {
            var j = active;
            return new RamModeStats(j?.BaselineAvailableBytes ?? 0, j?.ClosedApps.Count ?? 0, j?.StoppedServices.Count ?? 0,
                cleanups, Interlocked.Read(ref cleanedBytes), reClosed);
        }
    }

    public RamModeJournal? Current => store.Load();

    private RamPlanContext Context()
    {
        var g = game();
        return new RamPlanContext(processes.CurrentSessionId, processes.OwnProcessId, g.Game, g.ForegroundFullscreen, settings().Exceptions);
    }

    private RamPlan BuildPlan(bool withServices)
    {
        var states = withServices
            ? RamModeRules.Services.Select(r => services.State(r.Name)).OfType<RamServiceState>().ToList()
            : [];
        var plan = RamModePlanner.Plan(processes.Snapshot(), Context(), states);
        return withServices ? plan : plan with { Stop = [], SkippedServices = [] };
    }

    /// <summary>O que o modo faria agora, sem fazer nada (a prévia da tela).</summary>
    public RamPlan Preview() => BuildPlan(withServices: true);

    /// <summary>
    /// Recebe o que o modo está fazendo agora ("Fechando programas (3 de 8): chrome"), para a tela mostrar que não travou.
    /// Pode ser chamado de outra thread; quem escuta cuida de levar o texto para a tela.
    /// </summary>
    public Action<string>? Progress { get; set; }

    private void Report(string text)
    {
        try { Progress?.Invoke(text); }
        catch (Exception) { /* o aviso na tela nunca pode atrapalhar o modo */ }
    }

    public RamModeReport TurnOn()
    {
        lock (gate)
            return TurnOnCore();
    }

    public RamModeReport TurnOff()
    {
        lock (gate)
            return TurnOffCore();
    }

    private static string Gb(long bytes) => (bytes / 1024.0 / 1024 / 1024).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + " GB";

    private RamModeReport TurnOnCore()
    {
        if (IsOn)
            throw new InvalidOperationException("O Modo RAM já está ligado.");
        var done = new List<string>();
        var warnings = new List<string>();
        var journal = new RamModeJournal { StartedAt = time.GetUtcNow(), BaselineAvailableBytes = memory.Usage()?.Available ?? 0 };
        store.Save(journal);
        Report("Analisando o que dá para fechar...");
        RamPlan plan;
        try
        {
            plan = BuildPlan(withServices: true);
        }
        catch
        {
            store.Delete();
            throw;
        }

        // 1. Programas: o diário já leva a lista toda; quem não fechar sai dela depois.
        journal.ClosedApps.AddRange(plan.Close.Select(t => new ClosedApp(t.Name, t.Path)));
        store.Save(journal);
        var forced = new List<string>();
        var refused = new List<string>();
        var closing = 0;
        foreach (var target in plan.Close)
        {
            Report($"Fechando programas ({++closing} de {plan.Close.Count}): {target.Name}");
            try
            {
                var outcome = processes.Close(target, GraceWait);
                if (!outcome.Closed)
                {
                    refused.Add(target.Name);
                    journal.ClosedApps.RemoveAll(a => Same(a, target));
                }
                else if (outcome.Forced)
                    forced.Add(target.Name);
            }
            catch (Exception ex)
            {
                refused.Add(target.Name);
                journal.ClosedApps.RemoveAll(a => Same(a, target));
                warnings.Add($"{target.Name}: não deu para fechar ({ex.Message}).");
            }
        }
        store.Save(journal);
        done.Add($"Programas fechados: {journal.ClosedApps.Count}" + (forced.Count > 0 ? $" ({forced.Count} à força)" : ""));
        if (refused.Count > 0)
            warnings.Add("Estes não quiseram fechar: " + string.Join(", ", refused) + ".");

        // 2. Explorer.
        Report("Conferindo o Explorer...");
        try
        {
            if (shell.IsExplorerRunning())
            {
                // Enquanto o modo está ligado o Windows não pode reabrir o Explorer sozinho (no PC do Lucas, em 02/12,
                // ele voltava na hora). O valor de antes é anotado em disco ANTES de mudar: se faltar energia no meio,
                // a próxima abertura do AfsBench sabe o que devolver.
                // Se ficou faltando devolver de uma vez anterior, o valor de antes é o anotado, não o que está lá agora.
                var owed = store.LoadOwed();
                journal.AutoRestartShell = owed is null ? shell.ReadAutoRestart() : owed.AutoRestartShell;
                journal.AutoRestartHeld = true;
                journal.ClosedExplorer = true;
                store.Save(journal);
                if (owed is not null)
                    store.DeleteOwed(); // agora está no diário do modo
                shell.HoldAutoRestart();
                if (shell.ExitExplorer(ExplorerWait, closeAll: true))
                    done.Add("Explorer fechado (barra de tarefas e área de trabalho)");
                else
                {
                    // A barra pode ter saído mesmo com alguma janela sobrando: aí desligar o modo tem de reabrir o Explorer.
                    journal.ClosedExplorer = !shell.IsExplorerRunning();
                    shell.RestoreAutoRestart(journal.AutoRestartShell);
                    journal.AutoRestartHeld = false;
                    store.Save(journal);
                    warnings.Add(journal.ClosedExplorer
                        ? "O Explorer fechou só em parte (a barra saiu, mas sobrou janela). Desligar o Modo RAM abre a barra de novo."
                        : "O Explorer não fechou; ficou como estava.");
                }
            }
        }
        catch (Exception ex)
        {
            warnings.Add($"Explorer: não deu para fechar ({ex.Message}).");
        }

        // 3. Serviços (só param; o tipo de início nunca muda).
        var stopped = 0;
        var stopping = 0;
        foreach (var s in plan.Stop)
        {
            Report($"Parando serviços ({++stopping} de {plan.Stop.Count}): {s.Display}");
            try
            {
                journal.StoppedServices.Add(s.Name);
                store.Save(journal);
                if (services.Stop(s.Name) is { } why)
                {
                    // Não parou: se segue rodando, sai do diário (nada a devolver).
                    if (services.State(s.Name) is { Running: true })
                        journal.StoppedServices.Remove(s.Name);
                    warnings.Add($"{s.Display}: não parou ({why}).");
                }
                else
                    stopped++;
            }
            catch (Exception ex)
            {
                warnings.Add($"{s.Display}: não parou ({ex.Message}).");
            }
        }
        store.Save(journal);
        done.Add($"Serviços parados: {stopped}");

        // 4. Memória em espera: com os programas fechados, devolve de uma vez o que o Windows guardava de reserva.
        Report("Liberando a memória em espera...");
        var cleanedNow = 0L;
        try
        {
            var (freed, purgeError) = memory.PurgeStandby();
            if (purgeError is null)
                cleanedNow = freed;
            else
                warnings.Add($"Memória em espera: não deu para liberar ({purgeError}).");
        }
        catch (Exception ex)
        {
            warnings.Add($"Memória em espera: não deu para liberar ({ex.Message}).");
        }
        if (cleanedNow > 0)
            done.Add($"Memória em espera liberada: {Gb(cleanedNow)}");
        if (journal.BaselineAvailableBytes > 0 && memory.Usage() is { } after)
            done.Add($"RAM livre: de {Gb(journal.BaselineAvailableBytes)} para {Gb(after.Available)}");

        lastPurge = null;
        lastReclose = time.GetUtcNow();
        cleanups = cleanedNow > 0 ? 1 : 0;
        reClosed = 0;
        Interlocked.Exchange(ref cleanedBytes, cleanedNow);
        active = journal;
        timer?.Dispose();
        timer = time.CreateTimer(_ => SafeTick(), null, TickEvery, TickEvery);
        return new RamModeReport(done, warnings);
    }

    /// <summary>
    /// Desfaz o que está no diário (ligado agora, ou deixado por uma queda) e apaga o diário. Cada passo roda mesmo que o
    /// anterior falhe. Sem diário, não faz nada.
    /// </summary>
    private RamModeReport TurnOffCore()
    {
        timer?.Dispose();
        timer = null;
        var journal = active ?? store.Load();
        active = null;
        if (journal is null)
        {
            if (store.Exists)
                store.Delete();
            RetryOwed();
            return new RamModeReport([], []);
        }
        var done = new List<string>();
        var warnings = new List<string>();

        Report("Devolvendo o Explorer...");
        try
        {
            if (journal.ClosedExplorer && !shell.IsExplorerRunning())
            {
                shell.StartExplorer();
                done.Add("Explorer aberto de novo");
            }
        }
        catch (Exception ex)
        {
            warnings.Add($"Explorer: não deu para abrir ({ex.Message}). Use o botão Recarregar o Explorer.");
        }
        var owes = false;
        try
        {
            if (journal.AutoRestartHeld)
            {
                shell.RestoreAutoRestart(journal.AutoRestartShell);
                store.DeleteOwed();
            }
        }
        catch (Exception ex)
        {
            owes = true;
            warnings.Add($"Não deu para devolver a regra que reabre o Explorer ({ex.Message}). O AfsBench tenta de novo depois.");
        }

        var started = 0;
        var returning = 0;
        var notBack = new List<string>();
        foreach (var name in Enumerable.Reverse(journal.StoppedServices))
        {
            Report($"Devolvendo serviços ({++returning} de {journal.StoppedServices.Count}): {name}");
            try
            {
                if (services.Start(name) is { } why)
                {
                    warnings.Add($"{name}: não voltou ({why}). Volta sozinho ao reiniciar o PC.");
                    notBack.Add(RamModeRules.Services.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Display ?? name);
                }
                else
                    started++;
            }
            catch (Exception ex)
            {
                warnings.Add($"{name}: não voltou ({ex.Message}). Volta sozinho ao reiniciar o PC.");
                notBack.Add(RamModeRules.Services.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Display ?? name);
            }
        }
        if (journal.StoppedServices.Count > 0)
            done.Add($"Serviços de volta: {started}");

        // Os programas fechados NÃO reabrem: reabrir no meio dava erro em vários deles. Voltam ao ligar o PC de novo
        // (ou quando você abrir cada um).
        if (journal.ClosedApps.Count > 0)
            done.Add("Programas fechados ficam fechados até você abrir de novo ou reiniciar o PC");

        Report("Terminando...");
        try
        {
            // Anota o que ficou faltando antes de apagar o diário; se não der para anotar, o diário fica.
            if (owes)
                store.SaveOwed(journal.AutoRestartShell);
            else
                RetryOwed();
            store.Delete();
        }
        catch (Exception ex)
        {
            warnings.Add($"Não deu para apagar o registro do Modo RAM ({ex.Message}).");
        }
        return new RamModeReport(done, warnings, notBack);
    }

    /// <summary>
    /// Tenta de novo devolver a regra que reabre o Explorer, quando uma vez anterior falhou. Com o modo ligado não mexe.
    /// </summary>
    public void RetryAutoRestart()
    {
        lock (gate)
        {
            if (!IsOn)
                RetryOwed();
        }
    }

    private void RetryOwed()
    {
        try
        {
            if (store.LoadOwed() is not { } owed)
                return;
            shell.RestoreAutoRestart(owed.AutoRestartShell);
            store.DeleteOwed();
        }
        catch (Exception) { /* continua anotado para a próxima */ }
    }

    private RamModeSettings SafeSettings()
    {
        try { return settings(); }
        catch (Exception) { return new RamModeSettings(); }
    }

    /// <summary>
    /// Botão "Recarregar o Explorer": fecha o que estiver rodando pelo jeito oficial e abre de novo como usuário comum.
    /// Sempre disponível, com o modo ligado ou não.
    /// </summary>
    public RamModeReport ReloadExplorer()
    {
        lock (gate)
        {
            // Durante a troca o Windows não pode reabrir o Explorer por conta própria (abriria um segundo junto com o nosso).
            int? previous;
            try { previous = shell.HoldAutoRestart(); }
            catch (Exception) { previous = null; }
            try
            {
                return ReloadHeld();
            }
            finally
            {
                // Com o modo ligado a regra fica desligada (o valor de antes já é 0); sem o modo, volta como era.
                try { shell.RestoreAutoRestart(previous); }
                catch (Exception) { /* fica como está; o desligar do modo ou o reinício devolvem */ }
            }
        }
    }

    private RamModeReport ReloadHeld()
    {
        {
            if (shell.IsExplorerRunning() && !shell.ExitExplorer(ExplorerWait))
                return new RamModeReport([], ["A barra de tarefas não fechou; não abri outra por cima."]);
            try
            {
                shell.StartExplorer();
                return new RamModeReport(["Explorer aberto"], []);
            }
            catch (Exception ex)
            {
                return new RamModeReport([], [$"Não deu para abrir o Explorer ({ex.Message}). Use Ctrl+Shift+Esc > Executar nova tarefa > explorer."]);
            }
        }
    }

    /// <summary>Botão "Abrir Documentos": a pasta Documentos com 1 clique, mesmo com o Explorer fechado.</summary>
    public RamModeReport OpenDocuments()
    {
        try
        {
            shell.OpenFolder("shell:Personal");
            return new RamModeReport(["Pasta Documentos aberta"], []);
        }
        catch (Exception ex)
        {
            return new RamModeReport([], [$"Não deu para abrir a pasta Documentos ({ex.Message})."]);
        }
    }

    /// <summary>
    /// Botão "Abrir o navegador": abre o navegador padrão como usuário comum e, com o modo ligado, tira ele da lista do
    /// que o modo fecha de novo, para ele funcionar normal enquanto você usa.
    /// </summary>
    public RamModeReport OpenBrowser()
    {
        lock (gate)
        {
            string? browser;
            try { browser = shell.DefaultBrowser(); }
            catch (Exception) { browser = null; }
            if (browser is null)
                return new RamModeReport([], ["Não achei o navegador padrão do Windows."]);
            var name = Path.GetFileNameWithoutExtension(browser);
            try
            {
                if ((active ?? store.Load()) is { } journal && journal.ClosedApps.RemoveAll(a =>
                        string.Equals(a.Path, browser, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(RamModeRules.Normalize(a.ProcessName), name, StringComparison.OrdinalIgnoreCase)) > 0)
                    store.Save(journal);
            }
            catch (Exception) { /* sem registro: só abre */ }
            try
            {
                shell.StartAsUser(browser);
                return new RamModeReport([$"Navegador aberto ({name})"], []);
            }
            catch (Exception ex)
            {
                return new RamModeReport([], [$"Não deu para abrir o navegador ({ex.Message})."]);
            }
        }
    }

    private void SafeTick()
    {
        try { Tick(); }
        catch (Exception) { /* o relógio nunca derruba o programa; tenta de novo no próximo ciclo */ }
    }

    /// <summary>Um ciclo de 5 s: limpa a memória em espera se a RAM livre está baixa e, a cada 15 s, fecha de novo o que voltou.</summary>
    public void Tick()
    {
        if (!Monitor.TryEnter(gate))
            return;
        var changed = false;
        try
        {
            if (active is not { } journal)
                return;
            changed = true; // a RAM livre da tela se atualiza a cada ciclo
            var now = time.GetUtcNow();
            if (memory.Usage() is { } u && u.Available < PurgeThreshold(u.Total) && (lastPurge is null || now - lastPurge >= PurgeMinGap))
            {
                lastPurge = now;
                var (freed, error) = memory.PurgeStandby();
                if (error is null)
                {
                    cleanups++;
                    Interlocked.Add(ref cleanedBytes, Math.Max(0, freed));
                    changed = true;
                }
            }
            if (now - lastReclose >= RecloseEvery)
            {
                lastReclose = now;
                changed |= Reclose(journal) > 0;
            }
        }
        finally
        {
            Monitor.Exit(gate);
        }
        if (changed)
            Changed?.Invoke();
    }

    // Só o que o diário anotou como fechado por este modo: o navegador que o dono abriu de propósito não está na lista.
    private int Reclose(RamModeJournal journal)
    {
        if (journal.ClosedApps.Count == 0)
            return 0;
        var closed = 0;
        foreach (var target in BuildPlan(withServices: false).Close.Where(t => journal.ClosedApps.Any(a => Same(a, t))))
        {
            try
            {
                if (processes.Close(target, GraceWait).Closed)
                    closed++;
            }
            catch (Exception) { /* tenta de novo no próximo ciclo */ }
        }
        reClosed += closed;
        return closed;
    }

    private static bool Same(ClosedApp a, RamCloseTarget t) =>
        string.Equals(RamModeRules.Normalize(a.ProcessName), t.Name, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.Path, t.Path, StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        timer?.Dispose();
        timer = null;
    }
}
