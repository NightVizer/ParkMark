using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/admin/users")]
[ApiAccess(ApiAccessLevel.Administrator)]
[Authorize(Policy = ApiPolicies.Admin)]
public sealed class AdminUsersController(
    IAccountCoordinator accounts,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Ищет сотрудников по ФИО или ID сотрудника постранично.</summary>
    [HttpPost("search")]
    [EndpointSummary("Найти сотрудников")]
    [EndpointDescription("search — поиск по ФИО или ID сотрудника для действия «Назначить место». Строка поиска передаётся в теле, а не в URL.")]
    [Consumes("application/json")]
    [ProducesResponseType<Page<UserSummaryResponse>>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> Search([FromBody] UserSearchRequest request, CancellationToken ct) =>
        responder.Ok(
            await accounts.SearchUsersAsync(user.UserId, request.Search, request.Cursor, request.Limit, ct),
            page => PageMapping.ToResponse(page, AccountMapping.ToResponse));
}
