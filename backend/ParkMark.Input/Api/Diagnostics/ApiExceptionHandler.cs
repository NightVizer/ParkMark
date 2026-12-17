using Microsoft.AspNetCore.Diagnostics;
using ParkMark.Input.Api.Results;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Api.Diagnostics;

/// <summary>
/// Необработанное исключение → <c>500 internal_error</c> без стека и текста исключения. В журнал уходит событие
/// <c>api.unhandled</c> с типом исключения; текст и стек журнал Utility пока не выводит (политика данных журнала
/// отложена, <c>deferred/05</c>).
/// </summary>
internal sealed class ApiExceptionHandler(IAppLogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        logger.Log(
            LogSeverity.Error,
            new LogEntry(
                "api.unhandled",
                "Необработанное исключение {ExceptionType} в запросе",
                ("ExceptionType", exception.GetType().FullName)),
            exception);

        if (httpContext.Response.HasStarted)
            return false;

        await ApiProblemWriter.WriteAsync(httpContext, ApiErrorCatalog.InternalError, ct: cancellationToken);
        return true;
    }
}
