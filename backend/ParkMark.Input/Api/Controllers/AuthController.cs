using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ParkMark.Coordination;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    IAccountCoordinator accounts,
    ISessionCoordinator sessionCoordinator,
    ISessionTokens sessionTokens,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Проверяет ID сотрудника перед регистрацией: он есть в списке и ещё не зарегистрирован.</summary>
    [ApiAccess(ApiAccessLevel.Anonymous)]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPost("identify")]
    [EndpointSummary("Проверить ID сотрудника")]
    [EndpointDescription("ID должен быть в списке сотрудников, заданном в коде.")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status400BadRequest, "employee_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "employee_already_registered")]
    [ApiErrors(StatusCodes.Status429TooManyRequests, "too_many_requests")]
    public async Task<IActionResult> Identify([FromBody] IdentifyRequest request, CancellationToken ct) =>
        responder.NoContent(await accounts.IdentifyAsync(request.EmployeeId, ct));

    /// <summary>Регистрирует сотрудника и выдаёт профиль с парой токенов.</summary>
    [ApiAccess(ApiAccessLevel.Anonymous)]
    [AllowAnonymous]
    [HttpPost("register")]
    [EndpointSummary("Зарегистрировать сотрудника")]
    [EndpointDescription("Пользователь сам вводит ФИО и пароль. В ответе профиль и пара токенов, login по умолчанию равен employeeId.")]
    [Consumes("application/json")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created, "application/json")]
    [ApiErrors(StatusCodes.Status400BadRequest, "employee_not_found")]
    [ApiErrors(StatusCodes.Status409Conflict, "employee_already_registered", "login_taken")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct) =>
        await SignInAsync(
            await accounts.RegisterAsync(AccountMapping.ToCommand(request), ct), StatusCodes.Status201Created, ct);

    /// <summary>Впускает по логину и паролю и выдаёт профиль с парой токенов.</summary>
    [ApiAccess(ApiAccessLevel.Anonymous)]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPost("login")]
    [EndpointSummary("Войти")]
    [EndpointDescription("В login передаётся ID сотрудника или сменённый логин.")]
    [Consumes("application/json")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status401Unauthorized, "invalid_credentials")]
    [ApiErrors(StatusCodes.Status429TooManyRequests, "too_many_requests")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct) =>
        await SignInAsync(
            await accounts.LoginAsync(request.Login, request.Password, ct), StatusCodes.Status200OK, ct);

    /// <summary>
    /// Обменивает refresh-токен на новую пару; обменянный токен больше не действует. Лимит частоты считается по самому
    /// refresh-токену, а не по IP; общий предел адреса не даёт перебирать случайные токены.
    /// </summary>
    [ApiAccess(ApiAccessLevel.Anonymous)]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [RateLimitByRefreshToken]
    [HttpPost("refresh")]
    [EndpointSummary("Обновить пару токенов")]
    [Consumes("application/json")]
    [ProducesResponseType<TokenPairResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status401Unauthorized, "invalid_refresh_token")]
    [ApiErrors(StatusCodes.Status429TooManyRequests, "too_many_requests")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken ct) =>
        responder.Ok(await sessionTokens.RefreshAsync(request.RefreshToken, ct), pair => pair);

    /// <summary>
    /// Завершает сеанс: отзывает refresh-токен и push-подписку устройства. Access-токен не нужен: сотрудник
    /// определяется по refresh-токену, поэтому выход работает и после простоя. Если access-токен передан и действует,
    /// он должен принадлежать владельцу refresh-токена, иначе ничего не отзывается. Корректный запрос получает <c>204</c>. Лимит
    /// частоты — по IP, как у прочих открытых операций.
    /// </summary>
    [ApiAccess(ApiAccessLevel.Anonymous)]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPost("logout")]
    [EndpointSummary("Завершить сессию")]
    [EndpointDescription("Refresh-токен отзывается, push-подписка этого устройства отзывается в той же операции. Access-токен не обязателен: сотрудник определяется по refresh-токену, поэтому выход работает и с истёкшим access-токеном. Если access-токен передан и действует, он должен принадлежать тому же сотруднику, иначе ничего не отзывается. Корректный запрос получает 204, в том числе с неизвестным refresh-токеном. Неверный формат запроса даёт 400, превышение лимита — 429.")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status429TooManyRequests, "too_many_requests")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken ct)
    {
        await sessionCoordinator.LogoutAsync(user.OptionalUserId, request.RefreshToken, request.PushEndpoint, ct);
        return NoContent();
    }

    /// <summary>
    /// Сценарий входа или регистрации, затем выдача пары токенов отдельным шагом: если он упадёт, учётная запись
    /// останется, а повторный вход безопасен.
    /// </summary>
    private async Task<IActionResult> SignInAsync(ScenarioResult<ProfileView> result, int status, CancellationToken ct)
    {
        if (result.Error is { } error)
            return responder.Problem(error);

        var profile = result.Data!;
        var tokens = await sessionTokens.IssueAsync(profile.Id, profile.Role, ct);
        return StatusCode(status, new AuthResponse { Profile = AccountMapping.ToResponse(profile), Tokens = tokens });
    }
}
