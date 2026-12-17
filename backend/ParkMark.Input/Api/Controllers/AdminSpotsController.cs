using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/admin")]
[ApiAccess(ApiAccessLevel.Administrator)]
[Authorize(Policy = ApiPolicies.Admin)]
public sealed class AdminSpotsController(
    IAdminSpotCoordinator spots,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Закрывает место с причиной; занятое место закрывается без освобождения.</summary>
    [HttpPost("spots/{spotId}/close")]
    [EndpointSummary("Закрыть место")]
    [EndpointDescription("Причина обязательна (FR-34): без неё 400 validation_failed.")]
    [Consumes("application/json")]
    [ProducesResponseType<AdminSpotActionResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "transition_not_allowed")]
    public async Task<IActionResult> Close(
        [FromRoute] Guid spotId,
        [FromBody] CloseSpotRequest request,
        CancellationToken ct) =>
        responder.Ok(await spots.CloseSpotAsync(user.UserId, spotId, request.Reason, ct), ParkingMapping.ToResponse);

    /// <summary>Открывает закрытое место с причиной: оно возвращается во вместимость.</summary>
    [HttpPost("spots/{spotId}/reopen")]
    [EndpointSummary("Открыть место")]
    [EndpointDescription("Возвращает место в работу. Причина обязательна (FR-34): без неё 400 validation_failed.")]
    [Consumes("application/json")]
    [ProducesResponseType<AdminSpotActionResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "transition_not_allowed")]
    public async Task<IActionResult> Reopen(
        [FromRoute] Guid spotId,
        [FromBody] ReopenSpotRequest request,
        CancellationToken ct) =>
        responder.Ok(await spots.ReopenSpotAsync(user.UserId, spotId, request.Reason, ct), ParkingMapping.ToResponse);

    /// <summary>Освобождает занятое место с вопросом владельцу или, при <c>doNotAskOwner</c>, сразу.</summary>
    [HttpPost("spots/{spotId}/release")]
    [EndpointSummary("Освободить место администратором")]
    [EndpointDescription("По умолчанию владельцу уходит вопрос, уберёт ли он машину. Значение true в doNotAskOwner означает освобождение без вопроса (место на карте занято, а физически пустое). Пока владелец не ответил, место остаётся занятым, ответ приходит администратору уведомлением. Причина обязательна (FR-34): без неё 400 validation_failed.")]
    [Consumes("application/json")]
    [ProducesResponseType<AdminSpotActionResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "transition_not_allowed")]
    public async Task<IActionResult> Release(
        [FromRoute] Guid spotId,
        [FromBody] AdminReleaseSpotRequest request,
        CancellationToken ct) =>
        responder.Ok(
            await spots.ReleaseSpotAsync(user.UserId, spotId, request.Reason, request.DoNotAskOwner, ct),
            ParkingMapping.ToResponse);

    /// <summary>Назначает свободное место сотруднику или, без <c>targetUserId</c>, самому администратору.</summary>
    [HttpPost("spots/{spotId}/assign")]
    [EndpointSummary("Назначить место")]
    [EndpointDescription("Назначает место себе или сотруднику. При отсутствии targetUserId администратор назначает место себе. Причина обязательна (FR-34): без неё 400 validation_failed.")]
    [Consumes("application/json")]
    [ProducesResponseType<AdminSpotActionResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status400BadRequest, "user_not_found")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "transition_not_allowed", "spot_not_allowed")]
    public async Task<IActionResult> Assign(
        [FromRoute] Guid spotId,
        [FromBody] AssignSpotRequest request,
        CancellationToken ct) =>
        responder.Ok(
            await spots.AssignSpotAsync(user.UserId, spotId, request.TargetUserId, request.Reason, ct),
            ParkingMapping.ToResponse);

    /// <summary>«Освободить все»: снимает все занятия парковки и возвращает число освобождённых мест.</summary>
    [HttpPost("parking/release-all")]
    [EndpointSummary("Освободить все места")]
    [EndpointDescription("Освобождает все занятые места парковки. Тем, кто их занимал, отправляется уведомление, брони не сбрасываются. Причина обязательна: без неё 400 validation_failed.")]
    [Consumes("application/json")]
    [ProducesResponseType<ReleaseAllResponse>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> ReleaseAll([FromBody] ReleaseAllRequest request, CancellationToken ct) =>
        responder.Ok(await spots.ReleaseAllAsync(user.UserId, request.Reason, ct), ParkingMapping.ToResponse);
}
