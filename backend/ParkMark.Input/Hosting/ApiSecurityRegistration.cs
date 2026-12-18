using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ParkMark.ExternalChannels.Map;
using ParkMark.ExternalChannels.Notifications;
using ParkMark.Input.Api.Diagnostics;
using ParkMark.Input.Security;
using ParkMark.Models;

namespace ParkMark.Input.Hosting;

/// <summary>
/// Безопасность: access-токены, сеанс, текущий пользователь, отказы доступа, ограничение частоты, доверенные прокси и
/// CORS.
/// </summary>
internal static class ApiSecurityRegistration
{
    internal const string SignalRCorsPolicy = "SignalR";

    /// <summary>Регистрирует безопасность входного слоя. Неверные настройки не дают приложению стартовать.</summary>
    public static IServiceCollection AddApiSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(jwt => jwt.HasStrongSigningKey(),
                $"Jwt:SigningKey не задан или короче {JwtOptions.MinimumSigningKeyBytes * 8} бит. Задайте его в user-secrets или переменной окружения Jwt__SigningKey.")
            .Validate(jwt => !string.IsNullOrWhiteSpace(jwt.Issuer) && !string.IsNullOrWhiteSpace(jwt.Audience),
                "Jwt:Issuer и Jwt:Audience не должны быть пустыми.")
            .Validate(jwt => jwt.AccessTokenLifetime > TimeSpan.Zero, "Jwt:AccessTokenLifetime должен быть больше нуля.")
            .ValidateOnStart();
        services.AddOptions<RateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitingOptions.SectionName))
            .Validate(limit => limit.PermitLimit > 0 && limit.Window > TimeSpan.Zero,
                "RateLimiting:PermitLimit и RateLimiting:Window должны быть больше нуля.")
            .Validate(limit => limit.RefreshAddressPermitLimit > 0,
                "RateLimiting:RefreshAddressPermitLimit должен быть больше нуля.")
            .ValidateOnStart();
        services.AddOptions<ClientCorsOptions>().Bind(configuration.GetSection(ClientCorsOptions.SectionName));
        services.AddTrustedProxies(configuration);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.Replace(ServiceDescriptor.Singleton<IUserIdProvider, SignalRUserIdProvider>());
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>(ConfigureBearer);
        services.AddAuthorizationBuilder().AddPolicy(ApiPolicies.Admin, policy => policy
            .RequireAuthenticatedUser()
            .RequireClaim(SessionClaims.Role, nameof(UserRole.Admin)));
        services.Replace(ServiceDescriptor.Singleton<IAuthorizationMiddlewareResultHandler, ApiAuthorizationResultHandler>());

        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<ClientCorsOptions>>((cors, client) =>
        {
            cors.AddDefaultPolicy(policy => policy
                .WithOrigins(client.Value.AllowedOrigins)
                .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Delete)
                .WithHeaders("Authorization", "Content-Type", "traceparent")
                .WithExposedHeaders(RequestLogContextMiddleware.TraceIdHeader, "Retry-After"));
            cors.AddPolicy(SignalRCorsPolicy, policy => policy
                .WithOrigins(client.Value.AllowedOrigins)
                .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Delete)
                .AllowAnyHeader()
                .AllowCredentials());
        });

        services.AddAuthRateLimit();

        services.TryAddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.TryAddScoped<ISessionTokens, SessionTokens>();
        services.TryAddScoped<ICurrentUser, ClaimsCurrentUser>();
        return services;
    }

    /// <summary>
    /// Проверка access-токена: подпись, издатель, аудитория и срок по <see cref="TimeProvider"/> приложения без
    /// допуска на сдвиг часов. Claims не переименовываются: <c>sub</c> и <c>role</c> остаются как в токене. Причина
    /// отказа в ответ не попадает.
    /// </summary>
    private static void ConfigureBearer(JwtBearerOptions bearer, IOptions<JwtOptions> options, TimeProvider time)
    {
        var jwt = options.Value;
        bearer.MapInboundClaims = false;
        // В WWW-Authenticate только схема: причина отказа (подпись, срок) клиенту не сообщается.
        bearer.IncludeErrorDetails = false;
        bearer.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var request = context.Request;
                if (HttpMethods.IsGet(request.Method)
                    && (request.Path.Equals(new PathString(ParkingMapHub.Route))
                        || request.Path.Equals(new PathString(NotificationsHub.Route)))
                    && !request.Headers.ContainsKey("Authorization")
                    && request.Query.TryGetValue("access_token", out var token)
                    && token.Count == 1)
                    context.Token = token[0];

                return Task.CompletedTask;
            }
        };
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.CreateSigningKey(),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = SessionClaims.UserId,
            RoleClaimType = SessionClaims.Role,
            LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var now = time.GetUtcNow().UtcDateTime;
                return expires is { } until && now < until && (notBefore is not { } from || from <= now);
            }
        };
    }
}
