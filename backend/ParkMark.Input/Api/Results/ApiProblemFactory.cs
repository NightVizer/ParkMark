using ParkMark.Input.Api.Contracts;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Api.Results;

/// <summary>Строит тело ответа об ошибке. Единственный источник <see cref="ApiProblem"/> для всех частей слоя.</summary>
internal interface IApiProblemFactory
{
    /// <summary>Тип содержимого ответа об ошибке.</summary>
    public const string MediaType = "application/problem+json";

    /// <summary>
    /// Строит ошибку по коду из каталога: статус, заголовок, <c>type</c> и <c>traceId</c> текущего запроса. Код,
    /// которого нет в каталоге, становится <c>internal_error</c> с событием журнала.
    /// </summary>
    ApiProblem Create(string code, IReadOnlyDictionary<string, string[]>? errors = null, string? alternativeAddress = null);
}

/// <inheritdoc />
internal sealed class ApiProblemFactory(
    IHttpContextAccessor httpContext,
    IAppLogger<ApiProblemFactory> logger) : IApiProblemFactory
{
    private const string TypePrefix = "urn:parkmark:error:";

    private static readonly ApiErrorDescriptor InternalError =
        ApiErrorCatalog.TryGet(ApiErrorCatalog.InternalError, out var descriptor)
            ? descriptor
            : throw new InvalidOperationException("В каталоге ошибок нет internal_error.");

    /// <inheritdoc />
    public ApiProblem Create(
        string code,
        IReadOnlyDictionary<string, string[]>? errors = null,
        string? alternativeAddress = null)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (!ApiErrorCatalog.TryGet(code, out var descriptor))
        {
            logger.Log(LogSeverity.Error, new LogEntry(
                "api.unknown-code", "Код отказа {Code} не описан в каталоге ошибок", ("Code", code)));
            code = ApiErrorCatalog.InternalError;
            descriptor = InternalError;
            errors = null;
            alternativeAddress = null;
        }

        return new ApiProblem
        {
            Type = TypePrefix + code,
            Title = descriptor.Title,
            Status = descriptor.Status,
            Code = code,
            TraceId = httpContext.HttpContext?.TraceIdentifier ?? string.Empty,
            Errors = errors?.ToDictionary(error => error.Key, error => error.Value, StringComparer.Ordinal),
            AlternativeAddress = alternativeAddress
        };
    }
}
