using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ParkMark.Coordination.History;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/admin/analytics")]
[ApiAccess(ApiAccessLevel.Administrator)]
[Authorize(Policy = ApiPolicies.Admin)]
public sealed class AdminAnalyticsController(
    IHistoryCoordinator history,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>
    /// Возвращает загрузку этажей на начало каждого интервала окна <c>[from, to)</c>; окно больше
    /// <see cref="AnalyticsRange.MaxBuckets"/> интервалов отклоняется.
    /// </summary>
    [HttpGet("occupancy")]
    [EndpointSummary("Получить аналитику занятости")]
    [EndpointDescription("occupied и available показывают занятость и доступную вместимость по этажам за интервалы. Если данных нет, возвращается 200 с пустыми рядами. Окно — не больше 10 000 интервалов: иначе 400 validation_failed с полем bucketMinutes.")]
    [ProducesResponseType<OccupancyAnalyticsResponse>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> GetOccupancy([FromQuery] AnalyticsQuery query, CancellationToken ct) =>
        responder.Ok(
            await history.GetOccupancyAsync(user.UserId, HistoryMapping.ToRange(query), ct),
            HistoryMapping.ToResponse);

    /// <summary>Возвращает число принятых запросов брони и отказов «Мест нет» за окно <c>[from, to)</c>.</summary>
    [HttpGet("requests")]
    [EndpointSummary("Получить аналитику запросов")]
    [EndpointDescription("succeeded — число успешных броней, refusedNoSpots — число отказов «Мест нет». Если данных нет, возвращается 200 с пустыми рядами.")]
    [ProducesResponseType<RequestAnalyticsResponse>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> GetRequests(
        [FromQuery, BindRequired] DateTimeOffset from,
        [FromQuery, BindRequired] DateTimeOffset to,
        CancellationToken ct) =>
        responder.Ok(
            await history.GetRequestsAsync(user.UserId, HistoryMapping.ToRange(from, to), ct),
            HistoryMapping.ToResponse);
}
