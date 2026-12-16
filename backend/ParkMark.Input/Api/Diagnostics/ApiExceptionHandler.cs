using Microsoft.AspNetCore.Diagnostics;
using ParkMark.Input.Api.Results;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Api.Diagnostics;

/// <summary>
/// Необработанное исключение → <c>500 internal_error</c> без стека и текста исключения; само исключение уходит только
/// в журнал.
/// </summary>
internal sealed class ApiExceptionHandler(
    IApiProblemFactory problems,
    IAppLogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    private const string ProblemMediaType = "application/problem+json";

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
        await httpContext.Response.WriteAsJsonAsync(problem, options: null, ProblemMediaType, cancellationToken);
        return true;
    }
}
