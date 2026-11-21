using AfsBench.App.Logging;
using Microsoft.Extensions.Logging;

namespace AfsBench.App.Tests;

public sealed class FileLoggerTests : IDisposable
{
    private readonly TempPaths temp = new();
    public void Dispose() => temp.Dispose();

    // Um log que não consegue gravar nunca pode derrubar quem registrou (ex.: o laço de sensores).
    [Fact]
    public void Log_UnwritableFile_DoesNotThrow()
    {
        var provider = new FileLoggerProvider(temp.Paths.LogsDir);
        Directory.CreateDirectory(Path.Combine(temp.Paths.LogsDir, $"afsbench-{DateTime.Now:yyyyMMdd}.log"));
        var logger = provider.CreateLogger("Teste");
        var ex = Record.Exception(() => logger.LogWarning("falha de sensor"));
        Assert.Null(ex);
    }
}
