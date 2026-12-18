using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.Offline;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/offline-sync")]
public sealed class OfflineSyncController(
    IOfflineSyncCoordinator offline,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Принимает пакет офлайн-действий и возвращает исход каждого; пустой пакет — пустой список исходов.</summary>
    [HttpPost]
    [EndpointSummary("Отправить пакет офлайн-событий")]
    [EndpointDescription("Исход определяется по каждому событию: принято, отклонено или конфликт. События применяются и results возвращаются в порядке sequence. Повтор с тем же clientEventId возвращает первый результат.")]
    [Consumes("application/json")]
    [ProducesResponseType<OfflineSyncResponse>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> Submit([FromBody] OfflineSyncRequest request, CancellationToken ct) =>
        responder.Ok(
            await offline.SubmitAsync(user.UserId, OfflineMapping.ToCommands(request), ct),
            OfflineMapping.ToResponse);
}
