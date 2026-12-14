using ParkMark.DataAccess.Interfaces;
using ParkMark.ExternalChannels.Push;
using ParkMark.Models;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Notifications;

/// <summary>
/// Отправка push по новым уведомлениям после фиксации сценария: каждое уведомление — на все активные подписки его
/// получателя. Сбой отправки журналируется и сохранённого не отменяет. Учёт попыток и повторы доставки — тикет 05.
/// </summary>
internal sealed class PushDelivery(
    INotificationRepository notifications,
    IPushSubscriptionRepository subscriptions,
    IWebPushSender push,
    IAppLogger<PushDelivery> log)
{
    /// <summary>Отправляет push по уведомлениям в указанном порядке.</summary>
    public async Task DispatchAsync(IReadOnlyList<Guid> notificationIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(notificationIds);

        foreach (var notificationId in notificationIds)
        {
            var notification = await notifications.GetByIdAsync(notificationId, ct);
            if (notification is not { Status: NotificationStatus.Pending })
                continue;

            var message = ToPushMessage(notification);
            foreach (var subscription in await subscriptions.GetActiveByUserIdAsync(notification.UserId, ct))
            {
                try
                {
                    await push.SendAsync(subscription, message, ct);
                }
                catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    log.Log(LogSeverity.Error, new LogEntry(
                        "push.send-failed",
                        "Push по уведомлению {NotificationId} не отправлен",
                        ("NotificationId", notification.Id)), e);
                }
            }
        }
    }

    /// <summary>Сообщение push; адрес экрана зависит от вида уведомления.</summary>
    private static PushMessage ToPushMessage(Notification notification) =>
        new(notification.Id, notification.Type, notification.Title, notification.Body, ScreenUrl(notification.Type));

    private static string ScreenUrl(NotificationType type) => type switch
    {
        NotificationType.BookingExtensionOffered => "/extend",
        NotificationType.MoveRequested => "/move-answer",
        NotificationType.NightConfirmationRequested => "/night-check",
        _ => "/notifications"
    };
}
