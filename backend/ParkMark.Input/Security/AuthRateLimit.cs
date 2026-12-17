using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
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
/// Ограничение частоты операций, которые можно перебирать: проверка ID, вход, обновление токенов, выход, смена пароля.
/// Окно фиксированное, счётчик свой у каждой операции и каждого клиента: у обмена и выхода — по refresh-токену из тела
/// (<see cref="RateLimitByRefreshTokenAttribute"/>), у прочих открытых операций (<c>[AllowAnonymous]</c>) — по IP, даже
/// если в запросе есть access-токен, у закрытой (смена пароля) — по ID пользователя. IP — адрес соединения или, за
/// доверенным прокси, адрес клиента из <c>X-Forwarded-For</c> (<see cref="TrustedProxyOptions"/>). Отказ —
/// <c>429 too_many_requests</c> с <c>Retry-After</c>, статус берётся из каталога ошибок.
/// </summary>
internal static class AuthRateLimit
{
    /// <summary>Имя политики для <c>[EnableRateLimiting]</c>.</summary>
    public const string Policy = "auth";

    /// <summary>Регистрирует политику и ответ на отказ.</summary>
    public static IServiceCollection AddAuthRateLimit(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddRateLimiter(options =>
        {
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
        // Токен в открытой операции не меняет ключ: иначе токены разных пользователей умножали бы попытки с одного IP.
        var anonymous = http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        var client = RefreshTokenRateKey.Get(http) is { } tokenHash
            ? $"refresh-token:{tokenHash}"
            : !anonymous && http.User.FindFirst(SessionClaims.UserId)?.Value is { } userId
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
