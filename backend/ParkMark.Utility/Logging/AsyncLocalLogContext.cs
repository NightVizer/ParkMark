namespace ParkMark.Utility.Logging;

/// <summary>Контекст журнала, который следует за асинхронным потоком выполнения.</summary>
internal sealed class AsyncLocalLogContext : ILogContextAccessor, ILogContextScopeFactory
{
    private static readonly AsyncLocal<LogContext?> CurrentContext = new();

    /// <inheritdoc />
    public LogContext Current => CurrentContext.Value ?? LogContext.Empty;

    /// <inheritdoc />
    public IDisposable Begin(string? operation = null, string? traceId = null, string? jobId = null)
    {
        var outer = CurrentContext.Value;
        var current = outer ?? LogContext.Empty;
        CurrentContext.Value = new LogContext(
            traceId ?? current.TraceId,
            operation ?? current.Operation,
            jobId ?? current.JobId);
        return new LogContextScope(outer);
    }

    /// <summary>Область контекста: закрытие возвращает внешний контекст.</summary>
    private sealed class LogContextScope(LogContext? outer) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            CurrentContext.Value = outer;
        }
    }
}
