using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ParkMark.ExternalChannels.Notifications;

[Authorize]
public sealed class NotificationsHub : Hub
{
    public const string Route = "/hubs/notifications";
}
