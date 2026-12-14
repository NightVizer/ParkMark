using System.Text;
using Microsoft.Extensions.Logging;

namespace ParkMark.Utility.Logging;

/// <summary>Журнал поверх <see cref="ILogger{T}"/> .NET: добавляет код события и сквозной контекст.</summary>
internal sealed class MicrosoftLoggerAdapter<T>(ILogger<T> logger, ILogContextAccessor context) : IAppLogger<T>
{
    /// <inheritdoc />
    public void Log(LogSeverity severity, LogEntry entry, Exception? error = null)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var level = ToLevel(severity);

        var properties = new List<KeyValuePair<string, object?>> { new("EventCode", entry.Code) };
        properties.AddRange(entry.Properties);
        var current = context.Current;
        AddIfPresent(properties, "TraceId", current.TraceId);
        AddIfPresent(properties, "Operation", current.Operation);
        AddIfPresent(properties, "JobId", current.JobId);

        var message = Render(entry);
        logger.Log(level, new EventId(0, entry.Code), properties, null, (_, _) => message);
    }

    private static void AddIfPresent(List<KeyValuePair<string, object?>> properties, string name, string? value)
    {
        if (value is not null)
            properties.Add(new(name, value));
    }

    private static string Render(LogEntry entry)
    {
        var text = new StringBuilder(entry.Template);
        foreach (var (name, value) in entry.Properties)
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
