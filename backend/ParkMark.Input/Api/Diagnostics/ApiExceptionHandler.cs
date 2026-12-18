using Microsoft.AspNetCore.Diagnostics;
using ParkMark.Input.Api.Results;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Api.Diagnostics;

/// <summary>
/// Необработанное исключение → <c>500 internal_error</c> без стека и текста исключения. В журнал уходит событие
/// <c>api.unhandled</c> с типом и текстом исключения: секреты в тексте замаскированы, текст обрезан до 500 символов
/// (<see cref="ExceptionLogText"/>). Стек не выводится; полная политика данных журнала отложена (<c>deferred/05</c>).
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
                "Необработанное исключение {ExceptionType} в запросе: {ExceptionMessage}",
                ("ExceptionType", exception.GetType().FullName),
                ("ExceptionMessage", ExceptionLogText.Describe(exception))),
            exception);

        if (httpContext.Response.HasStarted)
            return false;

        await ApiProblemWriter.WriteAsync(httpContext, ApiErrorCatalog.InternalError, ct: cancellationToken);
        return true;
    }
}
