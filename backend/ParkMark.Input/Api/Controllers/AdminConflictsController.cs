using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/admin/conflicts")]
[ApiAccess(ApiAccessLevel.Administrator)]
[Authorize(Policy = ApiPolicies.Admin)]
public sealed class AdminConflictsController : ControllerBase
{
    /// <summary>Заглушка получения списка конфликтов с фильтрацией по состоянию. Возвращает <c>501</c>.</summary>
    [HttpGet]
    [EndpointSummary("Получить список конфликтов")]
    [EndpointDescription("Фильтр state принимает open и resolved.")]
    [ProducesResponseType<Page<ConflictResponse>>(StatusCodes.Status200OK, "application/json")]
    [ApiStub]
    public IActionResult List([FromQuery] ConflictListQuery query) =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка разрешения конфликта с возможностью исправить состояние места. Возвращает <c>501</c>.</summary>
    [HttpPost("{historyId}/resolve")]
    [EndpointSummary("Разрешить конфликт")]
    [EndpointDescription("correction позволяет исправить состояние места в той же операции. При автоматическом разрешении resolvedBy отсутствует или имеет значение null.")]
    [Consumes("application/json")]
    [ProducesResponseType<ConflictResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "conflict_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "conflict_already_resolved", "transition_not_allowed")]
    [ApiStub]
    public IActionResult Resolve(
        [FromRoute] Guid historyId,
        [FromBody] ResolveConflictRequest request) =>
        StatusCode(StatusCodes.Status501NotImplemented);
}
