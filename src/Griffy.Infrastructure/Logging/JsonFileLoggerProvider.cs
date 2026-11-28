using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Griffy.Infrastructure.Logging;

/// <summary>
/// Audit-friendly local log: one JSON object per line in a daily file under the local data folder
/// (never versioned). Keeps the full exception (type, message, stack) for diagnosis; the API response
/// only carries a friendly message and the same reference code.
/// </summary>
public sealed class JsonFileLoggerProvider : ILoggerProvider
{
    private readonly string _directory;
    private readonly LogLevel _minimum;
    private readonly ConcurrentDictionary<string, JsonFileLogger> _loggers = new();
    private readonly Lock _gate = new();

    public JsonFileLoggerProvider(string directory, LogLevel minimum = LogLevel.Information)
    {
        _directory = Path.GetFullPath(directory);
        _minimum = minimum;
        Directory.CreateDirectory(_directory);
    }

    public ILogger CreateLogger(string categoryName) => _loggers.GetOrAdd(categoryName, name => new JsonFileLogger(name, this));

    public void Dispose() => _loggers.Clear();

    private void Write(string category, LogLevel level, EventId eventId, string message, Exception? exception, IReadOnlyList<KeyValuePair<string, object?>>? state)
    {
        var entry = new Dictionary<string, object?>
        {
            ["timestamp"] = DateTimeOffset.UtcNow,
            ["level"] = level.ToString(),
            ["category"] = category,
            ["eventId"] = eventId.Id,
            ["message"] = message,
        };

        if (state is not null)
        {
            foreach (var (key, value) in state.Where(p => p.Key != "{OriginalFormat}"))
            {
                entry[key] = value?.ToString();
            }
        }

        if (exception is not null)
        {
            entry["exception"] = new { type = exception.GetType().FullName, exception.Message, stackTrace = exception.ToString() };
        }

        var line = JsonSerializer.Serialize(entry);
        var file = Path.Combine(_directory, $"griffy-api-{DateTime.UtcNow:yyyyMMdd}.log");
        lock (_gate)
        {
            try
            {
                // Shared append: several processes (API, tests) may write the same daily file.
                using var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                using var writer = new StreamWriter(stream);
                writer.WriteLine(line);
            }
            catch (IOException)
            {
                // Logging must never break a request; the console logger still has the entry.
            }
            catch (UnauthorizedAccessException)
            {
                // Same as above.
            }
        }
    }

    private sealed class JsonFileLogger(string category, JsonFileLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= provider._minimum && logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            provider.Write(category, logLevel, eventId, formatter(state, exception), exception, state as IReadOnlyList<KeyValuePair<string, object?>>);
        }
    }
}
