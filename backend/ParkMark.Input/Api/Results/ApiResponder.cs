using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Validation;

namespace ParkMark.Input.Api.Results;

/// <summary>
/// Переводит исход сценария в HTTP-ответ: успех — статус операции, отказ — <see cref="ApiProblem"/> со статусом из
/// каталога. Контроллер не выбирает статус отказа сам.
/// </summary>
public interface IApiResponder
{
    /// <summary>Успех — <c>204</c> без тела, отказ — ошибка по коду сценария.</summary>
    IActionResult NoContent(ScenarioResult result);

    /// <summary>Успех — <c>200</c> с DTO из данных сценария, отказ — ошибка по коду сценария.</summary>
    IActionResult Ok<TView, TBody>(ScenarioResult<TView> result, Func<TView, TBody> map);

    /// <summary>Успех — <c>201</c> с DTO из данных сценария, отказ — ошибка по коду сценария.</summary>
    IActionResult Created<TView, TBody>(ScenarioResult<TView> result, Func<TView, TBody> map);

    /// <summary>
    /// Отказ сценария: ошибка по его коду, при «Мест нет» — с адресом запасной парковки, при названном сценарием поле —
    /// с ошибкой этого поля.
    /// </summary>
    IActionResult Problem(ScenarioError error);

    /// <summary>Ошибка по коду с необязательными ошибками полей.</summary>
    IActionResult Problem(string code, IReadOnlyDictionary<string, string[]>? errors = null);
}

/// <inheritdoc />
internal sealed class ApiResponder(IApiProblemFactory problems) : IApiResponder
{
    /// <inheritdoc />
    public IActionResult NoContent(ScenarioResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Error is { } error ? Problem(error) : new NoContentResult();
    }

    /// <inheritdoc />
    public IActionResult Ok<TView, TBody>(ScenarioResult<TView> result, Func<TView, TBody> map)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(map);
        return result.Error is { } error ? Problem(error) : new OkObjectResult(map(result.Data!));
    }

    /// <inheritdoc />
    public IActionResult Created<TView, TBody>(ScenarioResult<TView> result, Func<TView, TBody> map)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(map);
        return result.Error is { } error
            ? Problem(error)
            : new ObjectResult(map(result.Data!)) { StatusCode = StatusCodes.Status201Created };
    }

    /// <inheritdoc />
    public IActionResult Problem(ScenarioError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var errors = error.Field is { } field
            ? new Dictionary<string, string[]> { [field] = [ValidationErrors.InvalidValue] }
            : null;
        return ToResult(problems.Create(error.Code, errors, error.AlternativeAddress));
    }

    /// <inheritdoc />
    public IActionResult Problem(string code, IReadOnlyDictionary<string, string[]>? errors = null) =>
        ToResult(problems.Create(code, errors));

    private static ObjectResult ToResult(ApiProblem problem) =>
        new(problem)
        {
            StatusCode = problem.Status,
            ContentTypes = { IApiProblemFactory.MediaType },
            DeclaredType = typeof(ApiProblem)
        };
}
