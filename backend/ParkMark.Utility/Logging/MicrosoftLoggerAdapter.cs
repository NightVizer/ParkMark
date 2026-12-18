using System.Text;
using Microsoft.Extensions.Logging;

namespace ParkMark.Utility.Logging;

/// <summary>
/// Журнал поверх <see cref="ILogger{T}"/> .NET: добавляет код события, сквозной контекст и для события с ошибкой —
/// свойства <c>ExceptionType</c> и <c>ExceptionMessage</c> (текст без стека, секреты замаскированы,
/// <see cref="ExceptionLogText"/>). Само исключение в .NET не передаётся, поэтому стек не выводится. Шаблон сообщения
/// может ссылаться и на эти свойства.
/// </summary>
internal sealed class MicrosoftLoggerAdapter<T>(ILogger<T> logger, ILogContextAccessor context) : IAppLogger<T>
{
    /// <inheritdoc />
    public void Log(LogSeverity severity, LogEntry entry, Exception? error = null)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var level = ToLevel(severity);

        var properties = new List<KeyValuePair<string, object?>> { new("EventCode", entry.Code) };
        properties.AddRange(entry.Properties);
        if (error is not null)
        {
            properties.Add(new("ExceptionType", error.GetType().FullName));
            properties.Add(new("ExceptionMessage", DescribeSafely(error)));
        }

        var current = context.Current;
        AddIfPresent(properties, "TraceId", current.TraceId);
        AddIfPresent(properties, "Operation", current.Operation);
        AddIfPresent(properties, "JobId", current.JobId);

        var message = Render(entry.Template, properties);
        logger.Log(level, new EventId(0, entry.Code), properties, null, (_, _) => message);
    }

    /// <summary>Текст исключения для журнала; если сам текст получить не удалось, событие всё равно пишется.</summary>
    private static string DescribeSafely(Exception error)
    {
        try
        {
            return ExceptionLogText.Describe(error);
        }
        catch (Exception)
        {
            return "(текст исключения недоступен)";
        }
    }

    private static void AddIfPresent(List<KeyValuePair<string, object?>> properties, string name, string? value)
    {
        if (value is not null)
            properties.Add(new(name, value));
    }

    private static string Render(string template, IEnumerable<KeyValuePair<string, object?>> properties)
    {
        var text = new StringBuilder(template);
        foreach (var (name, value) in properties)
            text.Replace("{" + name + "}", Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
        return text.ToString();
    }

    private static LogLevel ToLevel(LogSeverity severity) => severity switch
    {
        LogSeverity.Trace => LogLevel.Trace,
        LogSeverity.Debug => LogLevel.Debug,
        LogSeverity.Info => LogLevel.Information,
        LogSeverity.Warning => LogLevel.Warning,
        LogSeverity.Error => LogLevel.Error,
        LogSeverity.Critical => LogLevel.Critical,
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, "Неизвестный уровень журнала.")
    };
}
