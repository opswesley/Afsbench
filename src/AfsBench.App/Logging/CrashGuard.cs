using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace AfsBench.App.Logging;

/// <summary>
/// Rede de segurança para erros que nenhuma tela tratou. Erro na tela: vai para o log, mostra um aviso e o programa
/// continua aberto. Erro fatal fora da tela: vai para o log antes de o processo fechar, para dar para saber o que houve.
/// </summary>
public static class CrashGuard
{
    /// <summary>Avisos na tela no máximo um a cada tanto tempo: um erro repetido não enche a tela de avisos.</summary>
    public static readonly TimeSpan NoticeEvery = TimeSpan.FromSeconds(30);

    private static ILogger? log;
    private static Action<string>? notify;
    private static DateTime lastNotice = DateTime.MinValue;
    private static bool installed;

    public static void Install(ILogger logger, Action<string> showNotice)
    {
        Configure(logger, showNotice);
        if (installed)
            return;
        installed = true;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LogFatal(e.ExceptionObject as Exception, e.IsTerminating);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            log?.LogError(e.Exception, "Erro numa tarefa em segundo plano que ninguém tratou");
            e.SetObserved();
        };
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            e.Handled = HandleUiError(e.Exception, DateTime.UtcNow);
        };
    }

    /// <summary>Grava o erro da tela e decide se mostra o aviso. Sempre trata o erro (o programa continua aberto).</summary>
    public static bool HandleUiError(Exception ex, DateTime nowUtc)
    {
        log?.LogError(ex, "Erro inesperado na tela; o programa continuou aberto");
        if (ShouldNotify(nowUtc))
        {
            try { notify?.Invoke(ex.Message); }
            catch (Exception notifyError) { log?.LogWarning(notifyError, "Não foi possível mostrar o aviso de erro"); }
        }
        return true;
    }

    public static bool ShouldNotify(DateTime nowUtc)
    {
        if (nowUtc - lastNotice < NoticeEvery)
            return false;
        lastNotice = nowUtc;
        return true;
    }

    /// <summary>Log e aviso sem ligar nos eventos do processo (os testes usam só isto).</summary>
    internal static void Configure(ILogger? logger, Action<string>? showNotice)
    {
        log = logger;
        notify = showNotice;
        lastNotice = DateTime.MinValue;
    }

    private static void LogFatal(Exception? ex, bool terminating)
    {
        if (terminating)
            log?.LogCritical(ex, "Erro fatal: o AfsBench vai fechar");
        else
            log?.LogError(ex, "Erro inesperado fora da tela");
    }
}
