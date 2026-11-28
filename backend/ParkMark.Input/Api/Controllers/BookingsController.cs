using Microsoft.AspNetCore.Mvc;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.OpenApi;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/bookings")]
public sealed class BookingsController : ControllerBase
{
    private const string NoSpotsDescription = "При `no_spots` передаётся `alternativeAddress`.";
    private const string ArriveNoSpotsDescription = "При `no_spots` передаётся `alternativeAddress`, бронь отменяется.";

    /// <summary>Заглушка создания предварительной брони. Возвращает <c>501</c>.</summary>
    [HttpPost]
    [EndpointSummary("Создать предварительную бронь")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status201Created, "application/json")]
    [ApiErrors(StatusCodes.Status409Conflict, "no_spots", "booking_already_active", "already_occupying",
        Description = NoSpotsDescription)]
    [ApiStub]
    public IActionResult Create() =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка получения текущей предварительной брони пользователя. Возвращает <c>501</c>.</summary>
    [HttpGet("current")]
    [EndpointSummary("Получить текущую предварительную бронь")]
    [EndpointDescription("При отсутствии активной брони предусмотрен ответ 204.")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiStub]
    public IActionResult GetCurrent() =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка продления предварительной брони по её идентификатору. Возвращает <c>501</c>.</summary>
    [HttpPost("{bookingId}/extend")]
    [EndpointSummary("Продлить предварительную бронь")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "booking_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "extension_not_offered", "extension_already_used", "booking_not_active")]
    [ApiStub]
    public IActionResult Extend([FromRoute] Guid bookingId) =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка подтверждения прибытия с возвратом назначенного места. Возвращает <c>501</c>.</summary>
    [HttpPost("{bookingId}/arrive")]
    [EndpointSummary("Подтвердить прибытие")]
    [EndpointDescription("Повтор запроса для уже реализованной брони возвращает тот же результат с назначенным местом.")]
    [ProducesResponseType<ArrivalResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "booking_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "no_spots", "booking_not_active",
        Description = ArriveNoSpotsDescription)]
    [ApiStub]
    public IActionResult Arrive([FromRoute] Guid bookingId) =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка отмены предварительной брони. Возвращает <c>501</c>.</summary>
    [HttpDelete("{bookingId}")]
    [EndpointSummary("Отменить предварительную бронь")]
    [EndpointDescription("Повтор для завершённой брони не меняет её исход.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status404NotFound, "booking_not_found")]
    [ApiStub]
    public IActionResult Cancel([FromRoute] Guid bookingId) =>
        StatusCode(StatusCodes.Status501NotImplemented);
}
