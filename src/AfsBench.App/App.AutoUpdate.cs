using Avalonia.Threading;
using AfsBench.Core.Updates;
using Microsoft.Extensions.Logging;

namespace AfsBench.App;

public partial class App
{
    /// <summary>
    /// Atualização sozinha, uma vez por abertura (ligada de fábrica, com chave em Ajustes > Geral). Só roda com o programa parado:
    /// sem jogo, teste, benchmark, overlay ou Modo RAM. Baixa o .zip da release, confere, e só então fecha, troca a pasta e reabre.
    /// Trava contra laço: se uma versão já foi tentada e o programa continua na antiga (a troca voltou atrás), não tenta de novo.
    /// </summary>
    private async Task AutoUpdateAsync()
    {
        try
        {
            if (!settingsStore.Load().AutoUpdate || shutDown)
                return;
            var current = typeof(App).Assembly.GetName().Version ?? new Version(0, 0, 6);
            var r = await UpdateChecker.CheckAsync(GetUpdateText, current).ConfigureAwait(false);
            if (r.State != UpdateState.Available || r.AssetUrl is null || r.Version is null)
                return;
            if (settingsStore.Load().LastAutoUpdateTry == r.Version)
            {
                log.LogInformation("Atualização automática: a versão {V} já foi tentada antes; não tento de novo sozinho", r.Version);
                return;
            }
            if (!await Dispatcher.UIThread.InvokeAsync(IsIdleForUpdate))
            {
                log.LogInformation("Atualização automática: tem algo rodando, fica para a próxima abertura");
                return;
            }
            log.LogInformation("Atualização automática: baixando a versão {V}", r.Version);
            var script = await UpdateInstaller.PrepareAsync(r.AssetUrl, AppContext.BaseDirectory, Path.GetTempPath(),
                Environment.ProcessId, DownloadUpdateFile, null).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                // Pode ter começado um jogo ou teste durante o download: aí a troca espera a próxima abertura.
                if (shutDown || !IsIdleForUpdate())
                    return;
                settingsStore.Save(settingsStore.Load() with { LastAutoUpdateTry = r.Version });
                toast ??= new AfsBench.App.Devices.ToastWindow();
                toast.Notify("Atualizando o AfsBench", $"Versão {r.Version}. O programa vai fechar e abrir de novo.", true);
                // Um respiro para o aviso aparecer antes de fechar.
                DispatcherTimer.RunOnce(() => ApplyUpdateScript(script), TimeSpan.FromSeconds(3));
            });
        }
        catch (UpdateException ex) { log.LogWarning("Atualização automática: {Msg}", ex.Message); }
        catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning(ex, "Atualização automática falhou"); }
    }

    private bool IsIdleForUpdate() => !SensorsBusy() && ramMode is not { IsOn: true };
}
