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

    /// <summary>
    /// Сколько обменов refresh-токена с любыми токенами разрешено одному адресу за окно. Обмен считается по токену, и
    /// без общего предела адреса поток случайных токенов не ограничивался бы, а каждый запрос берёт блокировку
    /// парковки. Значение — с запасом на сотни клиентов за общим внешним IP офиса.
    /// </summary>
    public int RefreshAddressPermitLimit { get; set; } = 300;
}

/// <summary>
/// Ограничение частоты операций, которые можно перебирать: проверка ID, вход, обновление токенов, выход, смена пароля.
/// Окно фиксированное, счётчик свой у каждой операции и каждого клиента: у обмена — по refresh-токену из тела
/// (<see cref="RateLimitByRefreshTokenAttribute"/>) и вдобавок общий предел адреса на все токены, у прочих открытых
/// операций (<c>[AllowAnonymous]</c>) — по IP, даже если в запросе есть access-токен, у закрытой (смена пароля) — по ID
/// пользователя. IP — адрес соединения или, за доверенным прокси, адрес клиента из <c>X-Forwarded-For</c>
/// (<see cref="TrustedProxyOptions"/>). Отказ — <c>429 too_many_requests</c> с <c>Retry-After</c>, статус берётся из
/// каталога ошибок.
/// </summary>
internal static class AuthRateLimit
{
    /// <summary>Имя политики для <c>[EnableRateLimiting]</c>.</summary>
    public const string Policy = "auth";

    /// <summary>Регистрирует политику, общий предел адреса для обмена токена и ответ на отказ.</summary>
    public static IServiceCollection AddAuthRateLimit(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddRateLimiter(options =>
        {
            options.AddPolicy(Policy, http =>
            {
                var settings = Settings(http);
                return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(http), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.PermitLimit,
                    Window = settings.Window,
                    QueueLimit = 0
                });
            });
            // Общий ограничитель проверяется раньше политики операции: так он сдерживает обмены со случайными
            // токенами с одного адреса до того, как у каждого токена появится свой счётчик.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(AddressLimitPartition);
            options.OnRejected = RejectAsync;
        });
        return services;
    }

    private static RateLimitPartition<string> AddressLimitPartition(HttpContext http)
    {
        if (http.GetEndpoint()?.Metadata.GetMetadata<RateLimitByRefreshTokenAttribute>() is null)
            return RateLimitPartition.GetNoLimiter(string.Empty);

        var settings = Settings(http);
        return RateLimitPartition.GetFixedWindowLimiter($"{Operation(http)}|{AddressKey(http)}", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = settings.RefreshAddressPermitLimit,
            Window = settings.Window,
            QueueLimit = 0
        });
    }

    /// <summary>
    /// Ключ счётчика операции: refresh-токен, если операция считается по нему; пользователь у закрытой операции; иначе
    /// IP. Access-токен в открытой операции ключ не меняет: иначе токены разных пользователей умножали бы попытки с
    /// одного IP.
    /// </summary>
    private static string PartitionKey(HttpContext http)
    {
        var anonymous = http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        string client;
        if (RefreshTokenRateKey.Get(http) is { } tokenHash)
            client = $"refresh-token:{tokenHash}";
        else if (!anonymous && http.User.FindFirst(SessionClaims.UserId)?.Value is { } userId)
            client = $"user:{userId}";
        else
            client = AddressKey(http);
        return $"{Operation(http)}|{client}";
    }

    private static string Operation(HttpContext http) =>
        http.GetEndpoint() is RouteEndpoint { RoutePattern.RawText: { } template }
            ? template
            : http.Request.Path.Value ?? string.Empty;

    private static string AddressKey(HttpContext http) => $"ip:{http.Connection.RemoteIpAddress}";

    private static RateLimitingOptions Settings(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;

    private static async ValueTask RejectAsync(OnRejectedContext context, CancellationToken ct)
    {
        var http = context.HttpContext;
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
            ? wait
            : Settings(http).Window;
        var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        await ApiProblemWriter.WriteAsync(http, ApiErrorCatalog.TooManyRequests, ct: ct);
    }
}
