using Microsoft.Extensions.Logging;

namespace SnapStack.CLI.Infrastructure;

/// <summary>
/// Writes log entries to a file. Console logging would tear the live progress display, so per-photo
/// warnings go here and the CLI prints only the warning count and the log path.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly StreamWriter _writer;
    private readonly LogLevel _minLevel;
    private readonly Lock _writeLock = new();
    private int _warningCount;

    public FileLoggerProvider(string filePath, LogLevel minLevel)
    {
        FilePath = Path.GetFullPath(filePath);
        _minLevel = minLevel;
        _writer = new StreamWriter(FilePath, append: true) { AutoFlush = true };
    }

    public string FilePath { get; }

    public int WarningCount => Volatile.Read(ref _warningCount);

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose() => _writer.Dispose();

    private void Write(LogLevel level, string category, string message, Exception? exception)
    {
        if (level >= LogLevel.Warning)
            Interlocked.Increment(ref _warningCount);

        lock (_writeLock)
        {
            _writer.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {category}: {message}");
            if (exception is not null)
                _writer.WriteLine($"    {exception.GetType().Name}: {exception.Message}");
        }
    }

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= provider._minLevel;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                provider.Write(logLevel, category, formatter(state, exception), exception);
        }
    }
}
