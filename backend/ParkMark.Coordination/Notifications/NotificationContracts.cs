using ParkMark.Models;

namespace ParkMark.Coordination.Notifications;

/// <summary>Уведомление сотрудника со ссылкой на бронь и место.</summary>
/// <param name="Status">Ожидает отправки, отправлено, прочитано или не доставлено.</param>
/// <param name="ReadAt">Первое время прочтения.</param>
/// <param name="BookingId">Бронь, о которой уведомление, если есть.</param>
/// <param name="Spot">Место, о котором уведомление, с его статусом на момент ответа; место скрытого закрепления не
/// показывается.</param>
public sealed record NotificationView(
    Guid Id,
    NotificationType Type,
    NotificationStatus Status,
    string Title,
    string Body,
    string? Reason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt,
    Guid? BookingId,
    SpotRefView? Spot);

/// <summary>Push-подписка устройства: адрес доставки и ключи браузера.</summary>
public sealed record PushSubscriptionCommand(string Endpoint, string P256dh, string Auth);
