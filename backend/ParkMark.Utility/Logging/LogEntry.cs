namespace ParkMark.Utility.Logging;

/// <summary>Структурированное событие журнала: стабильный код, шаблон текста и отдельные свойства.</summary>
public sealed class LogEntry
{
    /// <summary>Создаёт событие. Имена свойств подставляются в шаблон вида «Попытка {Attempt}».</summary>
    public LogEntry(string code, string template, params (string Name, object? Value)[] properties)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(properties);

        Code = code;
        Template = template;
        Properties = properties.Select(p => new KeyValuePair<string, object?>(p.Name, p.Value)).ToArray();
    }

    /// <summary>Стабильный код события, по которому его ищут в журнале.</summary>
    public string Code { get; }

    /// <summary>Шаблон текста события.</summary>
    public string Template { get; }

    /// <summary>Свойства события в порядке передачи.</summary>
    public IReadOnlyList<KeyValuePair<string, object?>> Properties { get; }
}
