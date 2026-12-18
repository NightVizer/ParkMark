using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ParkMark.Coordination.Notifications;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Push;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/push")]
public sealed class PushSubscriptionsController(
    INotificationCoordinator notifications,
    IOptions<PushOptions> push,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Возвращает открытый ключ VAPID из настроек; единственная операция без координации.</summary>
    [HttpGet("public-key")]
    [EndpointSummary("Получить открытый ключ VAPID")]
    [EndpointDescription("Открытый ключ берётся из конфигурации.")]
    [ProducesResponseType<PushPublicKeyResponse>(StatusCodes.Status200OK, "application/json")]
    public IActionResult GetPublicKey() =>
        Ok(NotificationMapping.ToPublicKeyResponse(push.Value));

    /// <summary>Подписывает устройство на push; повтор с тем же адресом доставки не создаёт дубль.</summary>
    [HttpPut("subscription")]
    [EndpointSummary("Сохранить push-подписку")]
    [EndpointDescription("Подписка устройства. Нужен HTTPS-адрес разрешённого push-сервиса. Повтор с тем же endpoint не создаёт дубль.")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Subscribe([FromBody] PushSubscribeRequest request, CancellationToken ct) =>
        responder.NoContent(await notifications.SubscribeAsync(user.UserId, NotificationMapping.ToCommand(request), ct));

    /// <summary>Отписывает своё устройство; чужая или неизвестная подписка не трогается, ответ тот же.</summary>
    [HttpPost("subscription/revoke")]
    [EndpointSummary("Отозвать push-подписку")]
    [EndpointDescription("Пользователь отключил push. При выходе подписку отзывает Logout.")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Revoke([FromBody] PushRevokeRequest request, CancellationToken ct)
    {
        await notifications.RevokeSubscriptionAsync(user.UserId, request.Endpoint, ct);
        return NoContent();
    }
}
