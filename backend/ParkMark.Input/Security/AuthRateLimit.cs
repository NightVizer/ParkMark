using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using ParkMark.Input.Api.Results;

namespace ParkMark.Input.Security;

/// <summary>Настройки ограничения частоты из секции «RateLimiting».</summary>
internal sealed class RateLimitingOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "RateLimiting";

    /// <summary>Сколько попыток одной операции разрешено одному клиенту за окно.</summary>
    public int PermitLimit { get; set; } = 20;

    /// <summary>Длина фиксированного окна.</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);
}

/// <summary>
/// Ограничение частоты операций, которые можно перебирать: проверка ID, вход, обновление токенов. Окно фиксированное,
/// счётчик свой у каждой операции и каждого клиента: вошедшего — по ID пользователя, анонимного — по IP. Отказ —
/// <c>429 too_many_requests</c> с <c>Retry-After</c>.
/// </summary>
internal static class AuthRateLimit
{
    /// <summary>Имя политики для <c>[EnableRateLimiting]</c>.</summary>
    public const string Policy = "auth";

    /// <summary>Регистрирует политику и ответ на отказ.</summary>
    public static IServiceCollection AddAuthRateLimit(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Policy, http =>
            {
                var settings = http.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(http), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.PermitLimit,
                    Window = settings.Window,
                    QueueLimit = 0
                });
            });
            options.OnRejected = RejectAsync;
        });
        return services;
    }

    private static string PartitionKey(HttpContext http)
    {
        var operation = http.GetEndpoint() is RouteEndpoint { RoutePattern.RawText: { } template }
            ? template
            : http.Request.Path.Value ?? string.Empty;
        var client = http.User.FindFirst(SessionClaims.UserId)?.Value is { } userId
            ? $"user:{userId}"
            : $"ip:{http.Connection.RemoteIpAddress}";
        return $"{operation}|{client}";
    }

    private static async ValueTask RejectAsync(OnRejectedContext context, CancellationToken ct)
    {
        var http = context.HttpContext;
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
            ? wait
            : http.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value.Window;
        var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        await ApiProblemWriter.WriteAsync(http, ApiErrorCatalog.TooManyRequests, ct: ct);
    }
}
