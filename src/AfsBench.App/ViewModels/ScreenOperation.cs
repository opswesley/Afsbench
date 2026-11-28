using Microsoft.Extensions.Logging;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Peça única para operações das telas (botões que rodam algo demorado): liga o "ocupado", roda o trabalho,
/// mostra uma frase simples se der erro e sempre desliga o "ocupado". Nenhum erro escapa daqui: um tipo de
/// exceção que a tela não previu não deixa o botão travado nem some sem aviso. Não depende do Avalonia.
/// </summary>
internal static class ScreenOperation
{
    /// <summary>A frase mostrada ao usuário quando algo inesperado falha.</summary>
    public static string FailureText(string whatFailed, Exception ex) => $"Não deu para {whatFailed}: {ex.Message}";

    /// <summary>
    /// Roda <paramref name="work"/>. Cancelamento não mostra nada (ou <paramref name="stoppedText"/>, se vier).
    /// Qualquer outro erro vira "Não deu para {whatFailed}: {motivo}" em <paramref name="showError"/> e vai para o log.
    /// Os erros que a tela já trata com frase própria devem ser tratados dentro de <paramref name="work"/>.
    /// </summary>
    public static async Task RunAsync(Func<Task> work, Action<string> showError, string whatFailed,
        Action<bool>? busy = null, ILogger? log = null, string? stoppedText = null)
    {
        busy?.Invoke(true);
        try
        {
            await work();
        }
        catch (OperationCanceledException)
        {
            if (stoppedText is not null)
                Safe(() => showError(stoppedText));
        }
        catch (Exception ex)
        {
            Safe(() => log?.LogError(ex, "Falhou ao {WhatFailed}", whatFailed));
            Safe(() => showError(FailureText(whatFailed, ex)));
        }
        finally
        {
            busy?.Invoke(false);
        }
    }

    // Avisar o usuário ou gravar o log nunca pode derrubar quem chamou.
    private static void Safe(Action a)
    {
        try { a(); }
        catch (Exception) { /* sem ter o que fazer: o importante é não propagar */ }
    }
}
