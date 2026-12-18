using Microsoft.AspNetCore.SignalR;

namespace ParkMark.ExternalChannels.Notifications;

internal sealed class SignalRNotificationUpdatePublisher(IHubContext<NotificationsHub> hub) : INotificationUpdatePublisher
{
    public Task PublishAsync(Guid userId, Guid notificationId, CancellationToken ct) =>
        hub.Clients.User(userId.ToString("D"))
            .SendAsync("NotificationsUpdated", new { notificationId }, ct);
}
