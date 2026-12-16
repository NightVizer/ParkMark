using ParkMark.Coordination;
using ParkMark.Coordination.Notifications;
using ParkMark.Input.Api.Contracts;
using ParkMark.Input.Push;

namespace ParkMark.Input.Api.Mapping;

/// <summary>
/// Уведомления и push-подписка: представления координации → DTO, запрос подписки → команда. Статус доставки
/// уведомления в контракт не попадает: экрану хватает времени прочтения.
/// </summary>
internal static class NotificationMapping
{
    /// <summary>Уведомление → ответ уведомления.</summary>
    public static NotificationResponse ToResponse(NotificationView notification) => new()
    {
        Id = notification.Id,
        Type = ContractEnums.ToContract(notification.Type),
        Title = notification.Title,
        Body = notification.Body,
        Reason = notification.Reason,
        CreatedAt = notification.CreatedAt,
        ReadAt = notification.ReadAt,
        BookingId = notification.BookingId,
        Spot = notification.Spot is { } spot ? ParkingMapping.ToDto(spot) : null
    };

    /// <summary>Страница уведомлений → ответ списка уведомлений с курсором следующей страницы.</summary>
    public static NotificationListResponse ToResponse(PageView<NotificationView> page) => new()
    {
        Items = page.Items.Select(ToResponse).ToArray(),
        NextCursor = page.NextCursor
    };

    /// <summary>Число непрочитанных уведомлений → ответ счётчика.</summary>
    public static UnreadCountResponse ToUnreadCountResponse(int unreadCount) => new() { UnreadCount = unreadCount };

    /// <summary>Настройки push → ответ с открытым ключом VAPID.</summary>
    public static PushPublicKeyResponse ToPublicKeyResponse(PushOptions push) => new() { PublicKey = push.VapidPublicKey };

    /// <summary>Запрос подписки → команда подписки устройства.</summary>
    public static PushSubscriptionCommand ToCommand(PushSubscribeRequest request) =>
        new(request.Endpoint, request.P256dh, request.Auth);
}
