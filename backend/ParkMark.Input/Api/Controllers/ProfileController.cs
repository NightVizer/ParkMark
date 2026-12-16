using Microsoft.AspNetCore.Mvc;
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
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Возвращает профиль текущего пользователя с ролью и метками.</summary>
    [HttpGet]
    [EndpointSummary("Получить текущий профиль")]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        responder.Ok(await accounts.GetProfileAsync(user.UserId, ct), AccountMapping.ToResponse);

    /// <summary>Заглушка смены пароля и выдачи новой пары токенов. Возвращает <c>501</c>.</summary>
    [HttpPut("password")]
    [EndpointSummary("Сменить пароль")]
    [EndpointDescription("В ответе новая пара токенов, прочие refresh-токены пользователя отзываются.")]
    [Consumes("application/json")]
    [ProducesResponseType<TokenPairResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status400BadRequest, "wrong_current_password")]
    [ApiErrors(StatusCodes.Status429TooManyRequests, "too_many_requests")]
    [ApiStub]
    public IActionResult ChangePassword([FromBody] ChangePasswordRequest request) =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка смены логина текущего пользователя. Возвращает <c>501</c>.</summary>
    [HttpPut("login")]
    [EndpointSummary("Сменить логин")]
    [EndpointDescription("Логин по умолчанию равен ID сотрудника. Новый логин должен содержать минимум 6 символов, включая хотя бы одну букву и одну цифру.")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status400BadRequest, "validation_failed", "wrong_current_password")]
    [ApiErrors(StatusCodes.Status409Conflict, "login_taken")]
    [ApiStub]
    public IActionResult ChangeLogin([FromBody] ChangeLoginRequest request) =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка добавления метки текущему пользователю. Возвращает <c>501</c>.</summary>
    [HttpPut("tags/{tag}")]
    [EndpointSummary("Добавить метку пользователя")]
    [EndpointDescription("Ставит метку текущему пользователю, повтор безопасен. Неизвестная метка даёт 400 validation_failed.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status400BadRequest, "validation_failed")]
    [ApiStub]
    public IActionResult SetTag([FromRoute] string tag) =>
        StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Заглушка удаления метки у текущего пользователя. Возвращает <c>501</c>.</summary>
    [HttpDelete("tags/{tag}")]
    [EndpointSummary("Удалить метку пользователя")]
    [EndpointDescription("Снимает метку текущего пользователя, повтор безопасен.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiStub]
    public IActionResult RemoveTag([FromRoute] string tag) =>
        StatusCode(StatusCodes.Status501NotImplemented);
}
