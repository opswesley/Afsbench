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
        // A fábrica de logs não fecha o arquivo ao sair: fecha aqui, gravando as últimas linhas.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Dispose();
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    /// <summary>Tamanho máximo do log de um dia; passou disso, só avisos e erros entram (o log não enche o disco).</summary>
    public const long MaxBytesPerDay = 10L << 20;

    private StreamWriter? writer;
    private string? writerFile;
    private long written;
    private bool capNoted;
    private Timer? flushTimer;

    public void Dispose()
    {
        lock (gate)
        {
            flushTimer?.Dispose();
            flushTimer = null;
            try { writer?.Dispose(); } catch (Exception) { }
            writer = null;
            writerFile = null;
        }
    }

    /// <summary>
    /// O arquivo do dia fica aberto e vai para o disco a cada 2 s (avisos e erros na hora): antes cada linha abria,
    /// gravava e fechava o arquivo.
    /// </summary>
    private void Write(string line, LogLevel level)
    {
        var file = Path.Combine(directory, $"afsbench-{DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");
        lock (gate)
        {
            try
            {
                if (writerFile != file)
                {
                    writer?.Dispose();
                    var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                    written = stream.Length;
                    writer = new StreamWriter(stream) { AutoFlush = false };
                    writerFile = file;
                    capNoted = false;
                    flushTimer ??= new Timer(_ => Flush(), null, 2000, 2000);
                }
                if (written > MaxBytesPerDay && level < LogLevel.Warning)
                {
                    if (capNoted)
                        return;
                    capNoted = true;
                    line = $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} [Warning] Log: o log de hoje passou de {MaxBytesPerDay >> 20} MB; daqui em diante só avisos e erros.";
                }
                writer!.WriteLine(line);
                written += line.Length + Environment.NewLine.Length;
                if (level >= LogLevel.Warning)
                    writer.Flush();
            }
            catch (Exception) { /* log nunca derruba o programa (nem o laço de sensores) */ }
        }
    }

    private void Flush()
    {
        lock (gate)
        {
            try { writer?.Flush(); }
            catch (Exception) { }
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
            provider.Write(line, logLevel);
        }
    }
}
