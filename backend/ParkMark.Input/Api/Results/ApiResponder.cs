using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Results;

/// <summary>
/// Переводит исход сценария в HTTP-ответ: успех — статус операции, отказ — <see cref="ApiProblem"/> со статусом из
/// каталога. Контроллер не выбирает статус отказа сам.
/// </summary>
public interface IApiResponder
{
    /// <summary>Успех — <c>204</c> без тела, отказ — ошибка по коду сценария.</summary>
    IActionResult NoContent(ScenarioResult result);

    /// <summary>Ошибка по коду с необязательными ошибками полей.</summary>
    IActionResult Problem(string code, IReadOnlyDictionary<string, string[]>? errors = null);
}

/// <inheritdoc />
internal sealed class ApiResponder(IApiProblemFactory problems) : IApiResponder
{
    private const string ProblemMediaType = "application/problem+json";

    /// <inheritdoc />
    public IActionResult NoContent(ScenarioResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Error is { } error ? Denied(error) : new NoContentResult();
    }

    /// <inheritdoc />
    public IActionResult Problem(string code, IReadOnlyDictionary<string, string[]>? errors = null) =>
        ToResult(problems.Create(code, errors));

    private IActionResult Denied(ScenarioError error) =>
        ToResult(problems.Create(error.Code, alternativeAddress: error.AlternativeAddress));

    private static ObjectResult ToResult(ApiProblem problem) =>
        new(problem)
        {
            StatusCode = problem.Status,
            ContentTypes = { ProblemMediaType },
            DeclaredType = typeof(ApiProblem)
        };
}
