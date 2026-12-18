using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ParkMark.Input.Api.Diagnostics;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Api.Validation;

namespace ParkMark.Input.Hosting;

/// <summary>Платформа HTTP: контроллеры, JSON, OpenAPI, ответы об ошибках и проверка структуры запроса.</summary>
internal static class ApiPlatformRegistration
{
    /// <summary>Регистрирует платформу HTTP входного слоя.</summary>
    public static IServiceCollection AddApiPlatform(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
            options.SerializerOptions.Converters.Add(StrictEnums());
        });

        services.AddControllers(options => options.Filters.AddService<RequestValidationFilter>())
            .AddJsonOptions(options =>
            {
                var json = options.JsonSerializerOptions;
                json.NumberHandling = JsonNumberHandling.Strict;
                json.Converters.Add(StrictEnums());
                json.TypeInfoResolver = (json.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
                    .WithAddedModifier(RequiredMembers.TrackPresence);
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.SuppressMapClientErrors = true;
                options.SuppressModelStateInvalidFilter = true;
            });

        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer(HttpContractDocumentation.AddDocumentMetadata);
            options.AddOperationTransformer(HttpContractDocumentation.AddOperationMetadata);
        });

        services.AddHttpContextAccessor();
        services.AddProblemDetails();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IExceptionHandler, ApiExceptionHandler>());
        services.Configure<ExceptionHandlerOptions>(options =>
            options.SuppressDiagnosticsCallback = context =>
                context.ExceptionHandledBy == ExceptionHandledType.ExceptionHandlerService);
        services.TryAddSingleton<IApiProblemFactory, ApiProblemFactory>();
        services.TryAddSingleton<IApiResponder, ApiResponder>();
        services.TryAddScoped<RequestValidationFilter>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IRequestValidator, ChangePasswordRequestValidator>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IRequestValidator, PushSubscriptionRequestValidator>());
        return services;
    }

    /// <summary>Перечисления по сети — имена значений строкой; числа вместо имён не принимаются.</summary>
    private static JsonStringEnumConverter StrictEnums() => new(namingPolicy: null, allowIntegerValues: false);
}
