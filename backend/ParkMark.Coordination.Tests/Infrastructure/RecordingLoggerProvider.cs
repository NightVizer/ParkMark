using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Одно записанное событие журнала: уровень, текст и структурированные свойства.</summary>
public sealed record RecordedLogEntry(
    LogLevel Level,
    string Category,
    string Message,
    IReadOnlyDictionary<string, object?> Properties,
    Exception? Exception)
{
    /// <summary>Всё, что попало в журнал по этому событию, одной строкой — для проверки утечек.</summary>
    public string Everything =>
        string.Join(" | ", [Message, .. Properties.Select(p => $"{p.Key}={p.Value}"), Exception?.ToString() ?? ""]);
}

/// <summary>Провайдер журнала, который запоминает все события вместо вывода.</summary>
public sealed class RecordingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<RecordedLogEntry> _entries = new();

    /// <summary>Записанные события в порядке записи.</summary>
    public IReadOnlyList<RecordedLogEntry> Entries => _entries.ToArray();

    /// <summary>Создаёт журнал категории.</summary>
    public ILogger CreateLogger(string categoryName) => new RecordingLogger(categoryName, _entries);

    /// <summary>Ничего не освобождает.</summary>
    public void Dispose()
    {
    }

    private sealed class RecordingLogger(string category, ConcurrentQueue<RecordedLogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var properties = state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? pairs.ToDictionary(p => p.Key, p => p.Value)
                : new Dictionary<string, object?>();
            entries.Enqueue(new RecordedLogEntry(logLevel, category, formatter(state, exception), properties, exception));
        }
    }
}
