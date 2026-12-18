using ParkMark.ExternalChannels.Map;
using ParkMark.ExternalChannels.Notifications;
using ParkMark.Input.Api.Diagnostics;
using ParkMark.Input.Security;

namespace ParkMark.Input.Hosting;

/// <summary>Порядок обработки запроса.</summary>
internal static class InputPipeline
{
    /// <summary>
    /// Выстраивает конвейер: адрес клиента от доверенного прокси, выбор маршрута (чтобы журнал знал операцию), журнал
    /// запроса, обработчик исключений, ошибки маршрута и тела не в JSON в формате ApiProblem, CORS, аутентификация,
    /// чтение refresh-токена для ключа лимита, ограничение частоты (после аутентификации, чтобы считать вошедших по
    /// пользователю), авторизация, документ OpenAPI с Swagger UI и контроллеры.
    /// </summary>
    public static WebApplication UseInput(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseForwardedHeaders();
        app.UseRouting();
        app.UseMiddleware<RequestLogContextMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages(EmptyErrorResponse.WriteAsync);
        app.UseCors();
        app.UseAuthentication();
        app.UseMiddleware<RefreshTokenRateKeyMiddleware>();
        app.UseRateLimiter();
        app.UseAuthorization();

        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.DocumentTitle = "ParkMark API";
            options.SwaggerEndpoint("../openapi/v1.json", "ParkMark API v1");
        });

        // Политика по умолчанию — вошедший пользователь; открытые операции помечены [AllowAnonymous].
        app.MapControllers().RequireAuthorization();
        app.MapHub<ParkingMapHub>(ParkingMapHub.Route, options => options.CloseOnAuthenticationExpiration = true)
            .RequireCors(ApiSecurityRegistration.SignalRCorsPolicy);
        app.MapHub<NotificationsHub>(NotificationsHub.Route, options => options.CloseOnAuthenticationExpiration = true)
            .RequireCors(ApiSecurityRegistration.SignalRCorsPolicy);
        return app;
    }
}
