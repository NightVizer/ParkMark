using Microsoft.AspNetCore.SignalR;

namespace ParkMark.ExternalChannels.Map;

internal sealed class SignalRMapUpdatePublisher(IHubContext<ParkingMapHub> hub) : IMapUpdatePublisher
{
    public Task PublishAsync(Guid parkingId, IReadOnlyCollection<Guid> spotIds, CancellationToken ct) =>
        hub.Clients.Group(MapGroupResolver.ForParking(parkingId))
            .SendAsync("MapUpdated", MapUpdateEncoder.Encode(parkingId, spotIds), ct);
}
