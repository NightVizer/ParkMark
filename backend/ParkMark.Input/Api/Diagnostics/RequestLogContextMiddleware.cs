using System.Diagnostics;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Api.Diagnostics;

/// <summary>
/// Единственный источник trace ID запроса. Берёт его из <c>Activity</c> запроса, если платформа её создала (она
/// уже разобрала <c>traceparent</c>), иначе из <c>traceparent</c> или создаёт новый. Записывает его в
/// <see cref="HttpContext.TraceIdentifier"/> и заголовок <c>X-Trace-Id</c>, открывает область журнала с trace ID и
/// операцией «метод + шаблон маршрута» и в конце пишет событие запроса.
/// </summary>
internal sealed class RequestLogContextMiddleware(
    RequestDelegate next,
    ILogContextScopeFactory scopes,
    IAppLogger<RequestLogContextMiddleware> logger,
    TimeProvider time)
{
    /// <summary>Заголовок ответа с trace ID.</summary>
    public const string TraceIdHeader = "X-Trace-Id";

    /// <summary>Обрабатывает запрос в области журнала с его trace ID.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = TraceIdFrom(context.Request.Headers.TraceParent);
        context.TraceIdentifier = traceId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[TraceIdHeader] = traceId;
            return Task.CompletedTask;
        });

        using var scope = scopes.Begin(OperationOf(context), traceId);
        var started = time.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            logger.Log(LogSeverity.Info, new LogEntry(
                "api.request",
                "Запрос обработан: {Status} за {ElapsedMs} мс",
                ("Status", context.Response.StatusCode),
                ("ElapsedMs", (long)time.GetElapsedTime(started).TotalMilliseconds)));
        }
    }

    /// <summary>
    /// Trace ID той же <c>Activity</c>, что видит трассировка .NET; без неё — из корректного W3C <c>traceparent</c>,
    /// иначе новый.
    /// </summary>
    private static string TraceIdFrom(string? traceParent)
    {
        if (Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity)
            return activity.TraceId.ToHexString();

        return traceParent is not null && ActivityContext.TryParse(traceParent, null, out var parent)
            ? parent.TraceId.ToHexString()
            : ActivityTraceId.CreateRandom().ToHexString();
    }

    /// <summary>Операция «метод + шаблон маршрута»; без найденного маршрута — только метод.</summary>
    private static string OperationOf(HttpContext context)
    {
        var method = context.Request.Method;
        return context.GetEndpoint() is RouteEndpoint { RoutePattern.RawText: { } template }
            ? $"{method} /{template.TrimStart('/')}"
            : $"{method} <нет маршрута>";
    }
}
