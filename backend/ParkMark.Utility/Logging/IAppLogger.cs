namespace ParkMark.Utility.Logging;

/// <summary>Журнал категории <typeparamref name="T"/>. Сбой вывода журнала не меняет исход операции.</summary>
public interface IAppLogger<T>
{
    /// <summary>Записывает событие с уровнем и необязательной ошибкой.</summary>
    void Log(LogSeverity severity, LogEntry entry, Exception? error = null);
}
