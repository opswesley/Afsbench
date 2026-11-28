using AfsBench.App.Logging;
using Microsoft.Extensions.Logging;

namespace AfsBench.App.Tests;

public sealed class CrashGuardTests : IDisposable
{
    private readonly TempPaths temp = new();
    public void Dispose()
    {
        CrashGuard.Configure(null, null);
        temp.Dispose();
    }

    // Erro que nenhuma tela tratou: fica no log, vira aviso e o programa não fecha.
    [Fact]
    public void UiError_IsLogged_Notified_AndHandled()
    {
        var provider = new FileLoggerProvider(temp.Paths.LogsDir);
        var notices = new List<string>();
        CrashGuard.Configure(provider.CreateLogger("Erros"), notices.Add);

        var handled = CrashGuard.HandleUiError(new InvalidOperationException("falhou ao ler"), DateTime.UtcNow);

        Assert.True(handled);
        Assert.Equal(["falhou ao ler"], notices);
        provider.Dispose(); // o log fica aberto enquanto o programa roda; fechar grava tudo
        var logText = string.Join("\n", Directory.GetFiles(temp.Paths.LogsDir).Select(File.ReadAllText));
        Assert.Contains("falhou ao ler", logText);
    }

    // Um erro que se repete não pode encher a tela de avisos; o log continua anotando todos.
    [Fact]
    public void RepeatedErrors_NotifyAtMostOncePerInterval()
    {
        var notices = new List<string>();
        CrashGuard.Configure(null, notices.Add);
        var t0 = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

        CrashGuard.HandleUiError(new Exception("a"), t0);
        CrashGuard.HandleUiError(new Exception("b"), t0.AddSeconds(5));
        CrashGuard.HandleUiError(new Exception("c"), t0 + CrashGuard.NoticeEvery);

        Assert.Equal(["a", "c"], notices);
    }

    // Se até o aviso falhar, o erro continua tratado (nada de derrubar o programa por causa do aviso).
    [Fact]
    public void BrokenNotice_StillHandlesTheError()
    {
        CrashGuard.Configure(null, _ => throw new InvalidOperationException("sem janela"));
        Assert.True(CrashGuard.HandleUiError(new Exception("x"), DateTime.UtcNow));
    }
}
