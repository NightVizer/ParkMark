using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace ParkMark.Input.Tests.Infrastructure;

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

    /// <summary>Значение свойства события строкой или <see langword="null"/>, если свойства нет.</summary>
    public string? Property(string name) =>
        Properties.TryGetValue(name, out var value) ? Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) : null;
}

/// <summary>Провайдер журнала, который запоминает все события вместо вывода.</summary>
public sealed class RecordingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<RecordedLogEntry> _entries = new();

    /// <summary>Записанные события в порядке записи.</summary>
    public IReadOnlyList<RecordedLogEntry> Entries => _entries.ToArray();

    /// <summary>
    /// Ждёт событие журнала, подходящее под условие: событие запроса пишется, когда ответ уже может быть у клиента.
    /// </summary>
    public async Task<RecordedLogEntry> WaitForAsync(Func<RecordedLogEntry, bool> match)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            if (Entries.FirstOrDefault(match) is { } entry)
                return entry;
            if (timeout.IsCancellationRequested)
                throw new TimeoutException("Ожидаемое событие журнала так и не записано.");
            await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);
        }
    }

    /// <summary>События с кодом события <paramref name="code"/>.</summary>
    public IReadOnlyList<RecordedLogEntry> WithCode(string code) =>
        Entries.Where(entry => entry.Property("EventCode") == code).ToArray();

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
