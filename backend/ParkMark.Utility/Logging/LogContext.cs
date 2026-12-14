namespace ParkMark.Utility.Logging;

/// <summary>Сквозной контекст журнала: запрос, операция и задание, к которым относятся события.</summary>
public sealed record LogContext(string? TraceId, string? Operation, string? JobId)
{
    /// <summary>Контекст вне любой области.</summary>
    public static LogContext Empty { get; } = new(null, null, null);
}

/// <summary>Даёт текущий контекст журнала.</summary>
public interface ILogContextAccessor
{
    /// <summary>Контекст самой внутренней открытой области или пустой.</summary>
    LogContext Current { get; }
}

/// <summary>Открывает области контекста журнала.</summary>
public interface ILogContextScopeFactory
{
    /// <summary>
    /// Открывает вложенную область. Незаданные значения наследуются от внешней области; закрытие области
    /// возвращает внешний контекст.
    /// </summary>
    IDisposable Begin(string? operation = null, string? traceId = null, string? jobId = null);
}
