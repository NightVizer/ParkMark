using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.History;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/admin/history")]
[ApiAccess(ApiAccessLevel.Administrator)]
[Authorize(Policy = ApiPolicies.Admin)]
public sealed class AdminHistoryController(
    IHistoryCoordinator history,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Ищет записи истории по периоду, этажу и строке поиска постранично, новые первыми.</summary>
    [HttpPost("search")]
    [EndpointSummary("Найти записи в истории")]
    [EndpointDescription("Если записей нет, items пуст.")]
    [Consumes("application/json")]
    [ProducesResponseType<Page<HistoryItemResponse>>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> Search([FromBody] HistorySearchRequest request, CancellationToken ct) =>
        responder.Ok(
            await history.SearchAsync(user.UserId, HistoryMapping.ToQuery(request), ct),
            page => PageMapping.ToResponse(page, HistoryMapping.ToResponse));

    /// <summary>Возвращает подробности записи истории.</summary>
    [HttpGet("{historyId}")]
    [EndpointSummary("Получить детали записи истории")]
    [EndpointDescription("После обезличивания anonymized имеет значение true, а поля с личностью пусты.")]
    [ProducesResponseType<HistoryDetailsResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "history_not_found")]
    public async Task<IActionResult> Get([FromRoute] Guid historyId, CancellationToken ct) =>
        responder.Ok(await history.GetAsync(user.UserId, historyId, ct), HistoryMapping.ToResponse);
}
