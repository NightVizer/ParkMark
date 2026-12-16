using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/spots/{spotId}")]
public sealed class OccupancyController(
    IOccupancyCoordinator occupancy,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Отмечает «Занял» на указанном месте; повтор с тем же <c>clientEventId</c> возвращает первый результат.</summary>
    [HttpPost("occupy")]
    [EndpointSummary("Занять место")]
    [EndpointDescription("Повтор с тем же clientEventId возвращает первый результат.")]
    [Consumes("application/json")]
    [ProducesResponseType<OccupancyResultResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "spot_not_free", "spot_unavailable", "spot_not_allowed", "booking_active", "already_occupying")]
    public async Task<IActionResult> Occupy(
        [FromRoute] Guid spotId,
        [FromBody] ManualActionRequest request,
        CancellationToken ct) =>
        responder.Ok(
            await occupancy.OccupyAsync(user.UserId, spotId, ParkingMapping.ToCommand(request), ct),
            ParkingMapping.ToResponse);

    /// <summary>Отмечает «Освободить» своего места; повтор с тем же <c>clientEventId</c> возвращает первый результат.</summary>
    [HttpPost("release")]
    [EndpointSummary("Освободить место")]
    [EndpointDescription("Повтор с тем же clientEventId возвращает первый результат.")]
    [Consumes("application/json")]
    [ProducesResponseType<OccupancyResultResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "not_your_spot")]
    public async Task<IActionResult> Release(
        [FromRoute] Guid spotId,
        [FromBody] ManualActionRequest request,
        CancellationToken ct) =>
        responder.Ok(
            await occupancy.ReleaseAsync(user.UserId, spotId, ParkingMapping.ToCommand(request), ct),
            ParkingMapping.ToResponse);

    /// <summary>Принимает ответ владельца занятия на ночной вопрос о сохранении места.</summary>
    [HttpPost("night-check")]
    [EndpointSummary("Ответить на ночной запрос")]
    [EndpointDescription("Значение true в keepSpot («да») продлевает занятие на следующий день, false («нет») освобождает место.")]
    [Consumes("application/json")]
    [ProducesResponseType<OccupancyResultResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "night_check_not_pending", "not_your_spot")]
    public async Task<IActionResult> AnswerNightCheck(
        [FromRoute] Guid spotId,
        [FromBody] NightCheckAnswerRequest request,
        CancellationToken ct) =>
        responder.Ok(
            await occupancy.AnswerNightCheckAsync(user.UserId, spotId, request.KeepSpot, ct),
            ParkingMapping.ToResponse);

    /// <summary>Принимает ответ владельца занятия на вопрос администратора «уберёте машину?».</summary>
    [HttpPost("move-answer")]
    [EndpointSummary("Ответить на вопрос об освобождении места")]
    [EndpointDescription("Ответ на вопрос администратора «уберёте машину?». Значение true в willMove («уберу») сразу освобождает место, false («нет») оставляет его занятым. Ответ уходит администратору.")]
    [Consumes("application/json")]
    [ProducesResponseType<OccupancyResultResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "move_question_not_pending", "not_your_spot")]
    public async Task<IActionResult> AnswerMoveRequest(
        [FromRoute] Guid spotId,
        [FromBody] MoveAnswerRequest request,
        CancellationToken ct) =>
        responder.Ok(
            await occupancy.AnswerMoveRequestAsync(user.UserId, spotId, request.WillMove, ct),
            ParkingMapping.ToResponse);
}
