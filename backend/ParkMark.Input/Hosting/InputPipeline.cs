using ParkMark.Input.Api.Diagnostics;

namespace ParkMark.Input.Hosting;

/// <summary>Порядок обработки запроса.</summary>
internal static class InputPipeline
{
    /// <summary>
    /// Выстраивает конвейер: выбор маршрута (чтобы журнал знал операцию), журнал запроса, обработчик исключений,
    /// документ OpenAPI с Swagger UI и контроллеры.
    /// </summary>
    public static WebApplication UseInput(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseRouting();
        app.UseMiddleware<RequestLogContextMiddleware>();
        app.UseExceptionHandler();

        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.DocumentTitle = "ParkMark API";
            options.SwaggerEndpoint("../openapi/v1.json", "ParkMark API v1");
        });

        app.MapControllers();
        return app;
    }
}
