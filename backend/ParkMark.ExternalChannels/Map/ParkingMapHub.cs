using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ParkMark.ExternalChannels.Map;

[Authorize]
public sealed class ParkingMapHub : Hub
{
    public const string Route = "/hubs/map";

    public Task Subscribe(Guid parkingId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, ResolveGroup(parkingId), Context.ConnectionAborted);

    public Task Unsubscribe(Guid parkingId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, ResolveGroup(parkingId), Context.ConnectionAborted);

    private static string ResolveGroup(Guid parkingId) =>
        parkingId != Guid.Empty
            ? MapGroupResolver.ForParking(parkingId)
            : throw new HubException("Нужен идентификатор парковки.");
}
