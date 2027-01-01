using Avalonia.Threading;
using AfsBench.Core.Updates;
using Microsoft.Extensions.Logging;

namespace AfsBench.App;

public partial class App
{
    /// <summary>Uma atualização por vez: a automática e o botão de Ajustes usam a mesma trava.</summary>
    private readonly UpdateGate updateGate = new();

    /// <summary>
    /// Atualização sozinha, uma vez por abertura (ligada de fábrica, com chave em Ajustes > Geral). Só roda com o programa parado:
    /// sem jogo, teste, benchmark, Modo jogo, Modo RAM, instalação ou outra operação em andamento. Baixa o .zip da release,
    /// confere, e só então fecha, troca a pasta e reabre.
    /// Trava contra laço: se uma versão já foi tentada e o programa continua na antiga (a troca voltou atrás), não tenta de novo.
    /// </summary>
    private async Task AutoUpdateAsync()
    {
        var entered = false;
        var handedOver = false;
        string? version = null;
        try
        {
            if (!settingsStore.Load().AutoUpdate || shutDown)
                return;
            var current = typeof(App).Assembly.GetName().Version ?? new Version(0, 0, 6);
            var r = await UpdateChecker.CheckAsync(GetUpdateText, current).ConfigureAwait(false);
            if (r.State != UpdateState.Available || r.AssetUrl is null || r.Version is null)
                return;
            var saved = settingsStore.Load();
            if (saved.LastAutoUpdateTry == r.Version || saved.AutoUpdateGivenUp(r.Version, DateTimeOffset.UtcNow))
            {
                log.LogInformation("Atualização automática: a versão {V} já foi tentada antes; não tento de novo sozinho", r.Version);
                return;
            }
            if (!await Dispatcher.UIThread.InvokeAsync(IsIdleForUpdate))
            {
                log.LogInformation("Atualização automática: tem algo rodando, fica para a próxima abertura");
                return;
            }
            if (!(entered = updateGate.TryEnter()))
                return;
            log.LogInformation("Atualização automática: baixando a versão {V}", r.Version);
            version = r.Version;
            var script = await UpdateInstaller.PrepareAsync(r.AssetUrl, AppContext.BaseDirectory, AfsBench.Windows.Security.ProtectedFolder.CreateRun(),
                Environment.ProcessId, DownloadUpdateFile, null).ConfigureAwait(false);
            version = null;
            handedOver = await Dispatcher.UIThread.InvokeAsync(() =>
            {
                // Pode ter começado um jogo ou teste durante o download: aí a troca espera a próxima abertura.
                if (shutDown || !IsIdleForUpdate())
                    return false;
                toast ??= new AfsBench.App.Devices.ToastWindow();
                toast.Notify("Atualizando o AfsBench", $"Versão {r.Version}. O programa vai fechar e abrir de novo.", true);
                // Um respiro para o aviso aparecer antes de fechar.
                DispatcherTimer.RunOnce(() => FinishAutoUpdate(script, r.Version), TimeSpan.FromSeconds(3));
                return true;
            });
        }
        catch (UpdateException ex)
        {
            log.LogWarning("Atualização automática: {Msg}", ex.Message);
            RecordUpdateFailure(version);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Atualização automática falhou");
            RecordUpdateFailure(version);
        }
        finally
        {
            if (entered && !handedOver)
                updateGate.Release();
        }
    }

    // Confere de novo na hora de fechar: nos segundos do aviso a pessoa pode ter começado alguma coisa.
    private void FinishAutoUpdate(string script, string version)
    {
        try
        {
            if (shutDown || !IsIdleForUpdate())
            {
                log.LogInformation("Atualização automática: começou algo, fica para a próxima abertura");
                updateGate.Release();
                return;
            }
            var before = settingsStore.Load().LastAutoUpdateTry;
            // Gravado só agora, logo antes de o script rodar (o programa fecha em seguida).
            settingsStore.Save(settingsStore.Load() with { LastAutoUpdateTry = version });
            if (ApplyUpdateScript(script))
                return;
            settingsStore.Save(settingsStore.Load() with { LastAutoUpdateTry = before });
            toast?.Notify("Não deu para atualizar", "O Windows não deixou iniciar a troca dos arquivos. O AfsBench continua aberto.", true);
            updateGate.Release();
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Atualização automática falhou");
            updateGate.Release();
        }
    }

    private void RecordUpdateFailure(string? version)
    {
        if (version is null)
            return;
        try { settingsStore.Save(settingsStore.Load().WithUpdateFailure(version, DateTimeOffset.UtcNow)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log.LogWarning(ex, "Não consegui anotar a falha da atualização"); }
    }

    // A chave do overlay ligada não conta (é só a preferência salva); um jogo aberto conta.
    private bool IsIdleForUpdate() =>
        !ActivityRunning() && ramMode is not { IsOn: true } && optimization is not { IsOn: true } && shell is not { HasWorkInProgress: true };
}
