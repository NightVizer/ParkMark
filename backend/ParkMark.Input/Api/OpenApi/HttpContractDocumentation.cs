using System.Globalization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.OpenApi;

internal static class HttpContractDocumentation
{
    private const string BearerScheme = "Bearer";
    private const string JsonMediaType = "application/json";
    private const string ProblemMediaType = "application/problem+json";

    /// <summary>Добавляет сведения об API, схему авторизации и общие схемы в документ OpenAPI.</summary>
    public static async Task AddDocumentMetadata(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Info.Title = "ParkMark API";
        document.Info.Version = "v1";
        document.Info.Description =
            "HTTP-контракт ParkMark. Дата и время передаются в UTC. Вызовы заглушек возвращают 501. " +
            "Ошибки приходят в формате ApiProblem. Неизвестный путь — `404 route_not_found`, " +
            "известный путь с другим методом — `405 method_not_allowed` с заголовком Allow.";

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            Description = "Передайте access-токен в заголовке Authorization."
        };

        var problemSchema = await context.GetOrCreateSchemaAsync(
            typeof(ApiProblem), cancellationToken: cancellationToken);
        document.AddComponent(nameof(ApiProblem), problemSchema);

        DescribeStringEnum(document, nameof(ConflictState));
        DescribeStringEnum(document, nameof(AdminActionKind));
    }

    /// <summary>Дополняет описание операции требованиями к доступу, форматом запроса и ответами об ошибках.</summary>
    public static Task AddOperationMetadata(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var access = metadata.OfType<ApiAccessAttribute>().LastOrDefault()?.Level;
        var declaredErrors = metadata.OfType<ApiErrorsAttribute>().ToLookup(error => error.StatusCode);
        var errors = declaredErrors.ToDictionary(
            group => group.Key,
            group => new HashSet<string>(group.SelectMany(error => error.Codes), StringComparer.Ordinal));

        if (operation.RequestBody is not null || operation.Parameters?.Count > 0)
        {
            AddError(errors, StatusCodes.Status400BadRequest, "validation_failed");
        }

        if (operation.RequestBody is OpenApiRequestBody { Content: { } content } requestBody &&
            content.TryGetValue(JsonMediaType, out var json))
        {
            requestBody.Content = new Dictionary<string, OpenApiMediaType> { [JsonMediaType] = json };
        }

        if (access != ApiAccessLevel.Anonymous)
        {
            operation.Security = [new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = []
            }];
            AddError(errors, StatusCodes.Status401Unauthorized, "unauthenticated");
        }

        if (access == ApiAccessLevel.Administrator)
        {
            operation.Description = string.IsNullOrWhiteSpace(operation.Description)
                ? "Требуется роль администратора."
                : $"{operation.Description}\n\nТребуется роль администратора.";
            AddError(errors, StatusCodes.Status403Forbidden, "forbidden");
        }

        AddError(errors, StatusCodes.Status500InternalServerError, "internal_error");
        var problemSchema = new OpenApiSchemaReference(nameof(ApiProblem), context.Document);

        operation.Responses ??= new OpenApiResponses();
        foreach (var (statusCode, codes) in errors)
        {
            var codeList = string.Join(", ", codes.Order(StringComparer.Ordinal).Select(code => $"`{code}`"));
            var details = declaredErrors[statusCode].Select(error => error.Description).OfType<string>();
            var description = string.Join("\n\n", details.Prepend(codeList));

            operation.Responses[statusCode.ToString(CultureInfo.InvariantCulture)] =
                new OpenApiResponse
                {
                    Description = description,
                    Content = new Dictionary<string, OpenApiMediaType>
                    {
                        [ProblemMediaType] = new() { Schema = problemSchema }
                    }
                };
        }

        return Task.CompletedTask;
    }

    /// <summary>Добавляет код ошибки в множество кодов для указанного HTTP-статуса.</summary>
    private static void AddError(Dictionary<int, HashSet<string>> errors, int statusCode, string code)
    {
        if (!errors.TryGetValue(statusCode, out var codes))
        {
            codes = new HashSet<string>(StringComparer.Ordinal);
            errors.Add(statusCode, codes);
        }

        codes.Add(code);
    }

    /// <summary>Описывает компонент перечисления как набор строковых значений без <c>null</c>.</summary>
    private static void DescribeStringEnum(OpenApiDocument document, string name)
    {
        if (document.Components?.Schemas?.TryGetValue(name, out var component) == true &&
            component is OpenApiSchema { Enum: { } values } schema)
        {
            // Nullable enum properties carry their own null alternative to this component.
            schema.Type = JsonSchemaType.String;
            schema.Enum = values.Where(value => value is not null).ToList();
        }
    }
}
