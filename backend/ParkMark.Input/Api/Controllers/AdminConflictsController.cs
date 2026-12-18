using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.Offline;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/admin/conflicts")]
[ApiAccess(ApiAccessLevel.Administrator)]
[Authorize(Policy = ApiPolicies.Admin)]
public sealed class AdminConflictsController(
    IConflictAdminCoordinator conflicts,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Возвращает страницу офлайн-конфликтов, новые первыми; фильтр — открытые или разрешённые.</summary>
    [HttpGet]
    [EndpointSummary("Получить список конфликтов")]
    [EndpointDescription("Фильтр state принимает open и resolved.")]
    [ProducesResponseType<Page<ConflictResponse>>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> List([FromQuery] ConflictListQuery query, CancellationToken ct) =>
        responder.Ok(
            await conflicts.ListConflictsAsync(user.UserId, OfflineMapping.ToQuery(query), ct),
            page => PageMapping.ToResponse(page, OfflineMapping.ToResponse));

    /// <summary>Разрешает офлайн-конфликт с причиной и, если задано, исправляет место той же операцией.</summary>
    [HttpPost("{historyId}/resolve")]
    [EndpointSummary("Разрешить конфликт")]
    [EndpointDescription("correction позволяет исправить состояние места в той же операции. При автоматическом разрешении resolvedBy отсутствует или имеет значение null.")]
    [Consumes("application/json")]
    [ProducesResponseType<ConflictResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status400BadRequest, "user_not_found")]
    [ApiErrors(StatusCodes.Status404NotFound, "conflict_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "conflict_already_resolved", "transition_not_allowed", "spot_not_allowed")]
    public async Task<IActionResult> Resolve(
        [FromRoute] Guid historyId,
        [FromBody] ResolveConflictRequest request,
        CancellationToken ct) =>
        responder.Ok(
            await conflicts.ResolveConflictAsync(user.UserId, historyId, OfflineMapping.ToCommand(request), ct),
            OfflineMapping.ToResponse);
}
