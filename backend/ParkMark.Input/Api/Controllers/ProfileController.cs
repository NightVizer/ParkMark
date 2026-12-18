using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/me")]
public sealed class ProfileController(
    IAccountCoordinator accounts,
    ISessionTokens sessionTokens,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    private const string ActiveStateDescription =
        "Метку нельзя менять, пока у пользователя есть действующая бронь или занятое место.";

    /// <summary>Возвращает профиль текущего пользователя с ролью и метками.</summary>
    [HttpGet]
    [EndpointSummary("Получить текущий профиль")]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        responder.Ok(await accounts.GetProfileAsync(user.UserId, ct), AccountMapping.ToResponse);

    /// <summary>
    /// Меняет пароль: текущий сеанс остаётся, прочие refresh-токены пользователя отзываются. В ответе новый
    /// access-токен с ролью из БД, а не из токена запроса, и прежний refresh-токен.
    /// </summary>
    [HttpPut("password")]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [EndpointSummary("Сменить пароль")]
    [EndpointDescription("Требуется действующий refresh-токен текущего сеанса. В ответе новый access-токен и прежний refresh-токен. Прочие refresh-токены пользователя отзываются.")]
    [Consumes("application/json")]
    [ProducesResponseType<TokenPairResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status400BadRequest, "wrong_current_password")]
    [ApiErrors(StatusCodes.Status401Unauthorized, "invalid_refresh_token")]
    [ApiErrors(StatusCodes.Status429TooManyRequests, "too_many_requests")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct) =>
        responder.Ok(
            await accounts.ChangePasswordAsync(
                user.UserId, request.CurrentPassword, request.NewPassword, request.RefreshToken, ct),
            session => sessionTokens.ReissueAccess(session.UserId, session.Role, request.RefreshToken));

    /// <summary>Меняет логин текущего пользователя, подтверждённый текущим паролем.</summary>
    [HttpPut("login")]
    [EndpointSummary("Сменить логин")]
    [EndpointDescription("Логин по умолчанию равен ID сотрудника. Новый логин должен содержать минимум 6 символов, включая хотя бы одну букву и одну цифру.")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status400BadRequest, "validation_failed", "wrong_current_password")]
    [ApiErrors(StatusCodes.Status409Conflict, "login_taken")]
    public async Task<IActionResult> ChangeLogin([FromBody] ChangeLoginRequest request, CancellationToken ct) =>
        responder.NoContent(await accounts.ChangeLoginAsync(user.UserId, request.NewLogin, request.CurrentPassword, ct));

    /// <summary>Ставит метку текущему пользователю.</summary>
    [HttpPut("tags/{tag}")]
    [EndpointSummary("Добавить метку пользователя")]
    [EndpointDescription("Ставит метку текущему пользователю, повтор безопасен. Неизвестная метка даёт 400 validation_failed.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status400BadRequest, "validation_failed")]
    [ApiErrors(StatusCodes.Status409Conflict, "active_state", Description = ActiveStateDescription)]
    public async Task<IActionResult> SetTag([FromRoute] UserTagDto tag, CancellationToken ct) =>
        responder.NoContent(await accounts.ChangeOwnTagAsync(user.UserId, ContractEnums.ToModel(tag), enable: true, ct));

    /// <summary>Снимает метку у текущего пользователя.</summary>
    [HttpDelete("tags/{tag}")]
    [EndpointSummary("Удалить метку пользователя")]
    [EndpointDescription("Снимает метку текущего пользователя, повтор безопасен.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status409Conflict, "active_state", Description = ActiveStateDescription)]
    public async Task<IActionResult> RemoveTag([FromRoute] UserTagDto tag, CancellationToken ct) =>
        responder.NoContent(await accounts.ChangeOwnTagAsync(user.UserId, ContractEnums.ToModel(tag), enable: false, ct));
}
