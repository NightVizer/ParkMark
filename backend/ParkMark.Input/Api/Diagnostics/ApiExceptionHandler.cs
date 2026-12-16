using Microsoft.AspNetCore.Diagnostics;
using ParkMark.Input.Api.Results;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Api.Diagnostics;

/// <summary>
/// Необработанное исключение → <c>500 internal_error</c> без стека и текста исключения. В журнал уходит событие
/// <c>api.unhandled</c> с типом исключения; текст и стек журнал Utility пока не выводит (политика данных журнала
/// отложена, <c>deferred/05</c>).
/// </summary>
internal sealed class ApiExceptionHandler(
    IApiProblemFactory problems,
    IAppLogger<ApiExceptionHandler> logger) : IExceptionHandler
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

        var problem = problems.Create(ApiErrorCatalog.InternalError);
        httpContext.Response.StatusCode = problem.Status;
        await httpContext.Response.WriteAsJsonAsync(problem, options: null, IApiProblemFactory.MediaType, cancellationToken);
        return true;
    }
}
