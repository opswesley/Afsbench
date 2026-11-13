using System.Globalization;
using Microsoft.Extensions.Logging;

namespace AfsBench.App.Logging;

/// <summary>
/// Log simples em arquivo (um por dia, mantém os 7 mais recentes). Só Information para cima.
/// Quem chama não deve passar números de série nem dados pessoais nas mensagens.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private const int KeepFiles = 7;
    private readonly string directory;
    private readonly Lock gate = new();

    public FileLoggerProvider(string directory)
    {
        this.directory = directory;
        Directory.CreateDirectory(directory);
        PruneOldFiles();
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose() { }

    private void Write(string line)
    {
        var file = Path.Combine(directory, $"afsbench-{DateTime.Now:yyyyMMdd}.log");
        lock (gate)
        {
            try { File.AppendAllText(file, line + Environment.NewLine); }
            catch (Exception) { /* log nunca derruba o programa (nem o laço de sensores) */ }
        }
    }

    private void PruneOldFiles()
    {
        foreach (var old in Directory.GetFiles(directory, "afsbench-*.log").OrderDescending().Skip(KeepFiles))
        {
            try { File.Delete(old); }
            catch (Exception) { }
        }
    }

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        private readonly string shortCategory = category[(category.LastIndexOf('.') + 1)..];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;
            var time = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
            var line = $"{time} [{logLevel}] {shortCategory}: {formatter(state, exception)}";
            if (exception is not null)
                line += $"{Environment.NewLine}    {exception.GetType().Name}: {exception.Message}";
            provider.Write(line);
        }
    }
}
