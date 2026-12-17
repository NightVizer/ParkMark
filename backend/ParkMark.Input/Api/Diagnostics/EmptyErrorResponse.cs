using Microsoft.AspNetCore.Diagnostics;
using ParkMark.Coordination;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Api.Validation;

namespace ParkMark.Input.Api.Diagnostics;

/// <summary>
/// Ответы платформы без тела, которые возникают до операции, переводятся в <see cref="Contracts.ApiProblem"/>:
/// <list type="bullet">
/// <item>неизвестный путь (<c>404</c> без выбранного маршрута) → <c>404 route_not_found</c>;</item>
/// <item>известный путь с другим методом → <c>405 method_not_allowed</c>, заголовок <c>Allow</c> сохраняется;</item>
/// <item>тело не в JSON (пустой <c>415</c> при выборе маршрута или привязке) → <c>400 validation_failed</c> с ключом
/// <c>$</c>: для клиента это та же ошибка, что и битый JSON.</item>
/// </list>
/// Ответы операций с телом сюда не попадают: обработчик страниц статуса срабатывает только на пустые ответы.
/// </summary>
internal static class EmptyErrorResponse
{
    /// <summary>Обработчик страниц статуса.</summary>
    public static async Task WriteAsync(StatusCodeContext context)
    {
        var http = context.HttpContext;
        var (code, errors) = http.Response.StatusCode switch
        {
            StatusCodes.Status404NotFound when http.GetEndpoint() is null => (ApiErrorCatalog.RouteNotFound, null),
            StatusCodes.Status405MethodNotAllowed => (ApiErrorCatalog.MethodNotAllowed, null),
            StatusCodes.Status415UnsupportedMediaType => (CoordinationErrorCodes.ValidationFailed, UnreadableBody()),
            _ => ((string?)null, (IReadOnlyDictionary<string, string[]>?)null)
        };
        if (code is null)
            return;

        await ApiProblemWriter.WriteAsync(http, code, errors, http.RequestAborted);
    }

    private static IReadOnlyDictionary<string, string[]> UnreadableBody()
    {
        var errors = new ValidationErrors();
        errors.Add(ValidationErrors.BodyPath, ValidationErrors.UnreadableBody);
        return errors.ToDictionary();
    }
}
