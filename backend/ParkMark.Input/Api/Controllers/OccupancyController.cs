using Microsoft.AspNetCore.Mvc;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.OpenApi;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/spots/{spotId}")]
public sealed class OccupancyController : ControllerBase
{
    /// <summary>Заглушка ручного занятия указанного парковочного места. Возвращает <c>501</c>.</summary>
    [HttpPost("occupy")]
    [EndpointSummary("Занять место")]
    [EndpointDescription("Повтор с тем же clientEventId возвращает первый результат.")]
    [Consumes("application/json")]
    [ProducesResponseType<OccupancyResultResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "spot_not_free", "spot_unavailable", "spot_not_allowed", "booking_active", "already_occupying")]
    [ApiStub]
    public IActionResult Occupy(
        [FromRoute] Guid spotId,
        [FromBody] ManualActionRequest request) =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка ручного освобождения указанного парковочного места. Возвращает <c>501</c>.</summary>
    [HttpPost("release")]
    [EndpointSummary("Освободить место")]
    [EndpointDescription("Повтор с тем же clientEventId возвращает первый результат.")]
    [Consumes("application/json")]
    [ProducesResponseType<OccupancyResultResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "not_your_spot")]
    [ApiStub]
    public IActionResult Release(
        [FromRoute] Guid spotId,
        [FromBody] ManualActionRequest request) =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка обработки ответа пользователя на ночной запрос о сохранении места. Возвращает <c>501</c>.</summary>
    [HttpPost("night-check")]
    [EndpointSummary("Ответить на ночной запрос")]
    [EndpointDescription("Значение true в keepSpot («да») продлевает занятие на следующий день, false («нет») освобождает место.")]
    [Consumes("application/json")]
    [ProducesResponseType<OccupancyResultResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "night_check_not_pending", "not_your_spot")]
    [ApiStub]
    public IActionResult AnswerNightCheck(
        [FromRoute] Guid spotId,
        [FromBody] NightCheckAnswerRequest request) =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка обработки ответа пользователя на просьбу администратора освободить место. Возвращает <c>501</c>.</summary>
    [HttpPost("move-answer")]
    [EndpointSummary("Ответить на вопрос об освобождении места")]
    [EndpointDescription("Ответ на вопрос администратора «уберёте машину?». Значение true в willMove («уберу») сразу освобождает место, false («нет») оставляет его занятым. Ответ уходит администратору.")]
    [Consumes("application/json")]
    [ProducesResponseType<OccupancyResultResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "spot_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "move_question_not_pending", "not_your_spot")]
    [ApiStub]
    public IActionResult AnswerMoveRequest(
        [FromRoute] Guid spotId,
        [FromBody] MoveAnswerRequest request) =>
        StatusCode(StatusCodes.Status501NotImplemented);
}
