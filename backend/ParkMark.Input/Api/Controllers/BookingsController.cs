using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.Bookings;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/bookings")]
public sealed class BookingsController(
    IBookingCoordinator bookings,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    private const string NoSpotsDescription = "При `no_spots` передаётся `alternativeAddress`.";
    private const string ArriveNoSpotsDescription = "При `no_spots` передаётся `alternativeAddress`, бронь отменяется.";

    /// <summary>Создаёт предварительную бронь со сроком первого часа; место до «Я приехал» не раскрывается.</summary>
    [HttpPost]
    [EndpointSummary("Создать предварительную бронь")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status201Created, "application/json")]
    [ApiErrors(StatusCodes.Status409Conflict, "no_spots", "booking_already_active", "already_occupying",
        Description = NoSpotsDescription)]
    public async Task<IActionResult> Create(CancellationToken ct) =>
        responder.Created(await bookings.CreateAsync(user.UserId, ct), BookingMapping.ToResponse);

    /// <summary>Возвращает текущую предварительную бронь пользователя или <c>204</c>, если её нет.</summary>
    [HttpGet("current")]
    [EndpointSummary("Получить текущую предварительную бронь")]
    [EndpointDescription("При отсутствии активной брони предусмотрен ответ 204.")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GetCurrent(CancellationToken ct) =>
        await bookings.GetCurrentAsync(user.UserId, ct) is { } booking
            ? Ok(BookingMapping.ToResponse(booking))
            : NoContent();

    /// <summary>Продлевает предварительную бронь, когда продление предложено.</summary>
    [HttpPost("{bookingId}/extend")]
    [EndpointSummary("Продлить предварительную бронь")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "booking_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "extension_not_offered", "extension_already_used", "booking_not_active")]
    public async Task<IActionResult> Extend([FromRoute] Guid bookingId, CancellationToken ct) =>
        responder.Ok(await bookings.ExtendAsync(user.UserId, bookingId, ct), BookingMapping.ToResponse);

    /// <summary>Подтверждает прибытие и возвращает назначенное место с номером и этажом.</summary>
    [HttpPost("{bookingId}/arrive")]
    [EndpointSummary("Подтвердить прибытие")]
    [EndpointDescription("Повтор запроса для уже реализованной брони возвращает тот же результат с назначенным местом.")]
    [ProducesResponseType<ArrivalResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "booking_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "no_spots", "booking_not_active",
        Description = ArriveNoSpotsDescription)]
    public async Task<IActionResult> Arrive([FromRoute] Guid bookingId, CancellationToken ct) =>
        responder.Ok(await bookings.ArriveAsync(user.UserId, bookingId, ct), BookingMapping.ToResponse);

    /// <summary>Отменяет предварительную бронь; повтор — тоже <c>204</c>.</summary>
    [HttpDelete("{bookingId}")]
    [EndpointSummary("Отменить предварительную бронь")]
    [EndpointDescription("Повтор для завершённой брони не меняет её исход.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status404NotFound, "booking_not_found")]
    public async Task<IActionResult> Cancel([FromRoute] Guid bookingId, CancellationToken ct) =>
        responder.NoContent(await bookings.CancelAsync(user.UserId, bookingId, ct));
}
