using ParkMark.Input.Api.Diagnostics;
using ParkMark.Input.Api.Validation;

namespace ParkMark.Input.Hosting;

/// <summary>Порядок обработки запроса.</summary>
internal static class InputPipeline
{
    /// <summary>
    /// Выстраивает конвейер: выбор маршрута (чтобы журнал знал операцию), журнал запроса, обработчик исключений,
    /// ответ на тело не в JSON, документ OpenAPI с Swagger UI и контроллеры.
    /// </summary>
    public static WebApplication UseInput(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseRouting();
        app.UseMiddleware<RequestLogContextMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages(UnsupportedBodyResponse.WriteAsync);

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
