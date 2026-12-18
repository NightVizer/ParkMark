namespace ParkMark.ExternalChannels.Notifications;

/// <summary>Сообщает получателю об изменении уведомления после сохранения в БД.</summary>
public interface INotificationUpdatePublisher
{
    Task PublishAsync(Guid userId, Guid notificationId, CancellationToken ct);
}
