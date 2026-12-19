using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.Bookings;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/admin/bookings")]
[ApiAccess(ApiAccessLevel.Administrator)]
[Authorize(Policy = ApiPolicies.Admin)]
public sealed class AdminBookingsController(
    IBookingCoordinator bookings,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    [HttpDelete("{bookingId}")]
    [EndpointSummary("Отменить предварительную бронь администратором")]
    [EndpointDescription("Отменяет ожидающую бронь и уведомляет её владельца. Повтор для отменённой или истёкшей брони возвращает 204. После прибытия используйте операцию освобождения места.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status404NotFound, "booking_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "booking_not_active")]
    public async Task<IActionResult> Cancel([FromRoute] Guid bookingId, CancellationToken ct) =>
        responder.NoContent(await bookings.CancelByAdminAsync(user.UserId, bookingId, ct));
}
