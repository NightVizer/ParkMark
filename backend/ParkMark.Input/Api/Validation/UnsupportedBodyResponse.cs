using Microsoft.AspNetCore.Diagnostics;
using ParkMark.Coordination;
using ParkMark.Input.Api.Results;

namespace ParkMark.Input.Api.Validation;

/// <summary>
/// Тело не в JSON (нет <c>Content-Type</c> или он другой) платформа отвергает пустым <c>415</c> — при выборе маршрута
/// или при привязке. Для клиента это та же ошибка всего тела, что и битый JSON, поэтому ответ заменяется на
/// <c>400 validation_failed</c>. Прочие ответы без тела (<c>404</c> неизвестного маршрута, <c>405</c>) не меняются.
/// </summary>
internal static class UnsupportedBodyResponse
{
    /// <summary>Обработчик страниц статуса: переписывает только пустой <c>415</c>.</summary>
    public static async Task WriteAsync(StatusCodeContext context)
    {
        var http = context.HttpContext;
        if (http.Response.StatusCode != StatusCodes.Status415UnsupportedMediaType)
            return;

        var errors = new ValidationErrors();
        errors.Add(ValidationErrors.BodyPath, ValidationErrors.UnreadableBody);
        var problem = http.RequestServices.GetRequiredService<IApiProblemFactory>()
            .Create(CoordinationErrorCodes.ValidationFailed, errors.ToDictionary());

        http.Response.StatusCode = problem.Status;
        await http.Response.WriteAsJsonAsync(problem, options: null, IApiProblemFactory.MediaType, http.RequestAborted);
    }
}
