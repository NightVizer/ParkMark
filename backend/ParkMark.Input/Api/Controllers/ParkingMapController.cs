using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/parking")]
public sealed class ParkingMapController(
    IParkingMapCoordinator map,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Возвращает карту парковки глазами текущего пользователя и его собственное состояние.</summary>
    [HttpGet("map")]
    [EndpointSummary("Получить карту парковки")]
    [EndpointDescription("availableForMe — подходящая пользователю вместимость N. Статус Booked — свободное место, которое держит предварительная бронь: его по-прежнему можно занять, назначить или закрыть, и оно входит в N. Поля occupant и heldBooking заполняются только для администратора; heldBooking.bookingId — для отмены брони администратором.")]
    [ProducesResponseType<ParkingMapResponse>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> GetMap(CancellationToken ct) =>
        responder.Ok(await map.GetMapAsync(user.UserId, ct), ParkingMapping.ToResponse);
}
