using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.Notifications;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Api.Mapping;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Security;

namespace ParkMark.Input.Api.Controllers;

[ApiController]
[Route("api/v1/notifications")]
public sealed class NotificationsController(
    INotificationCoordinator notifications,
    ICurrentUser user,
    IApiResponder responder) : ControllerBase
{
    /// <summary>Возвращает свои уведомления постранично, новые первыми.</summary>
    [HttpGet]
    [EndpointSummary("Получить уведомления текущего пользователя")]
    [EndpointDescription("Возвращаются только уведомления текущего пользователя.")]
    [ProducesResponseType<NotificationListResponse>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> List([FromQuery] PageQuery query, CancellationToken ct) =>
        responder.Ok(
            await notifications.ListAsync(user.UserId, query.Cursor, query.Limit, ct),
            NotificationMapping.ToResponse);

    /// <summary>Возвращает число своих непрочитанных уведомлений.</summary>
    [HttpGet("unread-count")]
    [EndpointSummary("Получить число непрочитанных уведомлений")]
    [EndpointDescription("Число непрочитанных уведомлений для индикатора на колокольчике.")]
    [ProducesResponseType<UnreadCountResponse>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> GetUnreadCount(CancellationToken ct) =>
        Ok(NotificationMapping.ToUnreadCountResponse(await notifications.GetUnreadCountAsync(user.UserId, ct)));

    /// <summary>Возвращает своё уведомление; чужое не отличается от несуществующего.</summary>
    [HttpGet("{notificationId}")]
    [EndpointSummary("Получить уведомление")]
    [ProducesResponseType<NotificationResponse>(StatusCodes.Status200OK, "application/json")]
    [ApiErrors(StatusCodes.Status404NotFound, "notification_not_found")]
    public async Task<IActionResult> Get([FromRoute] Guid notificationId, CancellationToken ct) =>
        responder.Ok(await notifications.GetAsync(user.UserId, notificationId, ct), NotificationMapping.ToResponse);

    /// <summary>Отмечает своё уведомление прочитанным; повтор сохраняет первое время прочтения.</summary>
    [HttpPost("{notificationId}/read")]
    [EndpointSummary("Отметить уведомление прочитанным")]
    [EndpointDescription("Повтор безопасен.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ApiErrors(StatusCodes.Status404NotFound, "notification_not_found")]
    public async Task<IActionResult> MarkRead([FromRoute] Guid notificationId, CancellationToken ct) =>
        responder.NoContent(await notifications.MarkReadAsync(user.UserId, notificationId, ct));
}
